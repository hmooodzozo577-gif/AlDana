using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;

namespace AlDana
{
    /// <summary>
    /// Logs every frame time to CSV (Evidence/Perf) and writes a summary: average FPS, 1 % low FPS,
    /// worst frame in ms and memory. Runs in QA runs and development builds.
    /// </summary>
    public class FrameLogger : MonoBehaviour
    {
        public static FrameLogger Instance { get; private set; }
        public string Tag = "";

        struct Row { public float t, ms; public byte scene; public string tag; }
        readonly List<Row> rows = new List<Row>(40000);
        readonly List<float> memory = new List<float>();
        float nextMem;
        bool written;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake() => Instance = this;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (Time.frameCount < 10) return; // skip start-up frames
            byte scene = SceneFlow.Instance != null ? (byte)SceneFlow.Instance.Current : (byte)0;
            rows.Add(new Row { t = Time.realtimeSinceStartup, ms = dt * 1000f, scene = scene, tag = Tag });
            if (Time.realtimeSinceStartup >= nextMem)
            {
                nextMem = Time.realtimeSinceStartup + 1f;
                memory.Add(MemoryMB());
            }
        }

        public static float MemoryMB()
        {
            long bytes = 0;
            try { bytes = System.Diagnostics.Process.GetCurrentProcess().WorkingSet64; } catch { /* not available */ }
            if (bytes <= 0) bytes = Profiler.GetTotalAllocatedMemoryLong();
            return bytes / (1024f * 1024f);
        }

        void OnApplicationQuit() => Write();

        /// <summary>Writes perf_frames.csv and perf_summary.csv into the QA output folder.</summary>
        public void Write()
        {
            if (written || rows.Count == 0) return;
            written = true;
            string dir = QACommandLine.OutDir;
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Application.persistentDataPath, "Perf");
            Directory.CreateDirectory(dir);
            var sb = new StringBuilder("time_s,frame_ms,scene,tag\n");
            foreach (var r in rows)
                sb.Append(r.t.ToString("F3", CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.ms.ToString("F3", CultureInfo.InvariantCulture)).Append(',')
                  .Append(((SceneId)r.scene).ToString()).Append(',').Append(r.tag).Append('\n');
            File.WriteAllText(Path.Combine(dir, "perf_frames.csv"), sb.ToString());

            var summary = new StringBuilder("scenario,scope,frames,avg_fps,one_percent_low_fps,worst_frame_ms,memory_avg_mb,memory_max_mb,resolution,vsync\n");
            AppendSummary(summary, "all", r => true);
            AppendSummary(summary, "Game", r => r.scene == (byte)SceneId.Game);
            AppendSummary(summary, "Game:Dive", r => r.scene == (byte)SceneId.Game && r.tag == "Dive");
            File.WriteAllText(Path.Combine(dir, "perf_summary.csv"), summary.ToString());
        }

        void AppendSummary(StringBuilder sb, string scope, System.Func<Row, bool> pick)
        {
            var ms = new List<float>();
            foreach (var r in rows) if (pick(r)) ms.Add(r.ms);
            if (ms.Count == 0) return;
            double total = 0;
            foreach (var m in ms) total += m;
            float avgFps = (float)(ms.Count / (total / 1000.0));
            ms.Sort();
            int n1 = Mathf.Max(1, ms.Count / 100);
            double worstTotal = 0;
            for (int i = ms.Count - n1; i < ms.Count; i++) worstTotal += ms[i];
            float lowFps = (float)(n1 / (worstTotal / 1000.0));
            float worst = ms[ms.Count - 1];
            float memAvg = 0, memMax = 0;
            foreach (var m in memory) { memAvg += m; memMax = Mathf.Max(memMax, m); }
            if (memory.Count > 0) memAvg /= memory.Count;
            var ci = CultureInfo.InvariantCulture;
            sb.Append(QACommandLine.Scenario ?? "manual").Append(',').Append(scope).Append(',').Append(ms.Count).Append(',')
              .Append(avgFps.ToString("F1", ci)).Append(',').Append(lowFps.ToString("F1", ci)).Append(',')
              .Append(worst.ToString("F2", ci)).Append(',').Append(memAvg.ToString("F0", ci)).Append(',').Append(memMax.ToString("F0", ci)).Append(',')
              .Append(Screen.width).Append('x').Append(Screen.height).Append(',').Append(QualitySettings.vSyncCount).Append('\n');
        }
    }
}
