using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AlDana.EditorTools
{
    /// <summary>
    /// The Al-Dana menu. BuildEverything regenerates data, art imports, prefabs, the level and all 7 scenes
    /// from the source files, so one batch command rebuilds the project reproducibly (7.2).
    /// </summary>
    public static class ADMenu
    {
        public const string BuildDir = "Builds/Windows";
        public const string ExeName = "AlDana.exe";

        [MenuItem("Al-Dana/Build Everything", priority = 0)]
        public static void BuildEverything()
        {
            var t0 = DateTime.Now;
            BalanceImporter.ImportAll();
            var skin = PlaceholderUI.EnsureSkin();
            PlaceholderArt.ApplyIcons(skin);
            BrandImporter.Apply(skin);
            ArabicFontImporter.Import(skin);        // P7 Readex Pro AD for Arabic text
            var audio = AudioCueImporter.Import();   // P5 audio rendered by Tools/audio/render_audio.py
            var vfx = VfxBuilder.Build();             // P4 particle prefabs from Tools/data/vfx
            var db = BalanceImporter.Database();
            db.ui = skin;
            if (audio != null) db.audio = audio;
            if (vfx != null) db.vfx = vfx;
            EditorUtility.SetDirty(db);
            SceneBuilder.BuildShellScenes(skin);
            GameSceneBuilder.Build(db, skin);
            SceneBuilder.SetBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Build] everything rebuilt in {(DateTime.Now - t0).TotalSeconds:F1} s");
        }

        [MenuItem("Al-Dana/Build Windows Player", priority = 20)]
        public static void BuildWindowsMenu() => BuildWindows();

        public static bool BuildWindows()
        {
            var db = BalanceImporter.Database();
            LevelBuilder.Validate(db, LevelBuilder.LoadLevel(db)); // B5 rules before every build
            // bug B013: with the default Direct3D 12 the player crashed in D3D12Core.dll while quitting from GameOver
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            db.buildVersion = PlayerSettings.bundleVersion + " (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ")";
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            string root = BalanceImporter.ProjectRoot;
            string outDir = Path.Combine(root, BuildDir);
            Directory.CreateDirectory(outDir);
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Path.Combine(outDir, ExeName),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var sum = report.summary;
            // the OFL asks for the licence to travel with the font: put the licences of the game's fonts next to it
            foreach (var name in new[] { "ReadexProAD-OFL.txt", "Amiri-OFL.txt" })
            {
                string ofl = Path.Combine(root, ArabicFontImporter.FontDir, name);
                if (sum.result != UnityEditor.Build.Reporting.BuildResult.Succeeded || !File.Exists(ofl)) continue;
                Directory.CreateDirectory(Path.Combine(outDir, "Licences"));
                File.Copy(ofl, Path.Combine(outDir, "Licences", name), true);
            }
            string text =
                $"result: {sum.result}\n" +
                $"version: {db.buildVersion}\n" +
                $"platform: {sum.platform}\n" +
                $"output: {sum.outputPath}\n" +
                $"size_bytes: {sum.totalSize}\n" +
                $"build_seconds: {sum.totalTime.TotalSeconds:F1}\n" +
                $"errors: {sum.totalErrors}\n" +
                $"warnings: {sum.totalWarnings}\n" +
                $"unity: {Application.unityVersion}\n" +
                $"scripting_backend: {PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone)}\n" +
                $"graphics_api: {string.Join(", ", PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64))}\n" +
                $"scenes: {string.Join(", ", options.scenes.Select(Path.GetFileNameWithoutExtension))}\n" +
                $"finished: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n";
            Directory.CreateDirectory(Path.Combine(root, "Evidence", "Tests"));
            File.WriteAllText(Path.Combine(root, "Evidence", "Tests", "build_report.txt"), text);
            Debug.Log("[Build] " + text.Replace("\n", " | "));
            return sum.result == BuildResult.Succeeded;
        }

        // ------------------------------------------------------------------ batch entry points
        public static void BatchBuildEverything() => Batch(() => { BuildEverything(); return true; });
        public static void BatchBuildEverythingAndPlayer() => Batch(() => { BuildEverything(); return BuildWindows(); });
        public static void BatchBuildPlayer() => Batch(BuildWindows);

        static void Batch(Func<bool> work)
        {
            int code = 1;
            try { code = work() ? 0 : 1; }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }
    }
}
