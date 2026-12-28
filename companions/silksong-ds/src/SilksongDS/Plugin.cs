using System;
using System.Threading;
using BepInEx;
using BepInEx.Logging;
using GlobalEnums;
using UnityEngine;

namespace SilksongDS
{
    [BepInPlugin("silksong-ds", "Hollow Knight: Silksong - Companion", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Version = "0.1.0";
        internal static ManualLogSource Log;

        void Awake()
        {
            Log = Logger;
            string port = Environment.GetEnvironmentVariable("DROIDDECK_COMPANION_PORT");
            string token = Environment.GetEnvironmentVariable("DROIDDECK_COMPANION_TOKEN");
            int number;
            if (string.IsNullOrEmpty(token) || !int.TryParse(port, out number))
            {
                Log.LogInfo("not started by DroidDeck, staying idle");
                return;
            }
            var go = new GameObject("SilksongDS") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<Companion>().Begin(new Link(number, token));
            Log.LogInfo("ready, port " + number);
        }
    }

    /// <summary>Watches the game and tells the page what changed. Does nothing while no page is connected.</summary>
    internal sealed class Companion : MonoBehaviour
    {
        const float CompassEvery = 1f / 20f;
        const float CheckEvery = 0.25f;

        Link link;
        Studio studio;
        MapView view;
        Icons icons;
        Panes panes;
        int session, revision, stamp, picture, renderAt;
        bool haveStamp, havePicture, compassOwned;
        string room, anchor, area = "", sentState, sentCompass, sentHud, sentTools, sentTasks, sentInventory, sentKills;
        MapZone shown;
        float nextCheck, nextCompass, retryAt, nextHud, nextPane, paneRetry;
        int turn;
        bool journalAgain;
        int encoded;               // the newest revision whose image has gone out
        readonly object sending = new object();

        internal void Begin(Link l) { link = l; }

        void Update()
        {
            if (!link.Connected) return;
            if (session != link.Session)
            {
                session = link.Session;
                sentState = sentCompass = sentHud = sentTools = sentTasks = sentInventory = sentKills = null; journalAgain = true; haveStamp = havePicture = false;
                if (studio == null)
                {
                    Action<string> log = delegate(string s) { Plugin.Log.LogInfo(s); };
                    studio = new Studio(transform);
                    view = new MapView(studio, log);
                    icons = new Icons(studio, log);
                    panes = new Panes(icons, new Widgets(icons, transform));
                }
                icons.NewConnection();
                link.Send("{\"t\":\"hello\",\"v\":1,\"mod\":\"" + Plugin.Version + "\"}");
            }
            try { Tick(); }
            catch (Exception e)
            {
                if (Time.unscaledTime < retryAt) return;
                retryAt = Time.unscaledTime + 5f;
                Plugin.Log.LogError(e);
                haveStamp = havePicture = false; renderAt = 0;
            }
        }

        void Tick()
        {
            var gm = GameManager.SilentInstance;
            if (gm == null || !PlayerData.HasInstance || HeroController.SilentInstance == null || !gm.IsGameplayScene() || gm.gameMap == null)
            {
                // Between rooms, while travelling and in cutscenes: leave the page as it is.
                if (gm != null && (gm.IsInSceneTransition || sentState != null && !gm.IsMenuScene())) return;
                view.Drop();
                haveStamp = havePicture = false; renderAt = 0;
                State("menu", "");
                return;
            }
            // On its own, so that trouble with one tab never costs the map.
            if (Time.unscaledTime >= paneRetry)
                try { PaneTick(PlayerData.instance); }
                catch (Exception e) { paneRetry = Time.unscaledTime + 10f; Plugin.Log.LogError(e); }
            if (renderAt > 0)
            {
                if (Time.frameCount >= renderAt) { renderAt = 0; Render(); }
                return;
            }
            // The game settles which area a room belongs to while it loads, so wait until the player is in control.
            if (gm.IsInSceneTransition || (gm.GameState != GameState.PLAYING && gm.GameState != GameState.PAUSED)) return;

            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + CheckEvery;
                var pd = PlayerData.instance;
                var zone = gm.gameMap.GetCurrentMapZone();
                int now = Watch.Stamp(pd, zone);
                compassOwned = GlobalSettings.Gameplay.CompassTool != null && GlobalSettings.Gameplay.CompassTool.IsEquipped;
                string at = gm.sceneName + MapView.Part(gm.gameMap) + "/" + zone;
                if (!haveStamp || now != stamp || at != room)
                {
                    if (!view.Ensure(gm.gameMap)) return;
                    bool rooms = !haveStamp || now != stamp;
                    stamp = now; room = at; anchor = null; haveStamp = true;
                    Open(zone, rooms);
                    if (renderAt > 0) return;
                }
                string where = at + compassOwned;
                if (havePicture && where != anchor) { anchor = where; view.Anchor(); return; }   // the icon moves on its next Update
            }

            if (havePicture && anchor != null && view.Ready && Time.unscaledTime >= nextCompass)
            {
                nextCompass = Time.unscaledTime + CompassEvery;
                float x, y;
                string line = view.Compass(out x, out y) ? "{\"t\":\"pos\",\"on\":true,\"x\":" + Link.Num(x) + ",\"y\":" + Link.Num(y) + "}" : "{\"t\":\"pos\",\"on\":false}";
                if (line != sentCompass) { sentCompass = line; link.Send(line); }
            }
        }

        // The HUD ten times a second; the tabs take turns, so each is looked at about once a second.
        void PaneTick(PlayerData pd)
        {
            icons.Work(link);
            if (Time.unscaledTime >= nextHud)
            {
                nextHud = Time.unscaledTime + 0.1f;
                Changed(panes.Hud(pd), ref sentHud);
            }
            if (Time.unscaledTime < nextPane) return;
            nextPane = Time.unscaledTime + 0.25f;
            turn = (turn + 1) % 4;   // moved on first, so a tab that fails does not hold up the others
            if (turn == 0) Changed(panes.Tools(pd), ref sentTools);
            else if (turn == 1) Changed(panes.Tasks(), ref sentTasks);
            else if (turn == 2) Changed(panes.Inventory(pd), ref sentInventory);
            else if (panes.JournalOpen())
            {
                string texts = panes.Journal(pd, journalAgain);
                if (texts != null) { journalAgain = false; sentKills = null; link.Send(texts); }
                Changed(panes.Kills(), ref sentKills);
            }
        }

        void Changed(string line, ref string sent)
        {
            if (line == sent) return;
            sent = line;
            link.Send(line);
        }

        void Open(MapZone zone, bool rooms)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            string name;
            if (!view.Open(rooms, out name))
            {
                // Some rooms are on no map. While the area is the same, the map already on the page still is the right one.
                if (havePicture && zone == shown) return;
                havePicture = false;
                State("nomap", Name(zone));
                return;
            }
            area = string.IsNullOrEmpty(name) ? Name(zone) : name.Replace("<br>", " ");
            int now = view.Signature();
            Plugin.Log.LogInfo("opened " + room + " in " + clock.ElapsedMilliseconds + " ms" + (havePicture && now == picture ? ", same picture" : ""));
            if (havePicture && now == picture && zone == shown) return;
            picture = now; shown = zone; havePicture = true;
            renderAt = Time.frameCount + 2;   // let the map's own Start and text meshes run first
        }

        void Render()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var tex = view.Render();
            if (tex == null) { Plugin.Log.LogWarning("no map art for " + room); havePicture = false; State("nomap", area); return; }
            int w = tex.width, h = tex.height, rev = ++revision;
            var format = tex.graphicsFormat;
            byte[] raw = tex.GetRawTextureData();
            Destroy(tex);
            float iconWidth;
            var iconTex = view.RenderCompass(out iconWidth);
            byte[] icon = iconTex != null ? iconTex.EncodeToPNG() : null;
            if (iconTex != null) Destroy(iconTex);
            long main = clock.ElapsedMilliseconds;
            State("map", area);
            sentCompass = null;
            string at = room;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    byte[] png = ImageConversion.EncodeArrayToPNG(raw, format, (uint)w, (uint)h);
                    lock (sending)   // two maps in a row must not mix their pieces
                    {
                        if (rev < encoded) return;   // a newer map is already out
                        encoded = rev;
                        link.SendImage("map", rev, png);
                        if (icon != null)
                        {
                            link.Send("{\"t\":\"icon\",\"w\":" + Link.Num(iconWidth) + "}");
                            link.SendImage("compass", rev, icon);
                        }
                    }
                    Plugin.Log.LogInfo("map " + at + " " + w + "x" + h + ", " + png.Length / 1024 + " KB, " + main + " ms in the game, " + clock.ElapsedMilliseconds + " ms in all");
                }
                catch (Exception e) { Plugin.Log.LogError(e); }
            });
        }

        void State(string state, string name)
        {
            string line = "{\"t\":\"state\",\"state\":\"" + state + "\",\"area\":" + Link.Quote(name) + "}";
            if (line == sentState) return;
            sentState = line;
            link.Send(line);
        }

        // The game's own translated name for the area.
        static string Name(MapZone zone)
        {
            if (zone == MapZone.NONE) return "";
            string s = TeamCherry.Localization.Language.Get(zone.ToString(), "Map Zones");
            return string.IsNullOrEmpty(s) || s.StartsWith("#") || s.StartsWith("!") ? "" : s.Replace("<br>", " ");
        }
    }
}
