using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AlDana.EditorTools
{
    /// <summary>
    /// One-time project configuration (M0): URP with the 2D Renderer, player settings, sorting and physics layers,
    /// the Input System as the active input handler, the fixed timestep, and the TextMeshPro essentials.
    /// Safe to run again: every step checks what is already there.
    /// </summary>
    public static class ProjectSetup
    {
        public const string SettingsDir = "Assets/_Project/Settings";
        public const string PipelinePath = SettingsDir + "/URP_2D_Pipeline.asset";

        public static readonly string[] SortingLayers =
        {
            "Sky", "SkyFar", "ParallaxFar", "ParallaxMid", "LevelBack", "Level", "Props", "DepthTint", "Boat",
            "Pickups", "Creatures", "Player", "VFX", "WaterSurface", "Foreground", "UI"
        };

        [MenuItem("Al-Dana/Setup/Configure Project")]
        public static void Run()
        {
            Directory.CreateDirectory(SettingsDir);
            SetupRenderPipeline();
            SetupPlayer();
            SetupLayers();
            SetupInputHandler();
            SetupTime();
            ImportTmpEssentials();
            SaveControlsAsset();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] project configured");
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void SetupRenderPipeline()
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (asset == null)
            {
                // Same code path as Assets > Create > Rendering > URP Asset (with 2D Renderer).
                var t = Type.GetType("UnityEditor.Rendering.Universal.Renderer2DMenus+CreateUniversalPipelineAsset, Unity.RenderPipelines.Universal.Editor");
                if (t == null) throw new Exception("URP 2D asset creator not found");
                var action = ScriptableObject.CreateInstance(t);
                t.GetMethod("Action").Invoke(action, new object[] { 0, PipelinePath, null });
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
                if (asset == null) throw new Exception("URP asset was not created at " + PipelinePath);
            }
            asset.supportsHDR = false;
            asset.msaaSampleCount = 1;
            asset.renderScale = 1f;
            EditorUtility.SetDirty(asset);
            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
                QualitySettings.vSyncCount = 1;
                QualitySettings.antiAliasing = 0;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        static void SetupPlayer()
        {
            PlayerSettings.productName = "Al-Dana";
            if (string.IsNullOrEmpty(PlayerSettings.companyName) || PlayerSettings.companyName == "DefaultCompany")
                PlayerSettings.companyName = "Mohammed Ziyad";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
        }

        static void SetupLayers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            void SetLayer(int i, string n) { layers.GetArrayElementAtIndex(i).stringValue = n; }
            SetLayer(Bootstrap.LayerSeabed, "Seabed");
            SetLayer(Bootstrap.LayerDiver, "Diver");
            SetLayer(Bootstrap.LayerHazard, "Hazard");
            SetLayer(Bootstrap.LayerWorldTrigger, "WorldTrigger");

            var sorting = tm.FindProperty("m_SortingLayers");
            // Rebuild the list in contract order: Default first (back), then the B1 layers back to front.
            var wanted = new[] { "Default" }.Concat(SortingLayers).ToArray();
            var existingIds = new System.Collections.Generic.Dictionary<string, long>();
            for (int i = 0; i < sorting.arraySize; i++)
            {
                var e = sorting.GetArrayElementAtIndex(i);
                existingIds[e.FindPropertyRelative("name").stringValue] = e.FindPropertyRelative("uniqueID").longValue;
            }
            sorting.ClearArray();
            for (int i = 0; i < wanted.Length; i++)
            {
                sorting.InsertArrayElementAtIndex(i);
                var e = sorting.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("name").stringValue = wanted[i];
                long id = existingIds.TryGetValue(wanted[i], out long old) ? old : (wanted[i] == "Default" ? 0 : StableId(wanted[i]));
                e.FindPropertyRelative("uniqueID").longValue = id;
                var locked = e.FindPropertyRelative("locked");
                if (locked != null) locked.boolValue = false;
            }
            tm.ApplyModifiedPropertiesWithoutUndo();

            Physics2D.IgnoreLayerCollision(Bootstrap.LayerHazard, Bootstrap.LayerSeabed, true);
            Physics2D.IgnoreLayerCollision(Bootstrap.LayerWorldTrigger, Bootstrap.LayerSeabed, true);
            Physics2D.IgnoreLayerCollision(Bootstrap.LayerHazard, Bootstrap.LayerWorldTrigger, true);
            Physics2D.IgnoreLayerCollision(Bootstrap.LayerHazard, Bootstrap.LayerHazard, true);
            Physics2D.IgnoreLayerCollision(Bootstrap.LayerWorldTrigger, Bootstrap.LayerWorldTrigger, true);
            Physics2D.gravity = Vector2.zero;
        }

        static uint StableId(string s)
        {
            uint h = 2166136261;
            foreach (char c in s) { h ^= c; h *= 16777619; }
            return (h & 0x7FFFFFFF) | 1u;
        }

        static void SetupInputHandler()
        {
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0];
            var so = new SerializedObject(ps);
            var p = so.FindProperty("activeInputHandler");
            if (p != null && p.intValue != 1)
            {
                p.intValue = 1; // Input System package only
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("[Setup] active input handler set to the Input System package (takes effect after a restart)");
            }
        }

        static void SetupTime()
        {
            Time.fixedDeltaTime = 1f / 60f;
            var tmAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset");
            if (tmAsset.Length > 0)
            {
                var so = new SerializedObject(tmAsset[0]);
                var fixedStep = so.FindProperty("Fixed Timestep");
                if (fixedStep != null && fixedStep.propertyType == SerializedPropertyType.Float)
                {
                    fixedStep.floatValue = 1f / 60f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        static void ImportTmpEssentials()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return;
            const string pkg = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";
            string full = Path.GetFullPath(pkg);
            if (!File.Exists(full)) throw new Exception("TMP essentials package not found: " + full);
            // AssetDatabase.ImportPackage returns before importing in batch mode, so the package is unpacked by a script
            var psi = new System.Diagnostics.ProcessStartInfo("python",
                $"\"{Path.GetFullPath("Tools/setup/extract_unitypackage.py")}\" \"{full}\" \"{Path.GetFullPath(".")}\"")
            { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            using (var p = System.Diagnostics.Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0) throw new Exception("TMP essentials unpack failed: " + output);
                Debug.Log("[Setup] " + output.Trim());
            }
            AssetDatabase.Refresh();
            Debug.Log("[Setup] imported TMP Essential Resources");
        }

        static void SaveControlsAsset()
        {
            string path = SettingsDir + "/AlDanaControls.inputactions";
            var asset = GameInput.Create();
            File.WriteAllText(path, asset.ToJson());
            UnityEngine.Object.DestroyImmediate(asset);
            AssetDatabase.ImportAsset(path);
        }
    }
}
