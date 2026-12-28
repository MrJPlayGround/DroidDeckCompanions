using System;

using UnityEngine;

namespace SilksongDS
{
    /// <summary>A camera no game object is ever in front of, on a layer of its own, that turns game art into textures.</summary>
    internal sealed class Studio
    {
        static readonly Vector3 FarAway = new Vector3(5000f, 5000f, 0f);   // out of every game camera's view

        // Depths of the game's two map cameras, 30 to 42 and 42 to 50, seen from its map at 43.
        const float Away = 100f, PinsFrom = -13f, RoomsFrom = -1f, RoomsTo = 7f;

        public readonly Transform Root;
        public readonly int Layer;
        readonly Camera camera;

        public Studio(Transform parent)
        {
            Layer = FreeLayer();
            Root = new GameObject("SilksongDS studio").transform;
            Root.SetParent(parent, false);
            Root.position = FarAway;
            var c = new GameObject("SilksongDS camera");
            c.transform.SetParent(Root, false);
            camera = c.AddComponent<Camera>();
            camera.enabled = false;   // only ever rendered by hand
            camera.orthographic = true;
            camera.cullingMask = 1 << Layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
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
            camera.transform.position = new Vector3(centre.x, centre.y, Root.position.z - Away);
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
                // As the game does it: rooms first, then pins, arrows and names on top whatever their sorting order.
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.nearClipPlane = Away + RoomsFrom; camera.farClipPlane = Away + RoomsTo;
                camera.Render();
                camera.clearFlags = CameraClearFlags.Depth;
                camera.nearClipPlane = Away + PinsFrom; camera.farClipPlane = Away + RoomsFrom;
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
}
