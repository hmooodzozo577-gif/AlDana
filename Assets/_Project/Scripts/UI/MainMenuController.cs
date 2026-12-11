using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlDana
{
    /// <summary>MainMenu: Play, How to Play, Settings, Credits, Quit, the best score (B7) and the language switch.</summary>
    public class MainMenuController : MonoBehaviour
    {
        public Button play, howToPlay, settings, credits, quit;
        public TextMeshProUGUI bestScore;

        void Awake()
        {
            play.onClick.AddListener(() => Go(SceneId.Game, "sfx_ui_confirm"));
            howToPlay.onClick.AddListener(() => Go(SceneId.HowToPlay, "sfx_ui_confirm"));
            settings.onClick.AddListener(() => Go(SceneId.Settings, "sfx_ui_confirm"));
            credits.onClick.AddListener(() => Go(SceneId.Credits, "sfx_ui_confirm"));
            quit.onClick.AddListener(() => { ShellScene.UiSound("sfx_ui_back"); SceneFlow.Instance.Quit(); });
            ShowBest();
        }

        void OnEnable() => Loc.Changed += ShowBest;
        void OnDisable() => Loc.Changed -= ShowBest;

        void ShowBest()
        {
            if (bestScore != null) bestScore.text = Loc.F("menu.best_score", SaveService.BestScore);
        }

        static void Go(SceneId id, string sfx)
        {
            ShellScene.UiSound(sfx);
            SceneFlow.Instance.Load(id);
        }
    }
}
