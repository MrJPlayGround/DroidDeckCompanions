// The live map: a second GameMap made from the game's own prefab, opened as the quick map and rendered to an image.
// How Silksong's map is put together (quick map as the area view, what to leave alone, compass and next-area arrows) was
// learned from SilksongAndroid's DsMapView.cs (MIT), Copyright (c) SilksongAndroid contributors. See LICENSE-SilksongAndroid.
using System;
using System.Reflection;
using GlobalEnums;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace SilksongDS
{
    internal sealed class MapView
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        const int MaxSide = 1400;
        const float Margin = 0.35f;

        static readonly FieldInfo FManager = Hands.Need(typeof(GameMap), "mapManager"), FPrefab = Hands.Need(typeof(InventoryMapManager), "gameMapPrefab");
        static readonly FieldInfo FCompass = Hands.Need(typeof(GameMap), "compassIcon"), FShowing = Hands.Need(typeof(GameMap), "displayingCompass");
        static readonly FieldInfo FCounted = Hands.Need(typeof(GameMap), "lastMappedCount");
        static readonly FieldInfo FNoBounds = Hands.Need(typeof(GameMapScene), "excludeBounds");
        static readonly FieldInfo FPart = Hands.Need(typeof(GameMap), "overriddenSceneName");
        // Where the player is, which the game tells its own map as rooms load.
        static readonly FieldInfo[] FWhere =
        {
            Hands.Need(typeof(GameMap), "currentSceneMapZone"), Hands.Need(typeof(GameMap), "currentRegionMapZone"),
            Hands.Need(typeof(GameMap), "overriddenSceneName"), Hands.Need(typeof(GameMap), "overriddenSceneRegion"),
            Hands.Need(typeof(GameMap), "corpseSceneMapZone"), Hands.Need(typeof(GameMap), "currentSceneSize"),
        };

        readonly Action<string> log;
        readonly Studio studio;
        readonly Hands hands = new Hands();

        GameMap source, map;
        GameObject compass;
        Bounds frame;                 // what the image shows, in the map's own space

        public MapView(Studio studio, Action<string> log) { this.studio = studio; this.log = log; }

        public bool Ready { get { return map != null && frame.size.x > 0f; } }

        /// <summary>Makes our map when there is none yet or the game made a new one.</summary>
        public bool Ensure(GameMap real)
        {
            if (real == null) return false;
            if (map != null && source == real) return true;
            Drop();
            var manager = (InventoryMapManager)FManager.GetValue(real);
            var prefab = manager != null ? (GameMap)FPrefab.GetValue(manager) : null;
            if (prefab == null) return false;
            hands.Off(delegate
            {
                map = UnityEngine.Object.Instantiate(prefab, studio.Root);
                map.name = "SilksongDS GameMap";
                map.transform.localPosition = Vector3.zero;
                map.OnStart();
                // It is told where the player is by copying, not by watching rooms load a second time.
                var handler = typeof(GameMap).GetMethod("OnSceneLoaded", Private);
                if (handler != null)
                    SceneManager.sceneLoaded -= (UnityAction<Scene, LoadSceneMode>)Delegate.CreateDelegate(typeof(UnityAction<Scene, LoadSceneMode>), map, handler);
                foreach (var a in map.GetComponentsInChildren<AudioSource>(true)) a.enabled = false;
                foreach (var c in map.GetComponentsInChildren<Collider2D>(true)) c.enabled = false;
            });
            source = real;
            compass = (GameObject)FCompass.GetValue(map);
            log("map made, layer " + studio.Layer);
            return true;
        }

        public void Drop()
        {
            // At once and with our pins in the list: a dying map empties whatever list is there.
            if (map != null) hands.Off(delegate { UnityEngine.Object.DestroyImmediate(map.gameObject); });
            hands.Forget();
            map = null; source = null; compass = null; frame = new Bounds();
        }

        /// <summary>Some big rooms are several rooms on the map; this is the one the player is in, or nothing.</summary>
        public static string Part(GameMap real)
        {
            string s = (string)FPart.GetValue(real);
            return string.IsNullOrEmpty(s) ? "" : "+" + s;
        }

        void Follow() { foreach (var f in FWhere) f.SetValue(map, f.GetValue(source)); }

        /// <summary>Opens our map as the game's quick map would be here. False when the game would show none. Render a frame or two later.</summary>
        public bool Open(bool rooms, out string name)
        {
            string title = null; bool ok = false;
            hands.Off(delegate
            {
                Follow();
                if (rooms) { FCounted.SetValue(map, -1); map.SetupMap(false); }   // it would skip an unchanged number of rooms
                ok = map.TryOpenQuickMap(out title);
                SetLayer(map.transform);
            });
            name = title;
            return ok;
        }

        void SetLayer(Transform t)
        {
            t.gameObject.layer = studio.Layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i));
        }

        /// <summary>Changes when the picture would.</summary>
        public int Signature()
        {
            unchecked
            {
                int h = 17;
                foreach (var r in map.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled || (compass != null && r.transform.IsChildOf(compass.transform))) continue;
                    h = h * 31 + r.GetInstanceID();
                    h = h * 31 + map.transform.InverseTransformPoint(r.transform.position).ToString("F2").GetHashCode();
                    var sr = r as SpriteRenderer;
                    if (sr != null) { h = h * 31 + (sr.sprite != null ? sr.sprite.GetInstanceID() : 0); h = h * 31 + sr.color.GetHashCode(); }
                }
                return h;
            }
        }

        // ---- the 'you are here' marker ---------------------------------------------------------------------------

        /// <summary>Tells our map which room the player is in and whether the Compass is equipped. The icon moves by itself after that.</summary>
        public void Anchor() { hands.Off(delegate { Follow(); map.PositionCompassAndCorpse(); }); }

        /// <summary>Where the player is in the last image, 0..1 from its top left. False when the game would show no compass.</summary>
        public bool Compass(out float x, out float y)
        {
            x = y = 0f;
            if (compass == null || !compass.activeSelf || !(bool)FShowing.GetValue(map)) return false;
            Vector3 p = map.transform.InverseTransformPoint(compass.transform.position);
            x = (p.x - frame.min.x) / frame.size.x;
            y = (frame.max.y - p.y) / frame.size.y;
            return x > -0.1f && x < 1.1f && y > -0.1f && y < 1.1f;
        }

        // ---- images ------------------------------------------------------------------------------------------------

        public Texture2D Render()
        {
            if (!AreaBounds(out frame)) return null;
            frame.Expand(new Vector3(Margin * 2f, Margin * 2f, 0f));
            bool on = compass != null && compass.activeSelf;
            if (on) compass.SetActive(false);   // the page draws it, so it can move without a new image
            try { return Shoot(frame, MaxSide, Color.black); }
            finally { if (on) compass.SetActive(true); }
        }

        /// <summary>The game's own compass icon on a clear background, and its width as a share of the map image.</summary>
        public Texture2D RenderCompass(out float width)
        {
            width = 0f;
            if (compass == null || frame.size.x <= 0f) return null;
            bool on = compass.activeSelf;
            Vector3 home = compass.transform.localPosition;
            compass.SetActive(true);
            compass.transform.localPosition = home + new Vector3(0f, 500f, 0f);   // away from the rooms
            try
            {
                Bounds b = new Bounds(); bool have = false;
                foreach (var r in compass.GetComponentsInChildren<Renderer>(false))
                    if (r.enabled && r.bounds.size.sqrMagnitude > 1e-6f) Add(ref b, ref have, map.transform.worldToLocalMatrix, r.bounds);
                if (!have) return null;
                // the page puts the image's centre on the player, so keep the icon's own origin in the middle
                Vector3 c = compass.transform.localPosition; c.z = 0f;
                Vector3 e = Vector3.Max(b.max - c, c - b.min);
                b = new Bounds(c, new Vector3(e.x * 2f, e.y * 2f, 0f));
                width = b.size.x / frame.size.x;
                return Shoot(b, 128, Color.clear);
            }
            finally { compass.transform.localPosition = home; compass.SetActive(on); }
        }

        Texture2D Shoot(Bounds local, int maxSide, Color background)
        {
            Vector3 scale = map.transform.lossyScale;
            return studio.Shoot(map.transform.TransformPoint(local.center), local.size.x * scale.x, local.size.y * scale.y, maxSide, background);
        }

        // Every room the picture can show, plus the names and arrows around them. Pins never widen it.
        bool AreaBounds(out Bounds b)
        {
            b = new Bounds(); bool have = false;
            Matrix4x4 toMap = map.transform.worldToLocalMatrix;
            foreach (Transform area in map.transform)
            {
                if (!area.gameObject.activeSelf || !IsArea(area.name)) continue;
                foreach (var r in area.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled || r.GetComponentInParent<MapPin>() != null || r.GetComponentInParent<MapMarkerArrow>() != null) continue;
                    var room = r.GetComponent<GameMapScene>();
                    if (room != null)
                    {
                        // The game knows how much of a room's picture is empty.
                        Bounds own;
                        if (!(bool)FNoBounds.GetValue(room) && room.TryGetSpriteBounds(map.transform, out own)) Add(ref b, ref have, Matrix4x4.identity, own);
                        continue;
                    }
                    var sr = r as SpriteRenderer;
                    if (sr != null)
                    {
                        if (sr.sprite != null && sr.color.a > 0.01f) Add(ref b, ref have, toMap * sr.transform.localToWorldMatrix, sr.sprite.bounds);
                        continue;
                    }
                    var text = r.GetComponent("TextMeshPro");
                    if (text == null) continue;
                    var update = text.GetType().GetMethod("ForceMeshUpdate", Type.EmptyTypes);
                    if (update != null) update.Invoke(text, null);
                    if (r.bounds.size.sqrMagnitude > 1e-8f) Add(ref b, ref have, toMap, r.bounds);
                }
            }
            return have;
        }

        // The same names GameMap.DisableAllAreas leaves alone.
        static bool IsArea(string n)
        {
            return n != "Compass Icon" && n != "Shade Pos" && n != "Map Markers" && n != "Flea Tracker Markers" && n != "Pan Audio Loop";
        }

        static void Add(ref Bounds b, ref bool have, Matrix4x4 m, Bounds rect)
        {
            for (int k = 0; k < 4; k++)
            {
                Vector3 p = m.MultiplyPoint3x4(new Vector3((k & 1) == 0 ? rect.min.x : rect.max.x, (k & 2) == 0 ? rect.min.y : rect.max.y, 0f));
                p.z = 0f;
                if (float.IsNaN(p.x) || float.IsInfinity(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.y)) continue;
                if (!have) { b = new Bounds(p, Vector3.zero); have = true; } else b.Encapsulate(p);
            }
        }
    }

    /// <summary>What to look at to know the map may have changed, without opening it.</summary>
    internal static class Watch
    {
        static FieldInfo[] flags;

        public static int Stamp(PlayerData pd, MapZone zone)
        {
            if (flags == null)
                flags = Array.FindAll(typeof(PlayerData).GetFields(BindingFlags.Instance | BindingFlags.Public), delegate(FieldInfo f)
                {
                    if (f.FieldType != typeof(bool)) return false;
                    string n = f.Name;
                    return (n.StartsWith("Has") && n.EndsWith("Map")) || n.StartsWith("hasPin") || n.StartsWith("hasMarker") || n == "hasQuill" || n == "mapAllRooms" || n == "act3MapUpdated";
                });
            unchecked
            {
                int h = (int)zone;
                foreach (var f in flags) h = h * 31 + ((bool)f.GetValue(pd) ? 1 : 0);
                h = h * 31 + pd.scenesMapped.Count;
                h = h * 31 + pd.scenesVisited.Count;
                h = h * 31 + (pd.scenesEncounteredCocoon != null ? pd.scenesEncounteredCocoon.Count : 0);
                h = h * 31 + (pd.HeroCorpseScene ?? "").GetHashCode();
                h = h * 31 + (int)MapPin.CurrentState;
                if (pd.placedMarkers != null)
                    foreach (var list in pd.placedMarkers)
                    {
                        h *= 31;
                        if (list != null && list.List != null) foreach (Vector2 v in list.List) h = h * 31 + v.GetHashCode();
                    }
                return h;
            }
        }
    }
}
