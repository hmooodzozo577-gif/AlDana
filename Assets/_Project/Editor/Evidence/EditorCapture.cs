using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AlDana.EditorTools
{
    /// <summary>
    /// Sets up the Unity Editor views for the development screenshots (brief 9: hierarchy, inspector, tilemap, prefab,
    /// animation) one step at a time. Tools/evidence/capture_editor.py starts the editor with -executeMethod Run, waits
    /// for each "ready" marker in Logs/editor_capture, grabs the editor window and answers with a "done" marker.
    /// Nothing is saved: the Game scene is opened read-only in spirit and the editor quits without saving.
    /// </summary>
    public static class EditorCapture
    {
        const string Dir = "Logs/editor_capture";
        const string GameScene = "Assets/_Project/Scenes/Game.unity";
        const string Prefabs = "Assets/_Project/Prefabs/";

        struct Step { public string name; public Action setup; }

        static List<Step> steps;
        static int index;
        static double readyAt;
        static bool waiting;
        static double deadline;
        static bool resetup;

        public static void Run()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            steps = new List<Step>
            {
                new Step { name = "DIVE_A_diver_prefab_rig_inspector", setup = () => OpenPrefab("Diver", null) },
                new Step { name = "DIVE_A_diver_animation_swim_clip", setup = () => DiverAnimation("diver_swim") },
                new Step { name = "DIVE_A_shark_prefab_mirrored_rig", setup = () => OpenPrefab("Shark", null) },
                new Step { name = "DIVE_A_jellyfish_prefab", setup = () => OpenPrefab("Jellyfish", null) },
                new Step { name = "DIVE_B_seabed_tilemap_whole_sea", setup = () => SceneSelect(gm => Find("Seabed"), 0f, true) },
                new Step { name = "DIVE_B_level_objects_hierarchy_middle", setup = () => SceneSelect(gm => gm.jellyfish.Count > 0 ? gm.jellyfish[0].gameObject : null, 14f, false, "Objects") },
                new Step { name = "DIVE_B_parallax_layers_deep", setup = () => SceneSelect(gm => gm.sharks.Count > 0 ? gm.sharks[0].gameObject : null, 16f, false, "Parallax") },
                new Step { name = "DIVE_C_game_mode_controller_inspector", setup = () => SceneSelect(gm => gm.gameObject, 12f, false) },
                new Step { name = "DIVE_C_balance_data_inspector", setup = () => SelectAsset("Assets/_Project/Data/BalanceConfig.asset") },
                new Step { name = "BOAT_A_dhow_prefab_crew_locators", setup = () => OpenPrefab("Dhow", null) },
                new Step { name = "BOAT_B_surface_dhow_and_sky", setup = () => SceneSelect(gm => gm.dhow != null ? gm.dhow.gameObject : null, 10f, false) },
                new Step { name = "BOAT_C_market_panel_ui", setup = MarketPanel },
                new Step { name = "BOAT_C_upgrades_data_inspector", setup = () => SelectAsset("Assets/_Project/Data/UpgradesConfig.asset") },
            };
            index = -1;
            waiting = false;
            EditorApplication.update += Tick;
            Next();
        }

        static void Next()
        {
            index++;
            if (index >= steps.Count)
            {
                EditorApplication.update -= Tick;
                File.WriteAllText(Path.Combine(Dir, "finished"), DateTime.Now.ToString("s"));
                EditorApplication.Exit(0);
                return;
            }
            Setup();
            readyAt = EditorApplication.timeSinceStartup + 3.0; // let the windows lay out and repaint
            resetup = true;
            waiting = false;
        }

        static void Tick()
        {
            double t = EditorApplication.timeSinceStartup;
            if (!waiting)
            {
                // the first setup of a step can run before the windows exist; run it once more halfway
                if (resetup && t > readyAt - 1.5) { resetup = false; Setup(); }
                if (t < readyAt) { SceneView.RepaintAll(); return; }
                File.WriteAllText(Path.Combine(Dir, $"step_{index:D2}.ready"), steps[index].name);
                waiting = true;
                deadline = t + 60.0;
                return;
            }
            if (File.Exists(Path.Combine(Dir, $"step_{index:D2}.done")) || t > deadline) Next();
        }

        static void Setup()
        {
            bool animStep = steps[index].name.Contains("animation");
            if (!animStep && EditorWindow.HasOpenInstances<AnimationWindow>())
                EditorWindow.GetWindow<AnimationWindow>().Close();
            ClearConsole();
            try { steps[index].setup(); }
            catch (Exception e) { Debug.LogException(e); }
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            SceneView.RepaintAll();
            EditorApplication.RepaintHierarchyWindow();
        }

        static void ClearConsole()
        {
            try
            {
                var t = typeof(EditorWindow).Assembly.GetType("UnityEditor.LogEntries");
                t?.GetMethod("Clear", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public)?.Invoke(null, null);
            }
            catch (Exception) { /* optional */ }
        }

        // ------------------------------------------------------------------ step helpers
        static SceneView View()
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv == null) sv = EditorWindow.GetWindow<SceneView>();
            sv.in2DMode = true;
            sv.drawGizmos = true;
            sv.Focus();
            return sv;
        }

        static void OpenPrefab(string prefab, string child)
        {
            var stage = UnityEditor.SceneManagement.PrefabStageUtility.OpenPrefab(Prefabs + prefab + ".prefab");
            var root = stage.prefabContentsRoot;
            var go = child != null ? FindDeep(root.transform, child)?.gameObject ?? root : root;
            Selection.activeGameObject = go;
            Expand(root);
            var sv = View();
            sv.Frame(Bounds(root), true);
        }

        static void DiverAnimation(string clip)
        {
            var stage = UnityEditor.SceneManagement.PrefabStageUtility.OpenPrefab(Prefabs + "Diver.prefab");
            var anim = stage.prefabContentsRoot.GetComponentInChildren<Animator>(true);
            Selection.activeGameObject = anim != null ? anim.gameObject : stage.prefabContentsRoot;
            View().Frame(Bounds(stage.prefabContentsRoot), true);
            EditorApplication.ExecuteMenuItem("Window/Animation/Animation");
            var w = EditorWindow.GetWindow<AnimationWindow>();
            var c = AssetDatabase.LoadAssetAtPath<AnimationClip>($"Assets/_Project/Animation/diver/{clip}.anim");
            if (w != null && c != null)
            {
                w.animationClip = c;
                w.time = c.length * 0.35f;
            }
        }

        static GameModeController OpenGame()
        {
            StageUtility.GoToMainStage();
            if (EditorSceneManager.GetActiveScene().path != GameScene)
                EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            return UnityEngine.Object.FindFirstObjectByType<GameModeController>(FindObjectsInactive.Include);
        }

        static void SceneSelect(Func<GameModeController, GameObject> pick, float size, bool wholeLevel, string expand = null)
        {
            var gm = OpenGame();
            var go = gm != null ? pick(gm) : null;
            if (go == null) return;
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
            if (expand != null) { var e = Find(expand); if (e != null) Expand(e); }
            var sv = View();
            if (wholeLevel) sv.Frame(Bounds(go), true);
            else sv.LookAt(go.transform.position, sv.rotation, size, true, true);
        }

        static void MarketPanel()
        {
            var gm = OpenGame();
            var panel = Find("Panel_Market");
            if (panel == null) return;
            // shown for the shot only; the scene is never saved
            for (var t = panel.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
            Selection.activeGameObject = panel;
            EditorGUIUtility.PingObject(panel);
            var rt = panel.GetComponent<RectTransform>();
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var b = new Bounds(corners[0], Vector3.zero);
            foreach (var c in corners) b.Encapsulate(c);
            View().Frame(b, true);
        }

        static void SelectAsset(string path)
        {
            var a = AssetDatabase.LoadMainAssetAtPath(path);
            if (a == null) return;
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = a;
            EditorGUIUtility.PingObject(a);
        }

        static GameObject Find(string name)
        {
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                var t = FindDeep(root.transform, name);
                if (t != null) return t.gameObject;
            }
            return null;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 4f);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Unfolds an object in the Hierarchy (internal API, so it is optional).</summary>
        static void Expand(GameObject go)
        {
            try
            {
                var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.SceneHierarchyWindow");
                var window = EditorWindow.GetWindow(type);
                var m = type.GetMethod("SetExpandedRecursive", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                m?.Invoke(window, new object[] { go.GetInstanceID(), true });
            }
            catch (Exception e) { Debug.LogWarning("[EditorCapture] could not expand the hierarchy: " + e.Message); }
        }
    }
}
