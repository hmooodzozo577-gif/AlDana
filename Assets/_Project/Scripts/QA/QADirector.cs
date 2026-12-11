using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlDana
{
    /// <summary>
    /// Runs a scripted QA scenario in the built game (9): drives the menus through their real buttons,
    /// steers the diver with the autopilot, takes screenshots and writes an event log. Exits when done.
    /// </summary>
    public partial class QADirector : MonoBehaviour
    {
        public static QADirector Instance { get; private set; }
        readonly StringBuilder events = new StringBuilder("realtime_s,game_time_s,frame,scene,event,detail\n");
        int shotIndex;
        int errors;
        string outDir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
            outDir = QACommandLine.OutDir;
            Directory.CreateDirectory(outDir);
            Application.logMessageReceived += OnLog;
        }

        void OnDestroy() => Application.logMessageReceived -= OnLog;

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                errors++;
                Log("ERROR", msg.Replace('\n', ' '));
            }
        }

        IEnumerator Start()
        {
            Log("START", $"scenario={QACommandLine.Scenario} seed={QACommandLine.Seed} upgrades={QACommandLine.Upgrades.Count} screen={Screen.width}x{Screen.height}");
            StartCoroutine(Watchdog());
            yield return null;
            IEnumerator routine = Pick(QACommandLine.Scenario);
            if (routine == null)
            {
                Log("FAIL", "unknown scenario " + QACommandLine.Scenario);
                Finish(3);
                yield break;
            }
            yield return routine;
        }

        IEnumerator Watchdog()
        {
            float end = Time.realtimeSinceStartup + QACommandLine.TimeoutSeconds;
            while (Time.realtimeSinceStartup < end) yield return null;
            Log("FAIL", "timeout");
            Finish(2);
        }

        IEnumerator Pick(string name)
        {
            switch (name)
            {
                case "scenes": return ScenesScenario();
            }
            return PickGameplay(name);
        }

        // ------------------------------------------------------------------ helpers
        public void Log(string ev, string detail = "")
        {
            var ci = CultureInfo.InvariantCulture;
            string scene = SceneManager.GetActiveScene().name;
            events.Append(Time.realtimeSinceStartup.ToString("F2", ci)).Append(',')
                  .Append(Time.time.ToString("F2", ci)).Append(',')
                  .Append(Time.frameCount).Append(',').Append(scene).Append(',')
                  .Append(ev).Append(',').Append('"').Append((detail ?? "").Replace("\"", "'")).Append('"').Append('\n');
            Debug.Log($"[QA] {ev} {detail}");
        }

        public IEnumerator Shot(string name)
        {
            if (!QACommandLine.Capture || QACommandLine.Scenario == "video") yield break; // no capture hitches in the video
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            shotIndex++;
            string file = $"SCR_{shotIndex:00}_{name}.png";
            File.WriteAllBytes(Path.Combine(outDir, file), tex.EncodeToPNG());
            Destroy(tex);
            Log("SHOT", file);
        }

        public IEnumerator WaitScene(SceneId id, float timeout = 20f)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (Time.realtimeSinceStartup < end)
            {
                if (SceneFlow.Instance != null && !SceneFlow.Instance.Busy && SceneManager.GetActiveScene().name == id.ToString()) break;
                yield return null;
            }
            if (SceneManager.GetActiveScene().name != id.ToString()) Log("FAIL", "scene not reached: " + id);
            else Log("SCENE", id.ToString());
            yield return WaitRealtime(0.3f);
        }

        public static IEnumerator WaitRealtime(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        /// <summary>Presses a real UI button by its GameObject name (the same onClick a player triggers).</summary>
        public bool Click(string buttonName)
        {
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (b.name != buttonName || !b.interactable) continue;
                Log("CLICK", buttonName);
                b.onClick.Invoke();
                return true;
            }
            Log("FAIL", "button not found: " + buttonName);
            return false;
        }

        public IEnumerator ClickAndWait(string buttonName, SceneId next)
        {
            Click(buttonName);
            yield return WaitScene(next);
        }

        public void Finish(int code)
        {
            Log("END", $"exit={code} errors={errors}");
            File.WriteAllText(Path.Combine(outDir, $"qa_events_{QACommandLine.Scenario}.csv"), events.ToString());
            if (FrameLogger.Instance != null) FrameLogger.Instance.Write();
            SaveService.Flush();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(errors > 0 && code == 0 ? 1 : code);
#endif
        }

        // ------------------------------------------------------------------ scenario: every scene through its links
        IEnumerator ScenesScenario()
        {
            yield return WaitScene(SceneId.MainMenu);
            yield return Shot("MainMenu");
            yield return ClickAndWait("Button_HowToPlay", SceneId.HowToPlay);
            yield return Shot("HowToPlay");
            yield return ClickAndWait("Button_Back", SceneId.MainMenu);
            yield return ClickAndWait("Button_Settings", SceneId.Settings);
            yield return Shot("Settings");
            yield return ClickAndWait("Button_Back", SceneId.MainMenu);
            yield return ClickAndWait("Button_Credits", SceneId.Credits);
            yield return Shot("Credits");
            yield return ClickAndWait("Button_Back", SceneId.MainMenu);
            yield return ClickAndWait("Button_Play", SceneId.Game);
            yield return WaitRealtime(1.0f);
            yield return Shot("Game");
            yield return ScenesFromGame();
            yield return ClickAndWait("Button_MainMenu", SceneId.MainMenu);
            yield return Shot("MainMenu_end");
            Finish(0);
        }
    }
}
