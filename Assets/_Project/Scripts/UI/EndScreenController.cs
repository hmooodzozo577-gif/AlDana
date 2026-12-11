using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlDana
{
    /// <summary>
    /// GameOver ("THE SEASON ENDS") and Victory ("AL-DANA!"): run stats, score, best score,
    /// Retry or Play Again, and Main Menu (B7, D12). Victory plays its story first when one is set.
    /// </summary>
    public class EndScreenController : MonoBehaviour
    {
        public bool victory;
        public Button again, mainMenu;
        public TextMeshProUGUI stats, score, best;
        public GameObject resultsRoot;
        public StoryPlayer story;

        void Awake()
        {
            again.onClick.AddListener(() =>
            {
                ShellScene.UiSound("sfx_ui_confirm");
                SceneFlow.SkipIntroNextGame = true;
                SceneFlow.Instance.Load(SceneId.Game);
            });
            mainMenu.onClick.AddListener(() =>
            {
                ShellScene.UiSound("sfx_ui_back");
                SceneFlow.Instance.Load(SceneId.MainMenu);
            });
            Fill(SceneFlow.LastResult);
        }

        IEnumerator Start()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.StopAmbience();
                AudioManager.Instance.SetUnderwater(false);
                AudioManager.Instance.StopAllLoops();
                AudioManager.Instance.PlayMusic(victory ? "mus_boat" : "mus_menu", 1.5f);
                AudioManager.Instance.Play(victory ? "mus_sting_victory" : "mus_sting_gameover");
            }
            if (story != null && story.HasStory)
            {
                if (resultsRoot != null) resultsRoot.SetActive(false);
                yield return story.Play();
                if (resultsRoot != null) resultsRoot.SetActive(true);
            }
            ShellScene.Select(again.gameObject);
        }

        void Fill(RunResult r)
        {
            if (r == null)
            {
                stats.text = Loc.T("end.no_results");
                score.text = Loc.F("end.score", 0);
                best.text = Loc.F("end.best", SaveService.BestScore);
                return;
            }
            int mins = (int)(r.timeSeconds / 60f), secs = (int)(r.timeSeconds % 60f);
            stats.text =
                Loc.F("end.stat_time", $"{mins}:{secs:00}") + "\n" +
                Loc.F("end.stat_pearls", r.small, r.large, r.rare) + "\n" +
                Loc.F("end.stat_deepest", r.deepestMetres.ToString("0", System.Globalization.CultureInfo.InvariantCulture)) + "\n" +
                Loc.F("end.stat_faints", r.faints) + "\n" +
                Loc.F("end.stat_rupees", r.rupeesEarned) + "\n" +
                Loc.F("end.stat_lives", r.livesLeft) + (r.alDana ? "\n" + Loc.T("end.stat_dana") : "");
            score.text = Loc.F("end.score", r.score);
            best.text = Loc.F(r.newBest ? "end.new_best" : "end.best", r.bestScore);
        }
    }
}
