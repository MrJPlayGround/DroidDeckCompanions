using System;
using System.Collections.Generic;
using UnityEngine;

namespace SilksongDS
{
    /// <summary>
    /// The game's own art as PNGs, by name. Each is drawn once, at most one per frame, and sent once per connection, slowly
    /// enough that DroidDeck never has more than a little of it waiting.
    /// </summary>
    internal sealed class Icons
    {
        const float BytesPerSecond = 700000f;

        sealed class Order { public int Size; public Func<GameObject, bool> Build; public byte[] Png; public bool Done; }

        readonly Studio studio;
        readonly Action<string> log;
        readonly Dictionary<string, Order> orders = new Dictionary<string, Order>();
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        readonly Queue<string> wanted = new Queue<string>();
        readonly HashSet<string> asked = new HashSet<string>();
        float resume;

        public Icons(Studio studio, Action<string> log) { this.studio = studio; this.log = log; }

        public int Waiting { get { return wanted.Count; } }

        public void NewConnection() { asked.Clear(); wanted.Clear(); }

        /// <summary>Queues a piece of art and gives back its name for the page. Build puts its renderers on the object it gets.</summary>
        public string Want(string name, int size, Func<GameObject, bool> build)
        {
            if (!orders.ContainsKey(name)) orders[name] = new Order { Size = size, Build = build };
            if (asked.Add(name)) wanted.Enqueue(name);
            return name;
        }

        public string Want(Sprite sprite, int size = 96)
        {
            if (sprite == null) return "";
            string name = sprite.name;
            Sprite had;
            // Different art sometimes shares a name; the same art loaded again does not count as different.
            for (int n = 2; sprites.TryGetValue(name, out had) && had != null && had != sprite && !Same(had, sprite); n++) name = sprite.name + "~" + n;
            sprites[name] = sprite;
            return Want(name, size, delegate(GameObject go) { go.AddComponent<SpriteRenderer>().sprite = sprite; return sprite != null; });
        }

        static bool Same(Sprite a, Sprite b)
        {
            return a.rect == b.rect && a.bounds == b.bounds && (a.texture == b.texture || a.texture != null && b.texture != null && a.texture.name == b.texture.name && a.textureRect == b.textureRect);
        }

        public void Work(Link link)
        {
            if (wanted.Count == 0 || Time.unscaledTime < resume) return;
            string name = wanted.Dequeue();
            var order = orders[name];
            if (!order.Done)
            {
                order.Done = true;
                order.Png = Draw(order);
                order.Build = null;
                if (order.Png == null) log("no art for " + name);
            }
            if (order.Png == null) return;
            link.SendImage("icon:" + name, 1, order.Png);
            resume = Time.unscaledTime + order.Png.Length * 1.34f / BytesPerSecond;
        }

        byte[] Draw(Order order)
        {
            var go = new GameObject("SilksongDS icon");
            go.transform.SetParent(studio.Root, false);
            go.transform.localPosition = new Vector3(0f, 1000f, 0f);
            try
            {
                if (!order.Build(go)) return null;
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = studio.Layer;
                bool any = false;
                var b = new Bounds();
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    if (any) b.Encapsulate(r.bounds); else b = r.bounds;
                    any = true;
                }
                if (!any || b.size.x < 1e-4f || b.size.y < 1e-4f) return null;
                var tex = studio.Shoot(b.center, b.size.x, b.size.y, order.Size, Color.clear);
                byte[] png = ImageConversion.EncodeToPNG(tex);
                UnityEngine.Object.Destroy(tex);
                return png;
            }
            finally { go.SetActive(false); UnityEngine.Object.Destroy(go); }
        }
    }
}
