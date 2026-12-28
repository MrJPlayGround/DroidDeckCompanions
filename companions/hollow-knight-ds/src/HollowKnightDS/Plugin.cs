using System;
using System.Threading;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace HollowKnightDS
{
    [BepInPlugin("hollow-knight-ds", "Hollow Knight - Companion", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Version = "0.3.0";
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
            var go = new GameObject("HollowKnightDS") { hideFlags = HideFlags.HideAndDontSave };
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
        string sentHud, sentCharms, sentInventory, sentKills;
        float nextHud, nextPane;
        int turn;
        bool journalAgain;
        int session, revision, stamp, renderAt;
        bool haveStamp;
        string sentState;
        float nextCheck, nextCompass, retryAt;
        string sentCompass;
        int encoded;               // the newest revision whose image has gone out
        readonly object sending = new object();

        internal void Begin(Link l) { link = l; }

        void Update()
        {
            if (!link.Connected) return;
            if (session != link.Session)
            {
                session = link.Session;
                sentState = sentCompass = sentHud = sentCharms = sentInventory = sentKills = null; journalAgain = true; haveStamp = false;
                if (studio == null)
                {
                    Action<string> log = delegate(string s) { Plugin.Log.LogInfo(s); };
                    studio = new Studio(transform); view = new MapView(studio, log); icons = new Icons(studio, log); panes = new Panes(icons);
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
                haveStamp = false; renderAt = 0;
            }
        }

        void Tick()
        {
            var gm = GameManager.instance;
            var pd = PlayerData.instance;
            if (gm == null || pd == null || HeroController.instance == null || !gm.IsGameplayScene() || gm.sm == null)
            {
                // Between rooms, on a stag and in cutscenes: leave the page as it is.
                if (gm != null && (gm.IsInSceneTransition || sentState != null && !gm.IsMenuScene())) return;
                view.Drop();
                haveStamp = false; renderAt = 0;   // the same save may be loaded again: draw its map again then
                State("menu", "");
                return;
            }

            PaneTick(pd);

            if (renderAt > 0)
            {
                if (Time.frameCount >= renderAt) { renderAt = 0; Render(Zones.Current(gm)); }
                return;
            }

            // Interiors only say which door they belong to once they have loaded, so wait until the player is in control.
            bool settled = !gm.IsInSceneTransition && (gm.gameState == GlobalEnums.GameState.PLAYING || gm.gameState == GlobalEnums.GameState.PAUSED);
            if (settled && Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + CheckEvery;
                string zone = Zones.Current(gm);
                if (!Zones.HasMap(pd, zone)) { State("nomap", Name(zone)); haveStamp = false; return; }
                int now = Zones.Stamp(pd, zone);
                if (!haveStamp || now != stamp)
                {
                    if (!view.EnsureClone(gm)) return;
                    view.Setup(gm, pd, zone);
                    stamp = now; haveStamp = true;
                    renderAt = Time.frameCount + 2;   // let the clone's own Start and text meshes run first
                    return;
                }
            }

            if (haveStamp && view != null && view.Ready && Time.unscaledTime >= nextCompass)
            {
                nextCompass = Time.unscaledTime + CompassEvery;
                float x, y;
                bool on = view.Compass(gm, pd, out x, out y);
                string line = on ? "{\"t\":\"pos\",\"on\":true,\"x\":" + Link.Num(x) + ",\"y\":" + Link.Num(y) + "}"
                    : "{\"t\":\"pos\",\"on\":false,\"charm\":" + (pd.equippedCharm_2 ? "true" : "false") + "}";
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
            nextPane = Time.unscaledTime + 0.33f;
            turn = (turn + 1) % 3;
            if (turn == 0) Changed(panes.Charms(pd), ref sentCharms);
            else if (turn == 1) Changed(panes.Inventory(pd), ref sentInventory);
            else if (pd.hasJournal)
            {
                string texts = panes.Journal(pd, journalAgain);
                if (texts != null) { journalAgain = false; sentKills = null; link.Send(texts); }
                Changed(panes.Kills(pd), ref sentKills);
            }
        }

        void Changed(string line, ref string sent)
        {
            if (line == null || line == sent) return;
            sent = line;
            link.Send(line);
        }

        void Render(string zone)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var tex = view.Render(zone);
            if (tex == null) { Plugin.Log.LogWarning("no map art for " + zone); State("nomap", Name(zone)); return; }
            int w = tex.width, h = tex.height, rev = ++revision;
            var format = tex.graphicsFormat;
            byte[] raw = tex.GetRawTextureData();
            Destroy(tex);
            long main = clock.ElapsedMilliseconds;
            float iconWidth;
            var iconTex = view.RenderCompass(out iconWidth);
            byte[] icon = iconTex != null ? iconTex.EncodeToPNG() : null;
            if (iconTex != null) Destroy(iconTex);
            State("map", Name(zone));
            sentCompass = null;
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
                    Plugin.Log.LogInfo("map " + zone + " " + w + "x" + h + ", " + png.Length / 1024 + " KB, " + main + " ms in the game, " + clock.ElapsedMilliseconds + " ms in all");
                }
                catch (Exception e) { Plugin.Log.LogError(e); }
            });
        }

        void State(string state, string area)
        {
            string line = "{\"t\":\"state\",\"state\":\"" + state + "\",\"area\":" + Link.Quote(area) + "}";
            if (line == sentState) return;
            sentState = line;
            link.Send(line);
        }

        // The game's own translated name for the area.
        static string Name(string zone)
        {
            foreach (string key in new[] { Zones.Resolve(zone), zone })
            {
                if (string.IsNullOrEmpty(key)) continue;
                string s = TeamCherry.Localization.Language.Get(key, "Map Zones");
                if (!string.IsNullOrEmpty(s) && !s.StartsWith("#") && !s.StartsWith("!")) return s.Replace("<br>", " ");
            }
            return "";
        }
    }
}
