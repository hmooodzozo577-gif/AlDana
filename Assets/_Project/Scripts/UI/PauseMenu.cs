using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlDana
{
    /// <summary>The Pause overlay in Game (B7): Resume, Restart, How to Play (the HowToPlay scene loaded additively) and Main Menu.</summary>
    public class PauseMenu : MonoBehaviour
    {
        public CanvasGroup group;
        public Button resume, restart, howToPlay, mainMenu;

        public bool IsOpen { get; private set; }
        /// <summary>Frame the menu closed on, so the same Esc press does not reopen it.</summary>
        public int ClosedFrame { get; private set; } = -1;
        GameModeController gm;
        float previousScale = 1f;
        int openedFrame;

        void Awake()
        {
            resume.onClick.AddListener(Resume);
            restart.onClick.AddListener(() => { Sound(); Close(false); gm.Restart(); });
            howToPlay.onClick.AddListener(() => { Sound(); SceneFlow.Instance.OpenOverlay(SceneId.HowToPlay); });
            mainMenu.onClick.AddListener(() => { Sound(); Close(false); gm.QuitToMenu(); });
            SceneFlow.OverlayClosed += OnOverlayClosed;
            Hide();
        }

        void OnDestroy() => SceneFlow.OverlayClosed -= OnOverlayClosed;

        static void Sound() => ShellScene.UiSound("sfx_ui_confirm");

        void OnOverlayClosed()
        {
            if (IsOpen) ShellScene.Select(resume.gameObject);
        }

        public void Open(GameModeController c)
        {
            if (IsOpen) return;
            gm = c;
            IsOpen = true;
            openedFrame = Time.frameCount;
            previousScale = Time.timeScale;
            Time.timeScale = 0f;
            AudioManager.Instance?.Play("sfx_ui_pause");
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            ShellScene.Select(resume.gameObject);
            c.Log("pause");
        }

        public void Resume()
        {
            if (!IsOpen) return;
            ShellScene.UiSound("sfx_ui_back");
            Close(true);
        }

        void Close(bool restoreTime)
        {
            IsOpen = false;
            ClosedFrame = Time.frameCount;
            if (restoreTime) Time.timeScale = previousScale;
            Hide();
            if (gm != null && gm.boat != null && gm.boat.IsOpen) ShellScene.Select(gm.boat.diveButton.gameObject);
        }

        void Hide()
        {
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        void Update()
        {
            if (!IsOpen || Time.frameCount == openedFrame) return;
            if (SceneFlow.Instance != null && SceneFlow.Instance.OverlayOpen) return;
            if (GameInput.Pause.WasPressedThisFrame() || GameInput.BoatPause.WasPressedThisFrame()) Resume();
        }

        // ------------------------------------------------------------------ builder (editor)
        public static PauseMenu Build(Transform canvas)
        {
            var root = UIFactory.Stretch(canvas, "PauseMenu");
            var dim = UIFactory.Fill(root, new Color(0.01f, 0.04f, 0.08f, 0.7f));
            dim.raycastTarget = true;
            var pm = root.gameObject.AddComponent<PauseMenu>();
            pm.group = root.gameObject.AddComponent<CanvasGroup>();
            Vector2 C = new Vector2(0.5f, 0.5f);
            var panel = UIFactory.Panel(root, "Panel_Pause", C, Vector2.zero, new Vector2(620f, 660f), Palette.UIPanelSolid);
            UIKit.Label(panel, "Title", "pause.title", 64f, Palette.UIGold, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(560f, 90f), TextAlignmentOptions.Center, true, FontStyles.Bold);
            pm.resume = UIFactory.Button(panel, "Button_Resume", "pause.resume", C, new Vector2(0f, 110f), new Vector2(440f, 90f), true);
            pm.restart = UIFactory.Button(panel, "Button_Restart", "pause.restart", C, new Vector2(0f, 0f), new Vector2(440f, 90f));
            pm.howToPlay = UIFactory.Button(panel, "Button_HowToPlay", "menu.how_to_play", C, new Vector2(0f, -110f), new Vector2(440f, 90f));
            pm.mainMenu = UIFactory.Button(panel, "Button_MainMenu", "common.main_menu", C, new Vector2(0f, -220f), new Vector2(440f, 90f));
            return pm;
        }
    }
}
