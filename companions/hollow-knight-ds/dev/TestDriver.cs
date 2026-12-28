// Only for the test copy, never packaged: loads slot 1 and runs one-line orders from a file, so tests need no input.
using System;
using System.IO;
using BepInEx;
using UnityEngine;

[BepInPlugin("hkds-test-driver", "HKDS test driver", "1.0.0")]
public sealed class TestDriver : BaseUnityPlugin
{
    void Awake()
    {
        // Refuse to run anywhere but in the isolated copy.
        if (!File.Exists(Path.Combine(Paths.GameRootPath, "TestSaves", "user1.dat"))) return;
        var go = new GameObject("HKDS test driver") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(go);
        var r = go.AddComponent<Runner>();
        r.log = Logger;
        r.orders = Path.Combine(Paths.GameRootPath, "orders.txt");
        Application.runInBackground = true;
        AudioListener.volume = 0f;
    }

    sealed class Runner : MonoBehaviour
    {
        public BepInEx.Logging.ManualLogSource log;
        public string orders;
        float menuSince = -1f, next;
        bool loaded;

        void Update()
        {
            AudioListener.volume = 0f;
            var gm = GameManager.instance;
            if (gm == null) return;
            if (!loaded && gm.sceneName == "Menu_Title")
            {
                if (menuSince < 0f) menuSince = Time.unscaledTime;
                if (Time.unscaledTime - menuSince > 5f) { loaded = true; log.LogInfo("loading slot 1"); gm.LoadGameFromUI(1); }
            }
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.3f;
            if (!File.Exists(orders)) return;
            string[] lines;
            try { lines = File.ReadAllLines(orders); File.Delete(orders); } catch (IOException) { return; }
            foreach (string line in lines)
                try { Do(gm, line.Trim().Split(' ')); log.LogInfo("done: " + line); }
                catch (Exception e) { log.LogError(line + ": " + e); }
        }

        void Do(GameManager gm, string[] a)
        {
            var pd = PlayerData.instance;
            var hero = HeroController.instance;
            if (a[0] == "info")
            {
                log.LogInfo("scene=" + gm.sceneName + " zone=" + gm.GetCurrentMapZone() + " state=" + gm.gameState + " pos=" + (hero ? hero.transform.position.ToString() : "-") +
                    " compass=" + pd.equippedCharm_2 + " hasMap=" + pd.hasMap + " mapped=" + pd.scenesMapped.Count + " shade=" + pd.shadeScene + " maps:" +
                    (pd.mapDirtmouth ? " Dirtmouth" : "") + (pd.mapCrossroads ? " Crossroads" : "") + (pd.mapGreenpath ? " Greenpath" : "") + (pd.mapFungalWastes ? " Wastes" : "") +
                    (pd.mapCity ? " City" : "") + (pd.mapFogCanyon ? " FogCanyon" : "") + (pd.mapCliffs ? " Cliffs" : "") + (pd.mapMines ? " Peak" : "") + (pd.mapDeepnest ? " Deepnest" : "") +
                    (pd.mapWaterways ? " Waterways" : "") + (pd.mapRoyalGardens ? " Gardens" : "") + (pd.mapOutskirts ? " Edge" : "") + (pd.mapAbyss ? " Basin" : "") + (pd.mapRestingGrounds ? " Resting" : ""));
                log.LogInfo("cameras seeing the map layer: " + Seeing());
            }
            else if (a[0] == "set") pd.SetBool(a[1], a[2] == "true");
            else if (a[0] == "mapped") pd.scenesMapped.Add(a[1]);
            else if (a[0] == "move") hero.transform.position += new Vector3(float.Parse(a[1]), float.Parse(a[2]), 0f);
            else if (a[0] == "go")
                gm.BeginSceneTransition(new GameManager.SceneLoadInfo { SceneName = a[1], EntryGateName = a[2], EntryDelay = 0f, WaitForSceneTransitionCameraFade = true,
                    Visualization = GameManager.SceneLoadVisualizations.Default, PreventCameraFadeOut = false, AlwaysUnloadUnusedAssets = false });
            else if (a[0] == "door")   // what a door's own script does before the scene change
            {
                gm.gameMap.GetComponent<GameMap>().SetDoorValues(hero.transform.position.x, hero.transform.position.y, gm.sceneName, gm.GetCurrentMapZone());
                Do(gm, new[] { "go", a[1], a[2] });
            }
            else if (a[0] == "room")
            {
                var r = gm.gameMap.GetComponent<GameMap>();
                log.LogInfo("inRoom=" + r.inRoom + " door=" + r.doorScene + "/" + r.doorMapZone + " at " + r.doorX + "," + r.doorY + " of " + r.doorSceneWidth + "x" + r.doorSceneHeight);
            }
            else if (a[0] == "texts")
            {
                var clone = GameObject.Find("HollowKnightDS GameMap");
                foreach (var r in clone.GetComponentsInChildren<MeshRenderer>(false))
                {
                    string p = r.name; for (var t = r.transform.parent; t != null && t != clone.transform; t = t.parent) p = t.name + "/" + p;
                    log.LogInfo("text " + p + " on=" + r.enabled + " " + r.bounds.min + " " + r.bounds.max);
                }
            }
            else if (a[0] == "tree")   // tree <depth> <name with _ for spaces>: every loaded object of that name, with what it draws
            {
                string want = a[2].Replace('_', ' ');
                var b = new System.Text.StringBuilder();
                foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                    if (t.name == want && t.gameObject.scene.IsValid()) { b.AppendLine("#### parent " + (t.parent ? t.parent.name : "-") + " scene " + t.gameObject.scene.name); Tree(b, t, 0, int.Parse(a[1])); }
                File.WriteAllText(Path.Combine(Paths.GameRootPath, "tree-" + a[2] + ".txt"), b.ToString());
            }
            else if (a[0] == "lang")
            {
                var b = new System.Text.StringBuilder();
                foreach (string sheet in TeamCherry.Localization.Language.GetSheets())
                    foreach (string key in TeamCherry.Localization.Language.GetKeys(sheet))
                        if (key.StartsWith("INV_") || key.StartsWith("CHARM_")) b.AppendLine(sheet + "\t" + key + "\t" + TeamCherry.Localization.Language.Get(key, sheet));
                File.WriteAllText(Path.Combine(Paths.GameRootPath, "lang.txt"), b.ToString());
            }
            else if (a[0] == "swaps")   // every sprite the inventory's scripts can switch to, and the state that does it
            {
                var b = new System.Text.StringBuilder();
                foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                {
                    if ((t.name != "Inv" && t.name != "Charms") || !t.parent || t.parent.name != "Inventory" || !t.gameObject.scene.IsValid()) continue;
                    foreach (var fsm in t.GetComponentsInChildren<PlayMakerFSM>(true))
                        foreach (var st in fsm.Fsm.States)
                        {
                            fsm.Fsm.InitData(); st.LoadActions();
                            foreach (var act in st.Actions) foreach (var fi in act.GetType().GetFields())
                            {
                                object v = fi.GetValue(act); var fo = v as HutongGames.PlayMaker.FsmObject; var o = fo != null ? fo.Value : v as UnityEngine.Object;
                                if (o is Sprite) b.AppendLine(t.name + "/" + fsm.name + " [" + fsm.FsmName + "] " + st.Name + " " + act.GetType().Name + " " + o.name);
                            }
                            if (fsm.FsmName == "Check Active" || (fsm.transform.parent && fsm.transform.parent.name == "Equipment")) { string acts = ""; foreach (var act in st.Actions) { acts += " " + act.GetType().Name; foreach (var fi in act.GetType().GetFields()) { var str = fi.GetValue(act) as HutongGames.PlayMaker.FsmString; if (str != null && str.Value != "") acts += ":" + str.Value; var num = fi.GetValue(act) as HutongGames.PlayMaker.FsmInt; if (num != null) acts += "#" + num.Value; } } b.AppendLine("  " + fsm.name + " " + fsm.FsmName + " " + st.Name + ":" + acts); }
                        }
                    foreach (var mb in t.GetComponentsInChildren<MonoBehaviour>(true))
                        if (mb is InvNailSprite || mb is InvVesselFragments || mb is CharmDisplay || mb is InvItemDisplay || mb is DisplayItemAmount)
                        { b.Append(t.name + "/" + mb.name + " <" + mb.GetType().Name + ">"); foreach (var fi in mb.GetType().GetFields()) { object v = fi.GetValue(mb); if (v != null) b.Append(" " + fi.Name + "=" + (v is UnityEngine.Object ? ((UnityEngine.Object)v ? ((UnityEngine.Object)v).name : "-") : v)); } b.AppendLine(); }
                }
                foreach (var an in Resources.FindObjectsOfTypeAll<tk2dSpriteAnimator>())
                    if (an.name == "Health 1" || an.name == "Joni Health" || an.name == "Liquid" || an.name == "Vessel 1" || an.name == "HUD_frame")
                    { b.Append("clips " + an.name + ":"); if (an.Library != null) foreach (var c in an.Library.clips) if (c != null && c.frames.Length > 0) b.Append(" [" + c.name + " " + c.frames.Length + " " + c.frames[0].spriteCollection.spriteDefinitions[c.frames[0].spriteId].name + "]"); b.AppendLine(); }
                File.WriteAllText(Path.Combine(Paths.GameRootPath, "swaps.txt"), b.ToString());
            }
            else if (a[0] == "time")
            {
                const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                foreach (var mb in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
                {
                    if (mb.GetType().FullName != "HollowKnightDS.Companion") continue;
                    object panes = mb.GetType().GetField("panes", F).GetValue(mb);
                    foreach (string m in new[] { "Hud", "Charms", "Inventory" })
                    {
                        var me = panes.GetType().GetMethod(m, F); var w = System.Diagnostics.Stopwatch.StartNew();
                        for (int i = 0; i < 200; i++) me.Invoke(panes, new object[] { pd });
                        log.LogInfo("time " + m + " " + (w.Elapsed.TotalMilliseconds / 200).ToString("0.000") + " ms");
                    }
                    var jo = panes.GetType().GetMethod("Journal", F); var ki = panes.GetType().GetMethod("Kills", F); jo.Invoke(panes, new object[] { pd, true }); var w3 = System.Diagnostics.Stopwatch.StartNew();
                    for (int i = 0; i < 200; i++) { jo.Invoke(panes, new object[] { pd, false }); ki.Invoke(panes, new object[] { pd }); }
                    log.LogInfo("time Journal " + (w3.Elapsed.TotalMilliseconds / 200).ToString("0.000") + " ms");
                    object icons = mb.GetType().GetField("icons", F).GetValue(mb); var draw = icons.GetType().GetMethod("Draw", F); var w2 = System.Diagnostics.Stopwatch.StartNew();
                    for (int i = 0; i < 20; i++) draw.Invoke(icons, new object[] { "charm_white_left" });
                    log.LogInfo("time icon " + (w2.Elapsed.TotalMilliseconds / 20).ToString("0.000") + " ms");
                }
            }
            else if (a[0] == "menu") gm.StartCoroutine(gm.ReturnToMainMenu(GameManager.ReturnToMainMenuSaveModes.DontSave));
            else if (a[0] == "cutscene") { if (a[1] == "on") new GameObject("test cutscene").AddComponent<InGameCutsceneInfo>(); else UnityEngine.Object.Destroy(GameObject.Find("test cutscene")); }
            else if (a[0] == "load") gm.LoadGameFromUI(1);
            else if (a[0] == "setint") pd.SetInt(a[1], int.Parse(a[2]));
            else if (a[0] == "shot") ScreenCapture.CaptureScreenshot(Path.Combine(Paths.GameRootPath, a[1]));
            else if (a[0] == "quit") Application.Quit();
        }

        static void Tree(System.Text.StringBuilder b, Transform t, int d, int max)
        {
            b.Append(' ', d * 2).Append(t.name).Append(t.gameObject.activeSelf ? "" : " (off)");
            foreach (var c in t.GetComponents<Component>())
            {
                if (c == null || c is Transform || c is MeshFilter) continue;
                b.Append(" | ").Append(c.GetType().Name);
                var sr = c as SpriteRenderer; if (sr != null) b.Append("=" + (sr.sprite ? sr.sprite.name : "none") + (sr.enabled ? "" : " off"));
                var tk = c as tk2dSprite; if (tk != null) b.Append("=" + (tk.CurrentSprite != null ? tk.CurrentSprite.name : "none"));
                var inv = c as InvItemDisplay; if (inv != null) b.Append("=" + inv.playerDataBool);
                var fsm = c as PlayMakerFSM; if (fsm != null) { b.Append("=" + fsm.FsmName); foreach (var v in fsm.FsmVariables.StringVariables) if (!string.IsNullOrEmpty(v.Value)) b.Append(" " + v.Name + ":" + v.Value.Replace("\n", " ")); }
            }
            b.AppendLine();
            if (d < max) for (int i = 0; i < t.childCount; i++) Tree(b, t.GetChild(i), d + 1, max);
        }

        static string Seeing()
        {
            var map = GameObject.Find("HollowKnightDS GameMap");
            if (map == null) return "no map clone";
            string s = "layer " + map.layer + ":";
            foreach (var c in Camera.allCameras) if ((c.cullingMask & (1 << map.layer)) != 0) s += " " + c.name + "@" + c.transform.position;
            return s;
        }
    }
}
