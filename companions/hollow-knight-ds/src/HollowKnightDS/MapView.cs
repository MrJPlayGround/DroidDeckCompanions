// The live map. Clones the game's own GameMap, sets it to the current area's quick map and renders it to an image.
// The zone tables, pin gating, full-area fit and the read-only shade/dream-gate placement are adapted from
// HK: Dual Souls by igawa6 (MIT), https://github.com/igawa6/dualsouls, Assets/HKDualScreen.Bottom.Map.cs
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using Scene = UnityEngine.SceneManagement.Scene;

namespace HollowKnightDS
{
    internal sealed class MapView
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        const int MaxSide = 1400;
        const float Margin = 0.35f;

        static readonly FieldInfo FGm = typeof(GameMap).GetField("gm", Private);
        static readonly FieldInfo FPd = typeof(GameMap).GetField("pd", Private);
        static readonly FieldInfo FHero = typeof(GameMap).GetField("hero", Private);
        static readonly FieldInfo FShow = typeof(GameMap).GetField("displayingCompass", Private);
        static readonly FieldInfo[] FTilemap =
        {
            typeof(GameMap).GetField("originOffsetX", Private), typeof(GameMap).GetField("originOffsetY", Private),
            typeof(GameMap).GetField("sceneWidth", Private), typeof(GameMap).GetField("sceneHeight", Private),
        };

        readonly Action<string> log;
        readonly Studio studio;

        GameObject source, clone;
        GameMap map;
        Bounds frame;                 // what the image shows, in clone-local space
        string anchoredScene;
        bool compassPending;

        public MapView(Studio studio, Action<string> log) { this.studio = studio; this.log = log; }

        public bool Ready { get { return clone != null && map != null; } }

        /// <summary>Clones the game's map when there is none yet or the game made a new one.</summary>
        public bool EnsureClone(GameManager gm)
        {
            if (gm.gameMap == null) return false;
            if (clone != null && source == gm.gameMap) return true;
            Drop();
            source = gm.gameMap;
            clone = UnityEngine.Object.Instantiate(source, studio.Root);
            clone.name = "HollowKnightDS GameMap";
            map = clone.GetComponent<GameMap>();
            clone.transform.localPosition = Vector3.zero;
            // The clone must not run the game's scene-change bookkeeping a second time.
            var handler = typeof(GameMap).GetMethod("OnActiveSceneChanged", Private);
            if (handler != null)
                UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= (UnityAction<Scene, Scene>)Delegate.CreateDelegate(typeof(UnityAction<Scene, Scene>), map, handler);
            foreach (var fsm in clone.GetComponentsInChildren<PlayMakerFSM>(true)) fsm.enabled = false;
            foreach (var col in clone.GetComponentsInChildren<Collider2D>(true)) col.enabled = false;
            anchoredScene = null;
            log("map cloned, layer " + studio.Layer);
            return true;
        }

        public void Drop()
        {
            if (clone != null) UnityEngine.Object.Destroy(clone);
            clone = null; map = null; source = null;
        }

        /// <summary>Puts the clone in the state of the game's quick map for the current area. Render a frame or two later.</summary>
        public void Setup(GameManager gm, PlayerData pd, string zone)
        {
            clone.SetActive(false);   // rooms pick rough or full art when they are enabled
            clone.SetActive(true);
            FGm.SetValue(map, gm); FPd.SetValue(map, pd);
            if (HeroController.instance != null) FHero.SetValue(map, HeroController.instance.gameObject);
            map.SetupMap(false);
            Zones.ShowQuickMap(map, zone);
            map.StopPan();
            map.SetupMapMarkers();
            GatePins(pd);
            GateMarkers(pd);
            SetLayer(clone.transform);
            compassPending = true;
        }

        void SetLayer(Transform t)
        {
            t.gameObject.layer = studio.Layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i));
        }

        // ---- pins ----------------------------------------------------------------------------------------------

        // The clone's pin FSMs are off, so read the bools they test and apply the result here.
        void GatePins(PlayerData pd)
        {
            foreach (var fsm in clone.GetComponentsInChildren<PlayMakerFSM>(true))
            {
                try
                {
                    var v = fsm.FsmVariables;
                    string type = Str(v, "Pin Type Bool");
                    if (type != "")
                    {
                        string specific = Str(v, "Specific Bool"), done = Str(v, "Completed Bool");
                        bool show = pd.GetBool(type) && (specific == "" || pd.GetBool(specific)) && !(done != "" && pd.GetBool(done));
                        if (!fsm.gameObject.activeSelf) fsm.gameObject.SetActive(true);
                        foreach (var sr in fsm.GetComponentsInChildren<SpriteRenderer>(true)) sr.enabled = show;
                        continue;
                    }
                    string flag = Str(v, "PD Bool Name");
                    if (flag == "") continue;
                    var ifTrue = v.FindFsmBool("Active If Bool True");
                    bool want = pd.GetBool(flag) == (ifTrue == null || ifTrue.Value);
                    for (int i = 0; i < fsm.transform.childCount; i++)
                    {
                        var child = fsm.transform.GetChild(i).gameObject;
                        bool rescued = flag == "hasPinGrub" && pd.scenesGrubRescued != null && pd.scenesGrubRescued.Contains(child.name);
                        child.SetActive(want && !rescued);
                        if (want && !rescued) foreach (var sr in child.GetComponentsInChildren<SpriteRenderer>(true)) sr.enabled = true;
                    }
                }
                catch (Exception e) { log("pin " + fsm.gameObject.name + ": " + e.Message); }
            }
        }

        static string Str(HutongGames.PlayMaker.FsmVariables v, string name)
        {
            var s = v.FindFsmString(name);
            return s == null || s.Value == null ? "" : s.Value;
        }

        // The quick map calls switch these on whatever the save says. Positions are only read: PositionCompass(true) and
        // PositionDreamGateMarker would write the player's current room into the save.
        void GateMarkers(PlayerData pd)
        {
            if (map.dreamerPins != null)
            {
                map.dreamerPins.SetActive(pd.hasPinGuardian);
                foreach (Transform t in map.dreamerPins.transform)
                {
                    string n = t.name.ToLowerInvariant();
                    t.gameObject.SetActive(!((n.Contains("lurien") && pd.lurienDefeated) || (n.Contains("monomon") && pd.monomonDefeated)
                        || ((n.Contains("herrah") || n.Contains("hegemol")) && pd.hegemolDefeated)));
                }
            }
            if (map.flamePins != null) map.flamePins.SetActive(pd.equippedCharm_40);
            if (map.shadeMarker != null)
            {
                bool shade = Zones.HasShade(pd);
                map.shadeMarker.SetActive(shade);
                if (shade)
                {
                    map.shadeMarker.transform.localPosition = pd.shadeMapPos;
                    foreach (var sr in map.shadeMarker.GetComponentsInChildren<SpriteRenderer>(true))
                    {
                        sr.gameObject.SetActive(true); sr.enabled = true;
                        if (sr.name.ToLowerInvariant().Contains("fader")) continue;
                        var c = sr.color; c.a = 1f; sr.color = c;
                    }
                }
            }
            if (map.dreamGateMarker != null)
            {
                bool gate = Zones.HasGate(pd);
                map.dreamGateMarker.SetActive(gate);
                if (gate) map.dreamGateMarker.transform.localPosition = pd.dreamgateMapPos;
            }
        }

        // ---- the 'you are here' marker ---------------------------------------------------------------------------

        /// <summary>Where the player is in the last image, 0..1 from its top left. False when the game shows no compass.</summary>
        public bool Compass(GameManager gm, PlayerData pd, out float x, out float y)
        {
            x = y = 0f;
            if (!pd.equippedCharm_2 || map.compassIcon == null || frame.size.x <= 0f) { anchoredScene = null; return false; }
            if (gm.IsInSceneTransition || gm.gameState != GlobalEnums.GameState.PLAYING && gm.gameState != GlobalEnums.GameState.PAUSED)
            {
                compassPending = true;
                return false;
            }
            if (gm.tilemap == null) return false;   // asking the game's map now would make it latch the wrong scene's size
            if (compassPending || anchoredScene != gm.sceneName)
            {
                CopyRoomState(gm);
                map.PositionCompass(false);
                compassPending = false;
                anchoredScene = gm.sceneName;
                return false;   // the clone's Update places the icon before the next call
            }
            if (map.currentScene == null) return false;
            if (!map.inRoom) FShow.SetValue(map, true);
            else if (!map.compassIcon.activeSelf) return false;
            Vector3 p = clone.transform.InverseTransformPoint(map.compassIcon.transform.position);
            x = (p.x - frame.min.x) / frame.size.x;
            y = (frame.max.y - p.y) / frame.size.y;
            return x > -0.1f && x < 1.1f && y > -0.1f && y < 1.1f;
        }

        // Shops and stag stations have no room on the map; the real map knows which door the player used.
        void CopyRoomState(GameManager gm)
        {
            var real = gm.gameMap != null ? gm.gameMap.GetComponent<GameMap>() : null;
            if (real == null) return;
            map.inRoom = real.inRoom; map.doorScene = real.doorScene; map.doorMapZone = real.doorMapZone;
            map.doorX = real.doorX; map.doorY = real.doorY;
            map.doorOriginOffsetX = real.doorOriginOffsetX; map.doorOriginOffsetY = real.doorOriginOffsetY;
            map.doorSceneWidth = real.doorSceneWidth; map.doorSceneHeight = real.doorSceneHeight;
            foreach (var f in FTilemap) f.SetValue(map, f.GetValue(real));
        }

        // ---- images ------------------------------------------------------------------------------------------------

        /// <summary>Renders the whole current area: every room counts for the framing, seen or not, so exploring does not move it.
        /// Only a new label for a neighbouring area, shown after the first visit there, can widen it.</summary>
        public Texture2D Render(string zone)
        {
            if (!AreaBounds(Zones.Area(map, zone), out frame)) return null;
            frame.Expand(new Vector3(Margin * 2f, Margin * 2f, 0f));
            bool on = map.compassIcon != null && map.compassIcon.activeSelf;
            if (on) map.compassIcon.SetActive(false);   // the page draws it, so it can move without a new image
            try { return Shoot(frame, MaxSide, Color.black); }
            finally { if (on) map.compassIcon.SetActive(true); }
        }

        /// <summary>The game's own 'you are here' icon on a clear background, and its width as a share of the map image.</summary>
        public Texture2D RenderCompass(out float width)
        {
            width = 0f;
            var icon = map.compassIcon;
            if (icon == null || frame.size.x <= 0f) return null;
            bool on = icon.activeSelf;
            Vector3 home = icon.transform.localPosition;
            icon.SetActive(true);
            icon.transform.localPosition = home + new Vector3(0f, 500f, 0f);   // away from the rooms
            try
            {
                Bounds b = new Bounds(); bool have = false;
                foreach (var r in icon.GetComponentsInChildren<Renderer>(false))
                    if (r.enabled && r.bounds.size.sqrMagnitude > 1e-6f) Add(ref b, ref have, clone.transform.worldToLocalMatrix, r.bounds);
                if (!have) return null;
                // the page puts the image's centre on the player, so keep the icon's own origin in the middle
                Vector3 c = icon.transform.localPosition; c.z = 0f;
                Vector3 e = Vector3.Max(b.max - c, c - b.min);
                b = new Bounds(c, new Vector3(e.x * 2f, e.y * 2f, 0f));
                width = b.size.x / frame.size.x;
                var tex = Shoot(b, 128, Color.clear);
                return tex;
            }
            finally { icon.transform.localPosition = home; icon.SetActive(on); }
        }

        Texture2D Shoot(Bounds local, int maxSide, Color background)
        {
            Vector3 scale = clone.transform.lossyScale;
            float w = local.size.x * scale.x, h = local.size.y * scale.y;
            return studio.Shoot(clone.transform.TransformPoint(local.center), w, h, maxSide, background);
        }

        bool AreaBounds(GameObject area, out Bounds b)
        {
            b = new Bounds(); bool have = false;
            if (area == null) return false;
            Matrix4x4 toClone = clone.transform.worldToLocalMatrix;
            foreach (var sr in area.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.sprite == null || NotMapArt(sr.transform, area.transform)) continue;
                Add(ref b, ref have, toClone * sr.transform.localToWorldMatrix, sr.sprite.bounds);
            }
            foreach (var r in area.GetComponentsInChildren<Renderer>(false))
            {
                if (r is SpriteRenderer || !r.enabled || NotMapArt(r.transform, area.transform)) continue;
                var text = r.GetComponent("TextMeshPro");
                if (text == null) continue;
                var update = text.GetType().GetMethod("ForceMeshUpdate", Type.EmptyTypes);
                if (update != null) update.Invoke(text, null);
                if (r.bounds.size.sqrMagnitude > 1e-8f) Add(ref b, ref have, toClone, r.bounds);
            }
            return have;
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

        static readonly string[] Extras = { "pin", "marker", "shade", "compass", "flame", "glow" };

        static bool NotMapArt(Transform t, Transform area)
        {
            for (; t != null && t != area; t = t.parent)
            {
                string n = t.name.ToLowerInvariant();
                foreach (string e in Extras) if (n.Contains(e)) return true;
            }
            return false;
        }
    }
}
