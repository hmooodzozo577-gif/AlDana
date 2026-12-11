using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlDana
{
    /// <summary>Results of the last run, handed from Game to GameOver and Victory.</summary>
    public class RunResult
    {
        public bool won;
        public int score, bestScore, rupeesEarned, livesLeft, faints;
        public bool newBest, alDana;
        public float timeSeconds, deepestMetres;
        public int small, large, rare, empty;
        public int seed;
    }

    /// <summary>
    /// Owns every scene transition (7.2): a fade on unscaled time, the run results for the end screens,
    /// and the additive How to Play overlay opened from Pause.
    /// </summary>
    public class SceneFlow : MonoBehaviour
    {
        public static SceneFlow Instance { get; private set; }
        public static RunResult LastResult;
        /// <summary>The intro plays once per launch and is skipped on Retry and Restart.</summary>
        public static bool IntroPlayedThisLaunch;
        public static bool SkipIntroNextGame;

        public static event Action<SceneId> SceneReady;

        public bool Busy { get; private set; }
        public bool OverlayOpen { get; private set; }
        public SceneId Current { get; private set; }

        CanvasGroup fade;
        float fadeSeconds = 0.4f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            LastResult = null;
            IntroPlayedThisLaunch = false;
            SkipIntroNextGame = false;
            SceneReady = null;
        }

        public void Init(float fadeDuration)
        {
            Instance = this;
            if (fadeDuration > 0f) fadeSeconds = fadeDuration;
            var canvasGo = new GameObject("FadeCanvas", typeof(Canvas), typeof(CanvasGroup));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            fade = canvasGo.GetComponent<CanvasGroup>();
            var img = new GameObject("Black", typeof(RectTransform), typeof(Image));
            img.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)img.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            img.GetComponent<Image>().color = Color.black;
            fade.alpha = 0f;
            fade.blocksRaycasts = false;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Current = Parse(SceneManager.GetActiveScene().name);
        }

        void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        static void OnSceneLoaded(Scene s, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single && Instance != null) Instance.Current = Parse(s.name);
        }

        public static SceneId Parse(string name) => Enum.TryParse(name, out SceneId id) ? id : SceneId.MainMenu;

        public void Load(SceneId id)
        {
            if (Busy) return;
            StartCoroutine(LoadRoutine(id));
        }

        IEnumerator LoadRoutine(SceneId id)
        {
            Busy = true;
            yield return Fade(0f, 1f);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            OverlayOpen = false;
            var op = SceneManager.LoadSceneAsync(id.ToString(), LoadSceneMode.Single);
            while (!op.isDone) yield return null;
            Current = id;
            yield return null;
            yield return Fade(1f, 0f);
            Busy = false;
            SceneReady?.Invoke(id);
        }

        /// <summary>Loads HowToPlay additively over the paused game (Pause → How to Play).</summary>
        public void OpenOverlay(SceneId id)
        {
            if (Busy || OverlayOpen) return;
            StartCoroutine(OverlayRoutine(id));
        }

        IEnumerator OverlayRoutine(SceneId id)
        {
            Busy = true;
            var op = SceneManager.LoadSceneAsync(id.ToString(), LoadSceneMode.Additive);
            while (!op.isDone) yield return null;
            OverlayOpen = true;
            Busy = false;
        }

        public void CloseOverlay(SceneId id)
        {
            if (!OverlayOpen) return;
            StartCoroutine(CloseRoutine(id));
        }

        IEnumerator CloseRoutine(SceneId id)
        {
            var op = SceneManager.UnloadSceneAsync(id.ToString());
            while (op != null && !op.isDone) yield return null;
            OverlayOpen = false;
            OverlayClosed?.Invoke();
        }

        public static event Action OverlayClosed;

        /// <summary>True when the given scene was loaded as an overlay over another scene.</summary>
        public static bool IsOverlay(Scene s) => SceneManager.sceneCount > 1 && SceneManager.GetActiveScene() != s;

        public IEnumerator Fade(float from, float to, float seconds = -1f)
        {
            if (seconds < 0f) seconds = fadeSeconds;
            fade.blocksRaycasts = true;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                fade.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / seconds));
                yield return null;
            }
            fade.alpha = to;
            fade.blocksRaycasts = to > 0.01f;
        }

        public void Quit()
        {
            SaveService.Flush();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
