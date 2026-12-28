// Only for the test copy, never packaged: loads slot 1 and runs one-line orders from a file, so tests need no input.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using UnityEngine;

[BepInPlugin("skds-test-driver", "SKDS test driver", "1.0.0")]
public sealed class TestDriver : BaseUnityPlugin
{
    void Awake()
    {
        // Refuse to run anywhere but in the isolated copy.
        if (!Directory.Exists(Path.Combine(Paths.GameRootPath, "TestSaves"))) return;
        var go = new GameObject("SKDS test driver") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(go);
        var r = go.AddComponent<Runner>();
        r.log = Logger;
        r.orders = Path.Combine(Paths.GameRootPath, "orders.txt");
        Application.runInBackground = true;
        AudioListener.volume = 0f;
    }

    sealed class Runner : MonoBehaviour
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        public BepInEx.Logging.ManualLogSource log;
        public string orders;
        float menuSince = -1f, next;
        bool loaded;

        void Update()
        {
            AudioListener.volume = 0f;
            var gm = GameManager.SilentInstance;
            if (gm == null) { FirstRun(); return; }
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

        // A new settings folder starts at the language screen, before there is a GameManager.
        void FirstRun()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            var ask = UnityEngine.Object.FindAnyObjectByType<LanguageSelector>();
            if (ask == null) return;
            ask.SetLanguage("EN"); ask.ConfirmLanguage();
            log.LogInfo("language set");
        }

        static object Get(object o, string f) { return o.GetType().GetField(f, Any).GetValue(o); }

        void Do(GameManager gm, string[] a)
        {
            var pd = PlayerData.instance;
            var hero = HeroController.SilentInstance;
            if (a[0] == "info")
            {
                string maps = "";
                foreach (var f in typeof(PlayerData).GetFields()) if (f.FieldType == typeof(bool) && f.Name.StartsWith("Has") && f.Name.EndsWith("Map") && (bool)f.GetValue(pd)) maps += " " + f.Name;
                var tool = GlobalSettings.Gameplay.CompassTool;
                log.LogInfo("scene=" + gm.sceneName + " zone=" + (gm.gameMap ? gm.gameMap.GetCurrentMapZone().ToString() : "-") + " state=" + gm.GameState + " pos=" + (hero ? hero.transform.position.ToString() : "-") +
                    " compass=" + (tool && tool.IsEquipped) + " mapped=" + pd.scenesMapped.Count + " visited=" + pd.scenesVisited.Count + " corpse=" + pd.HeroCorpseScene + " maps:" + maps);
            }
            else if (a[0] == "pins")   // the game's own pin list and map display, which the mod must leave alone
            {
                var list = (List<MapPin>)typeof(MapPin).GetField("_activePins", Any).GetValue(null);
                int own = 0; foreach (var p in list) if (p && p.GetComponentInParent<GameMap>(true) == gm.gameMap) own++;
                string s = "";
                foreach (object o in (System.Collections.IEnumerable)typeof(CameraRenderToMesh).GetField("_hasActiveSource", Any).GetValue(null))
                    s += " " + Get(o, "activeSource") + "=" + ((Camera)Get(o, "targetCamera")).enabled + "/" + ((MeshRenderer)Get(o, "meshRenderer")).gameObject.activeSelf;
                log.LogInfo("pins in the game's list=" + list.Count + " of its own map=" + own + " new=" + typeof(MapPin).GetField("didActivateNewPin", Any).GetValue(null) + " display:" + s);
            }
            else if (a[0] == "quick") { string n; log.LogInfo("the game's quick map: " + gm.gameMap.TryOpenQuickMap(out n) + " " + n); }
            else if (a[0] == "close") gm.gameMap.CloseQuickMap();
            else if (a[0] == "compass") { ToolItemManager.SetExtraEquippedTool("SKDS test", a[1] == "on" ? GlobalSettings.Gameplay.CompassTool : null); ToolItemManager.SendEquippedChangedEvent(true); }
            else if (a[0] == "as") { gm.gameMap.OverrideSceneName(a[1]); gm.gameMap.OverrideMapZoneFromScene(a[1]); }   // make the map believe the player is in that room
            else if (a[0] == "drawn")   // what our map draws and where, and how the game looks at its own
            {
                GameObject ours = null;
                foreach (var g in Resources.FindObjectsOfTypeAll<GameMap>()) if (g.name == "SilksongDS GameMap") ours = g.gameObject;
                var b = new System.Text.StringBuilder();
                foreach (object o in (System.Collections.IEnumerable)typeof(CameraRenderToMesh).GetField("_hasActiveSource", Any).GetValue(null))
                { var c = (Camera)Get(o, "targetCamera"); b.AppendLine("camera " + c.name + " at " + c.transform.position.ToString("F2") + " clip " + c.nearClipPlane + ".." + c.farClipPlane + " size " + c.orthographicSize + " game map at " + gm.gameMap.transform.position.ToString("F2")); }
                foreach (var r in ours.GetComponentsInChildren<Renderer>(a.Length > 1))
                {
                    string p = r.name; for (var t = r.transform.parent; t != null && t != ours.transform; t = t.parent) p = t.name + "/" + p;
                    var m = ours.transform.worldToLocalMatrix; var sr = r as SpriteRenderer; var room = r.GetComponent<GameMapScene>();
                    b.AppendLine(p + " " + r.GetType().Name + " on=" + (r.enabled && r.gameObject.activeInHierarchy) + " z=" + r.transform.position.z.ToString("F2") + " order=" + r.sortingOrder + " min=" + m.MultiplyPoint3x4(r.bounds.min).ToString("F1") + " max=" + m.MultiplyPoint3x4(r.bounds.max).ToString("F1") + (sr ? " " + (sr.sprite ? sr.sprite.name : "none") + " " + sr.color : "") + (room ? " ROOM " + room.InitialState + " mapped=" + room.IsMapped + " excluded=" + Get(room, "excludeBounds") + " hide=" + Get(room, "unmappedNoBounds") : ""));
                }
                File.WriteAllText(Path.Combine(Paths.GameRootPath, "drawn.txt"), b.ToString());
            }
            else if (a[0] == "explore")   // every room visited and mapped, every area's map bought
            {
                foreach (var g in gm.gameMap.GetComponentsInChildren<GameMapScene>(true)) { pd.scenesVisited.Add(g.name); pd.scenesMapped.Add(g.name); }
                foreach (var fl in typeof(PlayerData).GetFields()) if (fl.FieldType == typeof(bool) && ((fl.Name.StartsWith("Has") && fl.Name.EndsWith("Map")) || fl.Name.StartsWith("hasPin") || fl.Name == "hasQuill" || fl.Name.StartsWith("visited"))) fl.SetValue(pd, true);
            }
            else if (a[0] == "cutscene") { if (a[1] == "on") new GameObject("test cutscene").AddComponent<InGameCutsceneInfo>(); else UnityEngine.Object.Destroy(GameObject.Find("test cutscene")); }
            else if (a[0] == "menu") { gm.ReturnToMainMenuNoSave(); loaded = true; }
            else if (a[0] == "load") gm.LoadGameFromUI(1);
            else if (a[0] == "time")
            {
                Type watch = null; foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) watch = watch ?? asm.GetType("SilksongDS.Watch");
                var me = watch.GetMethod("Stamp", Any); var w = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 500; i++) me.Invoke(null, new object[] { pd, gm.gameMap.GetCurrentMapZone() });
                log.LogInfo("time check " + (w.Elapsed.TotalMilliseconds / 500).ToString("0.000") + " ms, four times a second");
            }
            else if (a[0] == "scenes")   // every room on the map, by area
            {
                string s = "";
                foreach (var g in gm.gameMap.GetComponentsInChildren<GameMapScene>(true)) s += gm.gameMap.GetMapZoneForScene(g.transform) + "\t" + g.name + "\n";
                File.WriteAllText(Path.Combine(Paths.GameRootPath, "scenes.txt"), s);
            }
            else if (a[0] == "set") pd.SetBool(a[1], a[2] == "true");
            else if (a[0] == "mapped") pd.scenesMapped.Add(a[1]);
            else if (a[0] == "move") hero.transform.position += new Vector3(float.Parse(a[1]), float.Parse(a[2]), 0f);
            else if (a[0] == "gates") { string s = ""; foreach (var t in UnityEngine.Object.FindObjectsByType<TransitionPoint>(FindObjectsSortMode.None)) s += " " + t.name + ">" + t.targetScene + "/" + t.entryPoint; log.LogInfo("gates:" + s); }
            else if (a[0] == "go")
                gm.BeginSceneTransition(new GameManager.SceneLoadInfo { SceneName = a[1], EntryGateName = a[2], EntryDelay = 0f, WaitForSceneTransitionCameraFade = true,
                    Visualization = GameManager.SceneLoadVisualizations.Default, PreventCameraFadeOut = false, AlwaysUnloadUnusedAssets = false });
            else if (a[0] == "shot") ScreenCapture.CaptureScreenshot(Path.Combine(Paths.GameRootPath, a[1]));
            else if (a[0] == "clips")   // the animations of the health masks
            {
                foreach (var an in Resources.FindObjectsOfTypeAll<tk2dSpriteAnimator>())
                    if (an.name == "Health 1" && an.Library != null) { string s = ""; foreach (var c in an.Library.clips) if (c != null && !string.IsNullOrEmpty(c.name)) s += c.name + "|"; log.LogInfo("clips: " + s); break; }
            }
            else if (a[0] == "int") typeof(PlayerData).GetField(a[1]).SetValue(pd, int.Parse(a[2]));
            else if (a[0] == "tools") { ToolItemManager.UnlockAllTools(); ToolItemManager.UnlockAllCrests(); }
            else if (a[0] == "crest") { ToolItemManager.SetEquippedCrest(a[1]); ToolItemManager.SendEquippedChangedEvent(true); }
            else if (a[0] == "equip")   // fills every slot of the current crest with a tool of its colour
            {
                var crest = ToolItemManager.GetCrestByName(pd.CurrentCrestID); var used = new HashSet<string>(); var names = new List<string>();
                foreach (var slot in crest.Slots)
                {
                    string pick = "";
                    foreach (var t in ToolItemManager.GetAllTools()) if (pick == "" && t && t.Type == slot.Type && t.IsUnlockedNotHidden && used.Add(t.name)) pick = t.name;
                    names.Add(pick);
                }
                ToolItemManager.SetEquippedTools(pd.CurrentCrestID, names); ToolItemManager.SendEquippedChangedEvent(true);
            }
            else if (a[0] == "items")   // some of everything the inventory can hold
                foreach (var it in ManagerSingleton<CollectableItemManager>.Instance.GetAllCollectables()) { var data = pd.Collectables.GetData(it.name); data.Amount = 3; pd.Collectables.SetData(it.name, data); }
            else if (a[0] == "quests")
            {
                int i = 0;
                foreach (var q in QuestManager.GetAllQuests()) { var f = q as FullQuestBase; if (!f) continue; var c = pd.QuestCompletionData.GetData(q.name); c.IsAccepted = true; c.IsCompleted = i++ % 4 == 3; pd.QuestCompletionData.SetData(q.name, c); }
                QuestManager.IncrementVersion();
            }
            else if (a[0] == "kills") foreach (var r in EnemyJournalManager.GetAllEnemies()) pd.EnemyJournalKillData.RecordKillData(r.name, new EnemyJournalKillData.KillData { Kills = int.Parse(a[1]), HasBeenSeen = true });
            else if (a[0] == "own")   // what the game's own screens would list, to hold against the page
            {
                int q = 0, visible = 0; foreach (var x in QuestManager.GetAcceptedQuests()) { q++; if (!x.IsHidden) visible++; }
                int tools = 0; foreach (var x in ToolItemManager.GetUnlockedTools()) tools++;
                log.LogInfo("own: tools=" + tools + " quests=" + q + "/" + visible + " items=" + CollectableItemManager.GetCollectedItems().Count + " killed=" + EnemyJournalManager.GetKilledEnemies().Count + " required=" + EnemyJournalManager.GetRequiredEnemies().Count);
            }
            else if (a[0] == "cost")   // how long one look at each tab takes; the mod takes one look per quarter second
            {
                Type kind = null; foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) kind = kind ?? asm.GetType("SilksongDS.Companion");
                object panes = kind.GetField("panes", Any).GetValue(Resources.FindObjectsOfTypeAll(kind)[0]);
                string s = "";
                foreach (string name in new[] { "Hud", "Tools", "Tasks", "Inventory", "JournalOpen", "Journal", "Kills" })
                {
                    var me = panes.GetType().GetMethod(name, Any); var args = new object[me.GetParameters().Length];
                    if (args.Length > 0) args[0] = pd; if (args.Length > 1) args[1] = false;
                    me.Invoke(panes, args);
                    double worst = 0, sum = 0;
                    for (int i = 0; i < 60; i++) { var w = System.Diagnostics.Stopwatch.StartNew(); me.Invoke(panes, args); double ms = w.Elapsed.TotalMilliseconds; sum += ms; worst = Math.Max(worst, ms); }
                    s += " " + name + "=" + (sum / 60).ToString("0.00") + "/" + worst.ToString("0.0");
                }
                log.LogInfo("cost ms average/worst:" + s);
            }
            else if (a[0] == "newinv")   // what the game's own inventory looks like inside, which the mod must leave alone
            {
                var b = new System.Text.StringBuilder();
                foreach (var l in Resources.FindObjectsOfTypeAll<InventoryPaneList>()) if (l.gameObject.scene.IsValid())
                    foreach (var t in l.GetComponentsInChildren<Transform>(true)) b.AppendLine(t.name + " " + t.gameObject.activeSelf + " " + t.localScale + " " + t.GetComponents<Component>().Length);
                File.WriteAllText(Path.Combine(Paths.GameRootPath, a[1]), b.ToString());
            }
            else if (a[0] == "save") { string file = Path.Combine(Paths.GameRootPath, a[1]); File.WriteAllText(file, SaveDataUtility.SerializeSaveData(pd)); }   // the whole player data, to compare
            else if (a[0] == "quit") Application.Quit();
        }
    }
}
