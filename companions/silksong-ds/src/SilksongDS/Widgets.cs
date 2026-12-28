// The needle, mask shards, spool and heart are not single pictures: the game switches parts of a small scene on and off when
// its inventory opens. That idea, and which widgets to use, come from SilksongAndroid (MIT), DsGameArt.cs.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SilksongDS
{
    /// <summary>
    /// The arranged pieces of the inventory's left side. Works on copies that never wake up, so the game's own inventory is
    /// left alone.
    /// </summary>
    internal sealed class Widgets
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly FieldInfo FName = Hands.Need(typeof(InventoryItemBasic), "displayName"), FDesc = Hands.Need(typeof(InventoryItemBasic), "description");
        static readonly FieldInfo FGate = Hands.Need(typeof(PlayerDataTestResponse), "test");

        internal sealed class Entry { public string Id, Icon, Name, Desc; }

        struct Part { public Sprite Sprite; public Vector3 At, Scale; public Quaternion Turn; public bool FlipX, FlipY; public Color Colour; public int Layer, Order; public float Z; }

        readonly Icons icons;
        readonly GameObject shelf;
        readonly List<Entry> body = new List<Entry>();
        readonly Dictionary<string, List<Part>> arranged = new Dictionary<string, List<Part>>();
        Transform inventory, ring;
        string made;
        float nextLook;

        public Widgets(Icons icons, Transform parent)
        {
            this.icons = icons;
            shelf = new GameObject("SilksongDS shelf");
            shelf.SetActive(false);
            shelf.transform.SetParent(parent, false);
        }

        Transform Inventory()
        {
            if (inventory != null) return inventory;
            if (Time.unscaledTime < nextLook) return null;
            nextLook = Time.unscaledTime + 5f;
            foreach (var l in Resources.FindObjectsOfTypeAll<InventoryPaneList>()) if (l.gameObject.scene.IsValid()) { inventory = l.transform; break; }
            ring = null; made = null;
            if (inventory != null) foreach (var t in inventory.GetComponentsInChildren<Transform>(true)) if (t.name == "Radial Layout") { ring = t; break; }
            return inventory;
        }

        /// <summary>Whether the game's own inventory has its journal tab by now.</summary>
        public bool JournalOpen()
        {
            var from = Inventory();
            var pane = from != null ? from.GetComponent<InventoryPaneList>().GetPane(InventoryPaneList.PaneTypes.Journal) : null;
            return pane != null && pane.IsAvailable;
        }

        /// <summary>The needle, mask shards, spool pieces and silk heart, for as far as the save has them.</summary>
        public List<Entry> Body(PlayerData pd, bool bare)
        {
            var from = Inventory();
            if (from == null) return body;
            string now = pd.nailUpgrades + "." + pd.heartPieces + "." + pd.maxHealthBase + "." + pd.silkSpoolParts + "." + pd.silkMax + "." + pd.silkRegenMax + "." + bare + "." + TeamCherry.Localization.Language.CurrentLanguage();
            if (now == made) return body;
            made = now;
            body.Clear();
            Add<InventoryItemNail>("needle", from, now);
            Add<InventoryItemHeartPieces>("mask", from, now);
            Add<InventoryItemSpoolPieces>("spool", from, now);
            Add<InventoryItemSpool>("heart", from, now);
            return body;
        }

        void Add<T>(string id, Transform from, string now) where T : InventoryItemSelectable
        {
            var real = from.GetComponentInChildren<T>(true);
            if (real == null) return;
            var copy = UnityEngine.Object.Instantiate(real.gameObject, shelf.transform, false);
            try
            {
                var item = copy.GetComponent<T>();
                copy.SetActive(true);
                var spool = item as InventoryItemSpool;
                if (spool != null) Heart(spool);
                else typeof(T).GetMethod("UpdateState", Any).Invoke(item, null);
                if (!copy.activeSelf) return;   // the game hides it until there is something to show
                body.Add(new Entry { Id = id, Name = Say.Clean(item.DisplayName), Desc = Say.Clean(item.Description), Icon = Picture(id + ":" + now, copy.transform, 224) });
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }

        // What InventoryItemSpool.UpdateDisplay does, without the "new item" bookkeeping around it.
        static void Heart(InventoryItemSpool item)
        {
            int have = PlayerData.instance.silkRegenMax;
            var wide = (GameObject)Get(item, "wideVer"); var slim = (GameObject)Get(item, "slimVer"); var heart = (GameObject)Get(item, "heartVer");
            wide.SetActive(false); slim.SetActive(false); heart.SetActive(have > 0);
            if (have > 0)
            {
                var hearts = (GameObject[])Get(item, "hearts");
                for (int i = 0; i < hearts.Length; i++) hearts[i].SetActive(have > i);
                return;
            }
            bool any = false;
            var parent = (Transform)Get(item, "conditionalParent");
            if (parent != null) foreach (Transform t in parent) { var c = t.GetComponent<InventoryItemConditional>(); if (c != null && c.Test.IsFulfilled) any = true; }
            (any ? slim : wide).SetActive(true);
        }

        static object Get(object o, string field) { return Hands.Need(o.GetType(), field).GetValue(o); }

        /// <summary>The abilities the save has, by the game's own test for each.</summary>
        public List<Entry> Abilities()
        {
            var list = new List<Entry>();
            if (Inventory() == null || ring == null) return list;
            foreach (Transform t in ring)
            {
                var c = t.GetComponent<InventoryItemConditional>();
                if (c == null || c.Test != null && !c.Test.IsFulfilled) continue;
                string icon = Picture("ability:" + t.name, t, 96);
                if (icon == "") continue;
                list.Add(new Entry { Id = t.name, Icon = icon, Name = Say.Clean((TeamCherry.Localization.LocalisedString)FName.GetValue(c)), Desc = Say.Clean((TeamCherry.Localization.LocalisedString)FDesc.GetValue(c)) });
            }
            return list;
        }

        string Picture(string name, Transform root, int size)
        {
            List<Part> parts;
            if (!arranged.TryGetValue(name, out parts)) arranged[name] = parts = Arrange(root);
            if (parts.Count == 0) return "";
            return icons.Want(name, size, delegate(GameObject go)
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    var p = parts[i];
                    var piece = new GameObject("part").transform;
                    piece.SetParent(go.transform, false);
                    piece.localPosition = p.At; piece.localRotation = p.Turn; piece.localScale = p.Scale;
                    var r = piece.gameObject.AddComponent<SpriteRenderer>();
                    r.sprite = p.Sprite; r.flipX = p.FlipX; r.flipY = p.FlipY; r.color = p.Colour; r.sortingOrder = i;
                }
                return true;
            });
        }

        static List<Part> Arrange(Transform root)
        {
            var parts = new List<Part>();
            foreach (var r in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (r.sprite == null || r.name.IndexOf("Orb", StringComparison.OrdinalIgnoreCase) >= 0 || !Shown(r.transform, root)) continue;
                var at = root.InverseTransformPoint(r.transform.position);
                parts.Add(new Part
                {
                    Sprite = r.sprite, At = new Vector3(at.x, at.y, 0f), Turn = Quaternion.Inverse(root.rotation) * r.transform.rotation, Scale = Relative(r.transform, root),
                    FlipX = r.flipX, FlipY = r.flipY, Colour = new Color(r.color.r, r.color.g, r.color.b, 1f),   // a closed inventory is faded out
                    Layer = SortingLayer.GetLayerValueFromID(r.sortingLayerID), Order = r.sortingOrder, Z = at.z
                });
            }
            parts.Sort(delegate(Part a, Part b) { return a.Layer != b.Layer ? a.Layer.CompareTo(b.Layer) : a.Order != b.Order ? a.Order.CompareTo(b.Order) : b.Z.CompareTo(a.Z); });
            return parts;
        }

        static Vector3 Relative(Transform t, Transform root)
        {
            var s = Vector3.one;
            for (; t != null && t != root; t = t.parent) s = Vector3.Scale(s, t.localScale);
            return s;
        }

        // Closed panes are switched off as a whole, so only look as far up as the widget itself.
        static bool Shown(Transform t, Transform root)
        {
            for (; t != null; t = t.parent)
            {
                if (t != root && !t.gameObject.activeSelf) return false;
                var gate = t.GetComponent<PlayerDataTestResponse>();
                if (gate != null)
                {
                    var test = FGate.GetValue(gate) as PlayerDataTest;
                    if (test != null && test.IsDefined && !test.IsFulfilled) return false;
                }
                if (t == root) break;
            }
            return true;
        }
    }

    /// <summary>The game's text without its markup.</summary>
    internal static class Say
    {
        static readonly System.Text.RegularExpressions.Regex Tags = new System.Text.RegularExpressions.Regex("<[^>]*>");

        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = Tags.Replace(s.Replace("<br>", "\n").Replace("\r", ""), "").Trim();
            return s.StartsWith("!!") && s.EndsWith("!!") ? "" : s;   // how the game marks missing text
        }
    }
}
