using System;
using System.Collections.Generic;
using UnityEngine;

namespace HollowKnightDS
{
    /// <summary>A camera no game object is ever in front of, on a layer of its own, that turns game art into textures.</summary>
    internal sealed class Studio
    {
        static readonly Vector3 FarAway = new Vector3(5000f, 5000f, 0f);   // out of every game camera's view

        public readonly Transform Root;
        public readonly int Layer;
        readonly Camera camera;

        public Studio(Transform parent)
        {
            Layer = FreeLayer();
            Root = new GameObject("HollowKnightDS studio").transform;
            Root.SetParent(parent, false);
            Root.position = FarAway;
            var c = new GameObject("HollowKnightDS camera");
            c.transform.SetParent(Root, false);
            camera = c.AddComponent<Camera>();
            camera.enabled = false;   // only ever rendered by hand
            camera.orthographic = true;
            camera.cullingMask = 1 << Layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 200f;
            camera.allowHDR = false;
            camera.allowMSAA = false;
        }

        static int FreeLayer()
        {
            for (int i = 31; i >= 8; i--) if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) return i;
            return 31;
        }

        /// <summary>Renders a world-space rectangle. With a clear background the colours are put back to straight alpha.</summary>
        public Texture2D Shoot(Vector3 centre, float w, float h, int maxSide, Color background)
        {
            int pw = w >= h ? maxSide : Mathf.Max(8, Mathf.RoundToInt(maxSide * w / h));
            int ph = w >= h ? Mathf.Max(8, Mathf.RoundToInt(maxSide * h / w)) : maxSide;
            camera.transform.position = new Vector3(centre.x, centre.y, Root.position.z - 100f);
            camera.orthographicSize = h / 2f;
            camera.aspect = w / h;
            camera.backgroundColor = background;
            var rt = RenderTexture.GetTemporary(pw, ph, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            bool opaque = background.a >= 1f;
            Texture2D tex;
            try
            {
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(pw, ph, opaque ? TextureFormat.RGB24 : TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, pw, ph), 0, 0);
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(rt);
            }
            if (opaque) return tex;
            var px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                int a = px[i].a;
                if (a == 0 || a == 255) continue;
                px[i].r = (byte)Math.Min(255, px[i].r * 255 / a);
                px[i].g = (byte)Math.Min(255, px[i].g * 255 / a);
                px[i].b = (byte)Math.Min(255, px[i].b * 255 / a);
            }
            tex.SetPixels32(px);
            return tex;
        }
    }

    /// <summary>
    /// The game's icons as PNGs, by sprite name ("hud:" + clip name for the animated HUD art). Each is drawn once, at most
    /// one per frame, and sent once per connection, slowly enough that DroidDeck never has more than a little of it waiting.
    /// </summary>
    internal sealed class Icons
    {
        const int Size = 128;
        const float BytesPerSecond = 700000f;

        readonly Studio studio;
        readonly Action<string> log;
        readonly Dictionary<string, byte[]> drawn = new Dictionary<string, byte[]>();
        readonly Dictionary<string, Sprite> known = new Dictionary<string, Sprite>();
        readonly Queue<string> wanted = new Queue<string>();
        readonly HashSet<string> asked = new HashSet<string>();
        tk2dSpriteAnimation hud;
        int scans;
        float resume;

        public Icons(Studio studio, Action<string> log) { this.studio = studio; this.log = log; }

        public void NewConnection() { asked.Clear(); wanted.Clear(); }

        /// <summary>Queues an icon and gives back its name for the page.</summary>
        public string Want(string name)
        {
            if (asked.Add(name)) wanted.Enqueue(name);
            return name;
        }

        public string Want(Sprite sprite)
        {
            if (sprite == null) return "";
            known[sprite.name] = sprite;
            return Want(sprite.name);
        }

        public void Work(Link link)
        {
            if (wanted.Count == 0 || Time.unscaledTime < resume) return;
            string name = wanted.Dequeue();
            byte[] png;
            if (!drawn.TryGetValue(name, out png))
            {
                drawn[name] = png = Draw(name);
                if (png == null) log("no art for " + name);
            }
            if (png == null) return;
            link.SendImage("icon:" + name, 1, png);
            resume = Time.unscaledTime + png.Length * 1.34f / BytesPerSecond;
        }

        byte[] Draw(string name)
        {
            var go = new GameObject("HollowKnightDS icon") { layer = studio.Layer };
            go.transform.SetParent(studio.Root, false);
            go.transform.localPosition = new Vector3(0f, 1000f, 0f);
            try
            {
                if (name.StartsWith("hud:")) { if (!AddHud(go, name.Substring(4))) return null; }
                else
                {
                    var sprite = Find(name);
                    if (sprite == null) return null;
                    go.AddComponent<SpriteRenderer>().sprite = sprite;
                }
                Bounds b = go.GetComponent<Renderer>().bounds;
                if (b.size.x < 1e-4f || b.size.y < 1e-4f) return null;
                var tex = studio.Shoot(b.center, b.size.x, b.size.y, Size, Color.clear);
                byte[] png = ImageConversion.EncodeToPNG(tex);
                UnityEngine.Object.Destroy(tex);
                return png;
            }
            finally { go.SetActive(false); UnityEngine.Object.Destroy(go); }
        }

        Sprite Find(string name)
        {
            Sprite s;
            if (known.TryGetValue(name, out s) && s != null) return s;
            if (scans++ > 40) return null;   // looking through everything loaded is slow; names come from the game, so this is rare
            foreach (var each in Resources.FindObjectsOfTypeAll<Sprite>()) known[each.name] = each;
            return known.TryGetValue(name, out s) ? s : null;
        }

        bool AddHud(GameObject go, string clip)
        {
            if (hud == null)
                foreach (var a in Resources.FindObjectsOfTypeAll<tk2dSpriteAnimator>())
                    if (a.name == "Health 1" && a.Library != null) { hud = a.Library; break; }
            var c = hud != null ? hud.GetClipByName(clip) : null;
            if (c == null || c.frames.Length == 0) return false;
            tk2dSprite.AddComponent(go, c.frames[0].spriteCollection, c.frames[0].spriteId).ForceBuild();
            return true;
        }
    }
}
