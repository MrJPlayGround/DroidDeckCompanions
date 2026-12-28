// What the page shows next to the map, as JSON lines. Only reads. Which of the game's lists are safe to read, and how its
// screens fill them, was learned from SilksongAndroid (MIT): DsLoadoutScreen, DsTasksScreen, DsJournalScreen, DsGameArt.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace SilksongDS
{
    internal sealed class Panes
    {
        const int MostIcons = 12;
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        readonly Icons icons;
        readonly Widgets widgets;
        readonly List<EnemyJournalRecord> page = new List<EnemyJournalRecord>();
        StringBuilder b;
        tk2dSpriteAnimation hud;
        InventoryFloatingToolSlots floating;
        float nextLook, nextHud;
        int journalNow;
        bool journalOpen;

        public Panes(Icons icons, Widgets widgets) { this.icons = icons; this.widgets = widgets; }

        // ---- HUD ----

        public string Hud(PlayerData pd)
        {
            return "{\"t\":\"hud\",\"hp\":" + pd.health + ",\"max\":" + pd.CurrentMaxHealth + ",\"blue\":" + pd.healthBlue + ",\"silk\":" + pd.silk + ",\"silkMax\":" + pd.CurrentSilkMax +
                ",\"cost\":" + pd.SilkSkillCost + ",\"broken\":" + Bool(pd.IsSilkSpoolBroken) + ",\"geo\":" + pd.geo + ",\"shards\":" + pd.ShellShards + ",\"journal\":" + Bool(journalOpen) +
                ",\"art\":[" + Link.Quote(Clip("Health Idle")) + "," + Link.Quote(Clip("Health Empty")) + "," + Link.Quote(Clip("Blue Idle")) + "," +
                Link.Quote(Clip("Coin Idle")) + "," + Link.Quote(Clip("Shard Idle")) + "]}";
        }

        string Clip(string clip)
        {
            if (hud == null)
            {
                if (Time.unscaledTime < nextHud) return "";
                nextHud = Time.unscaledTime + 5f;
                foreach (var a in Resources.FindObjectsOfTypeAll<tk2dSpriteAnimator>()) if (a.name == "Health 1" && a.Library != null) { hud = a.Library; break; }
                if (hud == null) return "";
            }
            var library = hud;
            return icons.Want("hud:" + clip, 64, delegate(GameObject go)
            {
                var c = library.GetClipByName(clip);
                if (c == null || c.frames.Length == 0) return false;
                tk2dSprite.AddComponent(go, c.frames[0].spriteCollection, c.frames[0].spriteId).ForceBuild();
                return true;
            });
        }

        // ---- Tools and crests ----

        public string Tools(PlayerData pd)
        {
            b = new StringBuilder("{\"t\":\"tools\",\"crest\":");
            var crest = ToolItemManager.GetCrestByName(pd.CurrentCrestID);
            if (crest == null || crest.CrestSprite == null) b.Append("null"); else Crest(crest);
            b.Append(",\"extra\":[");
            Extra(pd);
            b.Append("],\"crests\":[");
            bool first = true;
            foreach (var c in ToolItemManager.GetAllCrests())
            {
                if (c == null || !c.IsVisible) continue;
                Open(ref first, "crest:" + c.name, icons.Want(c.CrestSprite, 320), c.DisplayName, c.Description);
                b.Append(",\"on\":").Append(Bool(c == crest)).Append('}');
            }
            b.Append("],\"list\":[");
            first = true;
            foreach (var t in ToolItemManager.GetAllTools())
            {
                if (t == null || !t.IsUnlockedNotHidden) continue;   // nothing about tools the player has not found
                Open(ref first, t.name, icons.Want(t.InventorySpriteBase), t.DisplayName, t.Description);
                b.Append(",\"type\":").Append((int)t.Type).Append(",\"on\":").Append(Bool(t.IsEquipped));
                if (t.DisplayAmountText) b.Append(",\"n\":").Append(t.SavedData.AmountLeft).Append(",\"of\":").Append(ToolItemManager.GetToolStorageAmount(t));
                b.Append('}');
            }
            return b.Append("]}").ToString();
        }

        void Crest(ToolCrest crest)
        {
            var art = crest.CrestSprite.bounds;   // the slots are placed around the sprite's own origin
            b.Append("{\"icon\":").Append(Link.Quote(icons.Want(crest.CrestSprite, 320))).Append(",\"name\":").Append(Link.Quote(Say.Clean(crest.DisplayName)))
                .Append(",\"x\":").Append(Link.Num(art.min.x)).Append(",\"y\":").Append(Link.Num(-art.max.y)).Append(",\"w\":").Append(Link.Num(art.size.x)).Append(",\"h\":").Append(Link.Num(art.size.y)).Append(",\"slots\":[");
            var slots = crest.Slots;
            var saved = crest.SaveData.Slots;
            var held = ToolItemManager.GetEquippedToolsForCrest(crest.name);
            for (int i = 0; i < slots.Length; i++)
            {
                bool locked = slots[i].IsLocked && (saved == null || i >= saved.Count || !saved[i].IsUnlocked);
                var tool = held != null && i < held.Count ? held[i] : null;
                if (i > 0) b.Append(',');
                b.Append("{\"x\":").Append(Link.Num(slots[i].Position.x)).Append(",\"y\":").Append(Link.Num(-slots[i].Position.y)).Append(",\"type\":").Append((int)slots[i].Type)
                    .Append(",\"locked\":").Append(Bool(locked)).Append(",\"tool\":").Append(Link.Quote(tool != null && !locked ? tool.name : "")).Append('}');
            }
            b.Append("]}");
        }

        // The slots beside the crest that the player buys later on.
        void Extra(PlayerData pd)
        {
            if (floating == null && Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + 5f;
                foreach (var f in Resources.FindObjectsOfTypeAll<InventoryFloatingToolSlots>()) if (f.gameObject.scene.IsValid()) { floating = f; break; }
            }
            var cursed = GlobalSettings.Gameplay.CursedCrest;
            if (floating == null || cursed != null && cursed.IsEquipped) return;
            object now = null;
            foreach (object config in (Array)Hands.Need(typeof(InventoryFloatingToolSlots), "configs").GetValue(floating))
            {
                var test = (PlayerDataTest)Field(config, "Condition");
                if (test != null && test.IsFulfilled) now = config;
            }
            if (now == null) return;
            bool first = true;
            foreach (object slot in (Array)Field(now, "Slots"))
            {
                if (!first) b.Append(',');
                first = false;
                b.Append("{\"type\":").Append((int)(ToolItemType)Field(slot, "Type")).Append(",\"tool\":").Append(Link.Quote(pd.ExtraToolEquips.GetData((string)Field(slot, "Id")).EquippedTool)).Append('}');
            }
        }

        static object Field(object o, string name) { return o.GetType().GetField(name, Any).GetValue(o); }

        // ---- Tasks ----

        public string Tasks()
        {
            b = new StringBuilder("{\"t\":\"tasks\",\"list\":[");
            bool first = true;
            foreach (var q in QuestManager.GetAllQuests())
            {
                if (q == null || !q.IsAccepted || q.IsHidden) continue;   // the rest is not in the game's own list either
                var full = q as FullQuestBase;
                var type = q.QuestType;
                bool done = full != null && full.IsCompleted, ready = full != null && !done && full.CanComplete && Counts(full);
                Open(ref first, q.name, type != null ? icons.Want(type.Icon) : "", q.DisplayName, q.GetDescription(BasicQuestBase.ReadSource.Inventory));
                b.Append(",\"main\":").Append(Bool(q is MainQuest)).Append(",\"done\":").Append(Bool(done)).Append(",\"ready\":").Append(Bool(ready));
                if (type != null)
                {
                    b.Append(",\"type\":").Append(Link.Quote(Say.Clean(type.DisplayName)));
                    var c = type.TextColor;
                    if (c.a > 0.1f && c.r + c.g + c.b > 0.1f) b.Append(",\"color\":\"#").Append(ColorUtility.ToHtmlStringRGB(c)).Append('"');
                }
                if (full != null && !done) Progress(full);
                b.Append('}');
            }
            return b.Append("]}").ToString();
        }

        // A task with nothing to count is always "complete" to the game.
        static bool Counts(FullQuestBase full)
        {
            foreach (var t in full.Targets) if (t.Count > 0) return true;
            return false;
        }

        void Progress(FullQuestBase full)
        {
            var list = full.ListCounterType;
            var desc = full.DescCounterType;
            int have = 0, need = 0;
            var targets = new List<FullQuestBase.QuestTarget>();
            var counts = new List<int>();
            foreach (var pair in full.TargetsAndCounters)
            {
                if (pair.Item1.Count <= 0) continue;
                int n = Mathf.Min(full.GetCollectedCountOverride(pair.Item1, pair.Item2), pair.Item1.Count);
                targets.Add(pair.Item1); counts.Add(n);
                have += n; need += pair.Item1.Count;
            }
            if (need == 0) return;
            if (list != FullQuestBase.ListCounterTypes.None || desc == FullQuestBase.DescCounterTypes.ProgressBar)
            {
                b.Append(",\"have\":").Append(have);
                if (!full.HideMax) b.Append(",\"need\":").Append(need);   // some tasks do not tell how many there are
            }
            bool each = desc == FullQuestBase.DescCounterTypes.Icons && need <= MostIcons;
            if (!each && desc != FullQuestBase.DescCounterTypes.Icons && desc != FullQuestBase.DescCounterTypes.Text) return;
            b.Append(",\"steps\":[");
            bool first = true;
            for (int i = 0; i < targets.Count; i++)
            {
                if (!each)
                {
                    if (!first) b.Append(',');
                    first = false;
                    b.Append("{\"icon\":").Append(Link.Quote(icons.Want(full.GetCounterSpriteOverride(targets[i], 0)))).Append(",\"have\":").Append(counts[i]).Append(",\"need\":").Append(targets[i].Count).Append('}');
                    continue;
                }
                for (int k = 0; k < targets[i].Count; k++)
                {
                    if (!first) b.Append(',');
                    first = false;
                    b.Append("{\"icon\":").Append(Link.Quote(icons.Want(full.GetCounterSpriteOverride(targets[i], k)))).Append(",\"on\":").Append(Bool(k < counts[i])).Append('}');
                }
            }
            b.Append(']');
        }

        // ---- Inventory ----

        public string Inventory(PlayerData pd)
        {
            bool bare = CollectableItemManager.IsInHiddenMode();
            b = new StringBuilder("{\"t\":\"inv\",\"groups\":[[");
            bool first = true;
            foreach (var e in widgets.Body(pd, bare)) { Open(ref first, e.Id, e.Icon, e.Name, e.Desc); b.Append(",\"big\":true}"); }
            b.Append("],[");
            first = true;
            if (!bare) foreach (var e in widgets.Abilities()) { Open(ref first, e.Id, e.Icon, e.Name, e.Desc); b.Append('}'); }
            b.Append("],[");
            var use = new List<CollectableItem>();
            first = true;
            var all = ManagerSingleton<CollectableItemManager>.Instance;
            // Not GetCollectedItems: that one also tells each item it was looked at.
            if (all != null)
                foreach (var item in all.GetAllCollectables())
                {
                    if (item == null || !item.IsVisible || bare && !item.IsVisibleWithBareInventory && item.SaveData.AmountWhileHidden <= 0) continue;
                    if (item.IsConsumable()) use.Add(item); else Item(ref first, item);
                }
            b.Append("],[");
            first = true;
            foreach (var item in use) Item(ref first, item);
            return b.Append("]]}").ToString();
        }

        void Item(ref bool first, CollectableItem item)
        {
            const CollectableItem.ReadSource From = CollectableItem.ReadSource.Inventory;
            Open(ref first, item.name, icons.Want(item.GetIcon(From)), item.GetDisplayName(From), item.GetDescription(From));
            if (item.DisplayAmount) b.Append(",\"n\":").Append(item.CollectedAmount);
            b.Append('}');
        }

        // ---- Journal ----

        public bool JournalOpen() { return journalOpen = widgets.JournalOpen(); }

        /// <summary>The texts, only when a creature was added or finished; null when nothing changed.</summary>
        public string Journal(PlayerData pd, bool again)
        {
            // The game's own choice: everything once Farsight is built, before that only what was hunted.
            var records = pd.ConstructedFarsight ? EnemyJournalManager.GetRequiredEnemies() : EnemyJournalManager.GetKilledEnemies();
            int now = 17 * 31 + (int)TeamCherry.Localization.Language.CurrentLanguage();
            foreach (var r in records) now = now * 31 + r.GetInstanceID() * 4 + (r.IsVisible ? 1 : 0) + (r.KillCount >= r.KillsRequired ? 2 : 0);
            if (!again && now == journalNow) return null;
            journalNow = now;
            page.Clear();
            page.AddRange(records);
            b = new StringBuilder("{\"t\":\"journal\",\"list\":[");
            bool first = true;
            foreach (var r in page)
            {
                bool seen = r.IsVisible, done = seen && r.KillCount >= r.KillsRequired;
                Open(ref first, r.name, seen ? icons.Want(r.IconSprite != null ? r.IconSprite : r.EnemySprite) : "", seen ? (string)r.DisplayName : "", seen ? (string)r.Description : "");
                b.Append(",\"need\":").Append(r.KillsRequired);
                if (done) b.Append(",\"notes\":").Append(Link.Quote(Say.Clean(r.Notes)));   // locked until then in the game too
                b.Append('}');
            }
            return b.Append("]}").ToString();
        }

        /// <summary>How many of each the player beat, in the order of the journal.</summary>
        public string Kills()
        {
            var s = new StringBuilder("{\"t\":\"kills\",\"n\":[");
            for (int i = 0; i < page.Count; i++) { if (i > 0) s.Append(','); s.Append(page[i].KillCount); }
            return s.Append("]}").ToString();
        }

        // ---- shared ----

        void Open(ref bool first, string id, string icon, string name, string desc)
        {
            if (!first) b.Append(',');
            first = false;
            b.Append("{\"id\":").Append(Link.Quote(id)).Append(",\"icon\":").Append(Link.Quote(icon)).Append(",\"name\":").Append(Link.Quote(Say.Clean(name))).Append(",\"desc\":").Append(Link.Quote(Say.Clean(desc)));
        }

        static string Bool(bool v) { return v ? "true" : "false"; }
    }
}
