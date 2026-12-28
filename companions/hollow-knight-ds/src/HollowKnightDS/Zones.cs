// Which map belongs to which zone. Adapted from HK: Dual Souls by igawa6 (MIT).
using UnityEngine;

namespace HollowKnightDS
{
    internal static class Zones
    {
        /// <summary>The zone to show. Shops and other interiors are not on any map: there, the one outside the door counts.</summary>
        public static string Current(GameManager gm)
        {
            var real = gm.gameMap != null ? gm.gameMap.GetComponent<GameMap>() : null;
            if (real != null && real.inRoom && Resolve(real.doorMapZone) != "") return real.doorMapZone;
            return gm.GetCurrentMapZone();
        }

        /// <summary>Several zones share one map; this is the zone that names it, or "" when there is no map.</summary>
        public static string Resolve(string zone)
        {
            switch (zone)
            {
                case "KINGS_STATION": case "SOUL_SOCIETY": case "LURIENS_TOWER": return "CITY";
                case "SHAMAN_TEMPLE": return "CROSSROADS";
                case "BEASTS_DEN": return "DEEPNEST";
                case "MONOMON_ARCHIVE": return "FOG_CANYON";
                case "QUEENS_STATION": return "WASTES";
                case "HIVE": case "COLOSSEUM": return "OUTSKIRTS";
                case "GODSEEKER_WASTE": return "WATERWAYS";
                case "KINGS_PASS": return "TOWN";
                case "ABYSS": case "CITY": case "CLIFFS": case "CROSSROADS": case "MINES": case "DEEPNEST": case "FOG_CANYON":
                case "WASTES": case "GREEN_PATH": case "OUTSKIRTS": case "ROYAL_GARDENS": case "RESTING_GROUNDS": case "TOWN":
                case "WATERWAYS": return zone;
                default: return "";
            }
        }

        /// <summary>Whether the player owns the map of this zone, as the game's own quick map button checks.</summary>
        public static bool HasMap(PlayerData pd, string zone)
        {
            if (!pd.hasMap) return false;
            switch (Resolve(zone))
            {
                case "TOWN": return pd.mapDirtmouth;
                case "CROSSROADS": return pd.mapCrossroads;
                case "GREEN_PATH": return pd.mapGreenpath;
                case "FOG_CANYON": return pd.mapFogCanyon;
                case "WASTES": return pd.mapFungalWastes;
                case "ROYAL_GARDENS": return pd.mapRoyalGardens;
                case "CITY": return pd.mapCity;
                case "WATERWAYS": return pd.mapWaterways;
                case "MINES": return pd.mapMines;
                case "DEEPNEST": return pd.mapDeepnest;
                case "CLIFFS": return pd.mapCliffs;
                case "OUTSKIRTS": return pd.mapOutskirts;
                case "RESTING_GROUNDS": return pd.mapRestingGrounds;
                case "ABYSS": return pd.mapAbyss;
                default: return false;
            }
        }

        public static void ShowQuickMap(GameMap m, string zone)
        {
            switch (Resolve(zone))
            {
                case "ABYSS": m.QuickMapAncientBasin(); break;
                case "CITY": m.QuickMapCity(); break;
                case "CLIFFS": m.QuickMapCliffs(); break;
                case "CROSSROADS": m.QuickMapCrossroads(); break;
                case "MINES": m.QuickMapCrystalPeak(); break;
                case "DEEPNEST": m.QuickMapDeepnest(); break;
                case "FOG_CANYON": m.QuickMapFogCanyon(); break;
                case "WASTES": m.QuickMapFungalWastes(); break;
                case "GREEN_PATH": m.QuickMapGreenpath(); break;
                case "OUTSKIRTS": m.QuickMapKingdomsEdge(); break;
                case "ROYAL_GARDENS": m.QuickMapQueensGardens(); break;
                case "RESTING_GROUNDS": m.QuickMapRestingGrounds(); break;
                case "TOWN": m.QuickMapDirtmouth(); break;
                case "WATERWAYS": m.QuickMapWaterways(); break;
            }
        }

        public static GameObject Area(GameMap m, string zone)
        {
            switch (Resolve(zone))
            {
                case "ABYSS": return m.areaAncientBasin;
                case "CITY": return m.areaCity;
                case "CLIFFS": return m.areaCliffs;
                case "CROSSROADS": return m.areaCrossroads;
                case "MINES": return m.areaCrystalPeak;
                case "DEEPNEST": return m.areaDeepnest;
                case "FOG_CANYON": return m.areaFogCanyon;
                case "WASTES": return m.areaFungalWastes;
                case "GREEN_PATH": return m.areaGreenpath;
                case "OUTSKIRTS": return m.areaKingdomsEdge;
                case "ROYAL_GARDENS": return m.areaQueensGardens;
                case "RESTING_GROUNDS": return m.areaRestingGrounds;
                case "TOWN": return m.areaDirtmouth;
                case "WATERWAYS": return m.areaWaterways;
                default: return null;
            }
        }

        public static bool HasShade(PlayerData pd) { return !string.IsNullOrEmpty(pd.shadeScene) && pd.shadeScene != "None"; }

        public static bool HasGate(PlayerData pd) { return pd.hasDreamGate && !string.IsNullOrEmpty(pd.dreamGateScene); }

        static readonly string[] Pins =
        {
            "hasPinBench", "hasPinStag", "hasPinTram", "hasPinBlackEgg", "hasPinGrub", "hasPinDreamPlant", "hasPinSpa",
            "hasPinCocoon", "hasPinShop", "hasPinGhost", "hasPinGuardian", "lurienDefeated", "monomonDefeated",
            "hegemolDefeated", "equippedCharm_40", "hasQuill", "mapAllRooms",
        };

        /// <summary>Changes whenever something the map image shows changes. Walking around does not change it.</summary>
        public static int Stamp(PlayerData pd, string zone)
        {
            unchecked
            {
                int h = Resolve(zone).GetHashCode();
                foreach (string p in Pins) h = h * 31 + (pd.GetBool(p) ? 1 : 0);
                h = h * 31 + Count(pd.scenesMapped);
                h = h * 31 + Count(pd.scenesGrubRescued);
                h = h * 31 + Count(pd.scenesEncounteredCocoon);
                h = h * 31 + Count(pd.scenesEncounteredDreamPlant);
                h = h * 31 + Count(pd.scenesEncounteredDreamPlantC);
                h = Markers(h, pd.placedMarkers_r); h = Markers(h, pd.placedMarkers_b);
                h = Markers(h, pd.placedMarkers_y); h = Markers(h, pd.placedMarkers_w);
                h = h * 31 + (HasShade(pd) ? pd.shadeMapPos.GetHashCode() : 0);
                h = h * 31 + (HasGate(pd) ? pd.dreamgateMapPos.GetHashCode() : 0);
                return h;
            }
        }

        static int Count(System.Collections.ICollection c) { return c == null ? 0 : c.Count; }

        static int Markers(int h, System.Collections.IEnumerable list)
        {
            unchecked
            {
                h *= 31;
                if (list != null) foreach (object o in list) h = h * 31 + o.GetHashCode();
                return h;
            }
        }
    }
}
