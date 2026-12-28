// What the HUD, Charms, Inventory and Journal show, as JSON lines. Only reads PlayerData.
// The equipment order and gates follow HK: Dual Souls by igawa6 (MIT), Assets/HKDualScreen.Bottom.Inventory.cs
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace HollowKnightDS
{
    internal sealed class Panes
    {
        readonly Icons icons;
        List<int> charmOrder;
        CharmDisplay charmArt;

        public Panes(Icons icons) { this.icons = icons; }

        // ---- HUD ----

        public string Hud(PlayerData pd)
        {
            return "{\"t\":\"hud\",\"hp\":" + pd.health + ",\"max\":" + pd.maxHealth + ",\"blue\":" + pd.healthBlue +
                ",\"joni\":" + Bool(pd.equippedCharm_27) + ",\"soul\":" + pd.MPCharge + ",\"soulMax\":" + pd.maxMP +
                ",\"spare\":" + pd.MPReserve + ",\"spareMax\":" + pd.MPReserveMax + ",\"geo\":" + pd.geo + ",\"journal\":" + Bool(pd.hasJournal) +
                ",\"art\":[" + Link.Quote(icons.Want("hud:Health Idle")) + "," + Link.Quote(icons.Want("hud:Health Empty")) + "," +
                Link.Quote(icons.Want("hud:Blue Idle")) + "," + Link.Quote(icons.Want("hud:Coin Idle")) + "]}";
        }

        // ---- Charms ----

        public string Charms(PlayerData pd)
        {
            var order = CharmOrder();
            if (order == null || CharmIconList.Instance == null) return null;
            var b = new StringBuilder("{\"t\":\"charms\",\"used\":").Append(pd.charmSlotsFilled).Append(",\"slots\":").Append(pd.charmSlots)
                .Append(",\"over\":").Append(Bool(pd.overcharmed)).Append(",\"pip\":").Append(Link.Quote(icons.Want("charm_UI__0000_charm_cost_02_lit"))).Append(",\"list\":[");
            for (int i = 0; i < order.Count; i++)
            {
                int n = order[i];
                if (i > 0) b.Append(',');
                b.Append("{\"id\":").Append(n);
                if (pd.GetBool("gotCharm_" + n))   // nothing about charms the player has not found
                {
                    string name = "", desc = "";
                    bool broken = (n >= 23 && n <= 25) && pd.GetBool("brokenCharm_" + n);
                    if (broken) desc = "_BROKEN";   // the _BRK names are the repair shop's
                    else if (n == 23 && pd.fragileHealth_unbreakable || n == 24 && pd.fragileGreed_unbreakable || n == 25 && pd.fragileStrength_unbreakable) name = desc = "_G";
                    else if (n == 36) name = desc = pd.royalCharmState > 3 ? "_C" : pd.royalCharmState == 3 ? "_B" : "_A";
                    else if (n == 40 && pd.grimmChildLevel == 5) name = desc = "_N";
                    else if (n == 40 && pd.grimmChildLevel == 4) desc = "_F";
                    b.Append(",\"icon\":").Append(Link.Quote(CharmIcon(pd, n, broken)))
                        .Append(",\"name\":").Append(Link.Quote(Text("CHARM_NAME_" + n + name, "CHARM_NAME_" + n)))
                        .Append(",\"desc\":").Append(Link.Quote(Text("CHARM_DESC_" + n + desc, "CHARM_DESC_" + n)))
                        .Append(",\"cost\":").Append(pd.GetInt("charmCost_" + n))
                        .Append(",\"on\":").Append(Bool(pd.GetBool("equippedCharm_" + n)))
                        .Append(",\"broken\":").Append(Bool(broken));
                }
                b.Append('}');
            }
            return b.Append("]}").ToString();
        }

        string CharmIcon(PlayerData pd, int n, bool broken)
        {
            if (n == 36 && pd.royalCharmState < 3) return icons.Want(pd.royalCharmState == 2 ? "charm_white_right" : "charm_white_left");
            if (n == 36 || broken)
            {
                if (charmArt == null)
                    foreach (var c in Resources.FindObjectsOfTypeAll<CharmDisplay>()) if (c.whiteCharm != null && c.brokenGlassHP != null) { charmArt = c; break; }
                if (charmArt != null)
                    return icons.Want(n == 36 ? (pd.royalCharmState > 3 ? charmArt.blackCharm : charmArt.whiteCharm)
                        : n == 23 ? charmArt.brokenGlassHP : n == 24 ? charmArt.brokenGlassGeo : charmArt.brokenGlassAttack);
            }
            return icons.Want(CharmIconList.Instance.GetSprite(n));
        }

        // The order of the game's own charm screen, read from where it puts them: rows from the top, each from the left.
        List<int> CharmOrder()
        {
            if (charmOrder != null) return charmOrder;
            var slots = new List<InvCharmBackboard>();
            foreach (var s in Resources.FindObjectsOfTypeAll<InvCharmBackboard>()) if (s.gameObject.scene.IsValid()) slots.Add(s);
            if (slots.Count < 40) return null;
            slots.Sort(delegate(InvCharmBackboard a, InvCharmBackboard c)
            {
                int ya = Mathf.RoundToInt(a.transform.localPosition.y * 4f), yc = Mathf.RoundToInt(c.transform.localPosition.y * 4f);
                return ya != yc ? yc.CompareTo(ya) : a.transform.localPosition.x.CompareTo(c.transform.localPosition.x);
            });
            var order = new List<int>();
            foreach (var s in slots) if (!order.Contains(s.charmNum)) order.Add(s.charmNum);
            return charmOrder = order;
        }

        // ---- Inventory ----

        StringBuilder items;
        bool first;

        public string Inventory(PlayerData pd)
        {
            items = new StringBuilder("{\"t\":\"inv\",\"groups\":["); first = true;

            Group();
            string[] nails = { "Inv_0033_inv_nail_01", "nail_upgrade_0002_sharpened_nail", "nail_upgrade_0001_channel-nail", "nail_upgrade_03_coil_nail", "nail_upgrade_0000_pure-nail" };
            int nail = Mathf.Clamp(pd.nailSmithUpgrades, 0, 4);
            Item(true, "NAIL" + (nail + 1), nails[nail]);
            Item(pd.hasDreamNail, pd.dreamNailUpgraded ? "DREAMNAIL_B" : "DREAMNAIL_A", pd.dreamNailUpgraded ? "dream_nail_0000_4" : "dream_nail_0003_1", pd.dreamOrbs);
            Item(pd.hasDreamGate, "DREAMGATE", "dream_gate_inv_icon");
            // The game's own names are crossed: its "dash slash" is Great Slash and its "upward slash" is Dash Slash.
            Item(pd.hasCyclone, "ART_CYCLONE", "Inv_0023_inv_whirlwind_skill");
            Item(pd.hasUpwardSlash, "ART_UPPER", "Inv_0022_inv_uppercut_skill");
            Item(pd.hasDashSlash, "ART_DASH", "Inv_0021_inv_dash_strike_skill");
            Item(true, "SPELL_FOCUS", "Inv_0029_spell_core");
            Spell(pd.fireballLevel, "SPELL_FIREBALL", "Inv_0025_spell_fireball_01");
            Spell(pd.quakeLevel, "SPELL_QUAKE", "Inv_0026_spell_quake_01");
            Spell(pd.screamLevel, "SPELL_SCREAM", "Inv_0024_spell_scream_01");
            bool allMasks = pd.maxHealthBase >= pd.maxHealthCap;
            string[] shards = { "HP_UI_010007", "HP_UI_020007", "HP_UI_030007", "HP_UI_040004" };
            int shard = Mathf.Clamp(pd.heartPieces, 0, 3);
            Item(allMasks || shard > 0, allMasks ? "HEARTPIECE_ALL" : "HEARTPIECE_" + shard, shards[allMasks ? 3 : Mathf.Max(0, shard - 1)]);
            bool allSoul = pd.MPReserveMax >= pd.MPReserveCap;
            int orb = Mathf.Clamp(pd.vesselFragments, 0, 2);
            Item(allSoul || orb > 0, allSoul ? "SOULORBS_ALL" : "SOULORBS_" + orb, allSoul ? "Inv_0031_inv_soul_piece_full" : orb == 2 ? "Inventory_soul_vessel" : "Inventory_soul_vessel_level_01");
            EndGroup();

            Group();
            Item(pd.hasDash || pd.hasShadowDash, pd.hasShadowDash ? "SHADOWDASH" : "DASH", pd.hasShadowDash ? "items__0004_shade_cloak" : "Inv_0015_dash-cloak");
            Item(pd.hasWalljump, "WALLJUMP", "items__0003_mantis-claw");
            Item(pd.hasSuperDash, "SUPERDASH", "items__0000_crystal-heart");
            Item(pd.hasDoubleJump, "DOUBLEJUMP", "items__0002_emperor-wings");
            Item(pd.hasAcidArmour, "ACIDARMOUR", "items__0001_acid-armour");
            Item(pd.hasLantern, "LANTERN", "Lumafly_Lantern0000");
            Item(pd.hasMap && pd.hasQuill, "MAPQUILL", "inv_item_map_quill_combined");
            Item(pd.hasMap && !pd.hasQuill, "MAP", "inv_item__0008_jar_col_map");
            Item(!pd.hasMap && pd.hasQuill, "QUILL", "inv_item__0004_quill");
            Item(pd.hasKingsBrand, "KINGSBRAND", "inv_white_brand");
            Item(pd.hasGodfinder, "GODFINDER", "GG_IU_Godfinder0003");
            EndGroup();

            Group();
            Item(pd.hasTramPass, "TRAM_PASS", "inv_item__0001_tram_pass");
            Item(pd.hasCityKey, "CITYKEY", "inv_item_city_key");
            Item(pd.hasSlykey, "STOREKEY", "inv_item__0002_storeroom_key");
            Item(!pd.hasSlykey && pd.hasWhiteKey && !pd.usedWhiteKey, "WHITEKEY", "Elegant_Key");
            Item(pd.hasLoveKey, "LOVEKEY", "inv_Love_Key");
            string flower = (pd.xunFlowerBroken ? "FLOWER_BROKEN" : "FLOWER") + (pd.xunFlowerGiven ? "_QG" : "");
            Item(pd.hasXunFlower, flower, pd.xunFlowerBroken ? "White_Flower_Half" : "White_Flower_Full");
            Counted(pd.simpleKeys, "SIMPLEKEY", "inv_item__00014_graveyard_key");
            Counted(pd.ore, "ORE", "inv_item__0009_ore");
            Counted(pd.rancidEggs, "RANCIDEGG", "inv_rancid_egg");
            Counted(pd.trinket1, "TRINKET1", "inv_item__0013_wanderers-journal");
            Counted(pd.trinket2, "TRINKET2", "inv_item__0012_hallownest-seal");
            Counted(pd.trinket3, "TRINKET3", "inv_item__0010_Kings_idol");
            Counted(pd.trinket4, "TRINKET4", "inv_item__0011_arcane-egg");
            EndGroup();

            return items.Append("]}").ToString();
        }

        bool firstGroup { get { return items[items.Length - 1] == '['; } }

        void Group() { if (!firstGroup) items.Append(','); items.Append('['); first = true; }

        void EndGroup() { items.Append(']'); }

        void Counted(int n, string key, string icon) { Item(n > 0, key, icon, n); }

        void Spell(int level, string key, string icon) { Item(level > 0, key + Mathf.Min(level, 2), level > 1 ? icon + "_level2" : icon); }

        void Item(bool have, string key, string icon, int count = -1)
        {
            if (!have) return;
            if (!first) items.Append(',');
            first = false;
            string plain = key.Replace("_QG", "");
            items.Append("{\"id\":").Append(Link.Quote(key)).Append(",\"icon\":").Append(Link.Quote(icons.Want(icon)))
                .Append(",\"name\":").Append(Link.Quote(Text("INV_NAME_" + key, "INV_NAME_" + plain)))
                .Append(",\"desc\":").Append(Link.Quote(Text("INV_DESC_" + key, "INV_DESC_" + plain)));
            if (count >= 0) items.Append(",\"n\":").Append(count);
            items.Append('}');
        }

        // ---- Hunter's Journal ----

        JournalList journal;
        float nextLook;
        int journalNow;
        readonly List<Creature> all = new List<Creature>(), met = new List<Creature>(), page = new List<Creature>();

        // The save's fields, looked up once: asking PlayerData by name for every creature takes milliseconds.
        sealed class Creature
        {
            public JournalEntryStats Entry;
            public System.Reflection.FieldInfo Met, Kills;
            public int Left(PlayerData pd) { return Kills == null ? 0 : Mathf.Max(0, (int)Kills.GetValue(pd)); }
        }

        /// <summary>The texts, only when a creature was added or finished; null when nothing changed. Like the game's own list,
        /// it leaves out what the player has not met.</summary>
        public string Journal(PlayerData pd, bool again)
        {
            if (journal == null)
            {
                if (Time.unscaledTime < nextLook) return null;
                nextLook = Time.unscaledTime + 5f;
                foreach (var j in Resources.FindObjectsOfTypeAll<JournalList>()) if (j.list != null && j.list.Length > 0 && j.gameObject.scene.IsValid()) { journal = j; break; }
                if (journal == null) return null;
                all.Clear();
                foreach (var o in journal.list)
                {
                    var e = o != null ? o.GetComponent<JournalEntryStats>() : null;
                    if (e == null) continue;
                    all.Add(new Creature { Entry = e, Met = typeof(PlayerData).GetField("killed" + e.playerDataName), Kills = typeof(PlayerData).GetField("kills" + e.playerDataName) });
                }
            }
            met.Clear();
            int now = (int)TeamCherry.Localization.Language.CurrentLanguage();
            for (int i = 0; i < all.Count; i++)
            {
                if (!pd.fillJournal && (all[i].Met == null || !(bool)all[i].Met.GetValue(pd))) continue;
                met.Add(all[i]);
                now = unchecked(now * 31 + i * 2 + (all[i].Left(pd) == 0 ? 1 : 0));
            }
            if (!again && now == journalNow) return null;
            journalNow = now;
            page.Clear(); page.AddRange(met);
            var b = new StringBuilder("{\"t\":\"journal\",\"list\":[");
            for (int i = 0; i < page.Count; i++)
            {
                var e = page[i].Entry;
                if (i > 0) b.Append(',');
                b.Append("{\"id\":").Append(Link.Quote(e.convoName)).Append(",\"icon\":").Append(Link.Quote(icons.Want(e.sprite)))
                    .Append(",\"name\":").Append(Link.Quote(Text("NAME_" + e.convoName, ""))).Append(",\"desc\":").Append(Link.Quote(Text("DESC_" + e.convoName, "")));
                if (page[i].Left(pd) == 0) b.Append(",\"notes\":").Append(Link.Quote(Text("NOTE_" + e.convoName, "")));   // locked until then in the game too
                b.Append('}');
            }
            return b.Append("]}").ToString();
        }

        /// <summary>How many of each are left to beat for the Hunter's notes, in the order of the journal.</summary>
        public string Kills(PlayerData pd)
        {
            var b = new StringBuilder("{\"t\":\"kills\",\"n\":[");
            for (int i = 0; i < page.Count; i++) { if (i > 0) b.Append(','); b.Append(page[i].Left(pd)); }
            return b.Append("]}").ToString();
        }

        // ---- text ----

        static readonly string[] Sheets = { "UI", "CP3", "Journal" };

        // In the player's language, with the game's line breaks.
        static string Text(string key, string fallback)
        {
            foreach (string k in new[] { key, fallback })
                foreach (string sheet in Sheets)
                    if (TeamCherry.Localization.Language.Has(k, sheet))
                    {
                        string s = TeamCherry.Localization.Language.Get(k, sheet).Replace("<br>", "\n").Replace("<page>", "\n");
                        return System.Text.RegularExpressions.Regex.Replace(s, "<[^>]*>", "").Trim();
                    }
            return "";
        }

        static string Bool(bool b) { return b ? "true" : "false"; }
    }
}
