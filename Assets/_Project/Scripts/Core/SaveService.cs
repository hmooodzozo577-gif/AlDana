using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// Settings and the best score, saved with PlayerPrefs (D12, B7 Settings).
    /// QA runs use their own key prefix so automated runs never touch the player's real best score.
    /// </summary>
    public static class SaveService
    {
        static string P => QACommandLine.Active ? "aldana.qa." : "aldana.";

        public static int BestScore
        {
            get => PlayerPrefs.GetInt(P + "best", 0);
            private set { PlayerPrefs.SetInt(P + "best", value); PlayerPrefs.Save(); }
        }

        /// <summary>Saves the score if it beats the best one. Returns true when it is a new best.</summary>
        public static bool SubmitScore(int score)
        {
            if (score <= BestScore) return false;
            BestScore = score;
            return true;
        }

        public static void ResetBestScoreForTests() { PlayerPrefs.DeleteKey(P + "best"); PlayerPrefs.Save(); }

        public static float MasterVolume { get => PlayerPrefs.GetFloat(P + "vol.master", 0.8f); set => PlayerPrefs.SetFloat(P + "vol.master", Mathf.Clamp01(value)); }
        public static float MusicVolume { get => PlayerPrefs.GetFloat(P + "vol.music", 0.7f); set => PlayerPrefs.SetFloat(P + "vol.music", Mathf.Clamp01(value)); }
        public static float SfxVolume { get => PlayerPrefs.GetFloat(P + "vol.sfx", 0.9f); set => PlayerPrefs.SetFloat(P + "vol.sfx", Mathf.Clamp01(value)); }
        /// <summary>The game language ("ar" or "en"); Arabic by default.</summary>
        public static Language Language { get => PlayerPrefs.GetString(P + "lang", "ar") == "en" ? Language.English : Language.Arabic; set => PlayerPrefs.SetString(P + "lang", value == Language.English ? "en" : "ar"); }
        public static bool ShowTips { get => PlayerPrefs.GetInt(P + "tips", 1) == 1; set => PlayerPrefs.SetInt(P + "tips", value ? 1 : 0); }
        public static bool Fullscreen { get => PlayerPrefs.GetInt(P + "fullscreen", 1) == 1; set => PlayerPrefs.SetInt(P + "fullscreen", value ? 1 : 0); }
        public static int ResolutionWidth { get => PlayerPrefs.GetInt(P + "res.w", 0); set => PlayerPrefs.SetInt(P + "res.w", value); }
        public static int ResolutionHeight { get => PlayerPrefs.GetInt(P + "res.h", 0); set => PlayerPrefs.SetInt(P + "res.h", value); }

        public static void Flush() => PlayerPrefs.Save();

        /// <summary>Applies the saved display settings. QA runs keep the window size given on the command line.</summary>
        public static void ApplyDisplay()
        {
            if (QACommandLine.Active || Application.isEditor) return;
            int w = ResolutionWidth, h = ResolutionHeight;
            var mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (w > 0 && h > 0) Screen.SetResolution(w, h, mode);
            else Screen.fullScreenMode = mode;
        }
    }
}
