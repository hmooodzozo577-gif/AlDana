using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace AlDana
{
    /// <summary>
    /// Common setup for menu and end scenes: music, and the overlay case (HowToPlay loaded additively over
    /// the paused game), where the scene's own camera, listener and event system step aside.
    /// </summary>
    public class ShellScene : MonoBehaviour
    {
        public string music = "mus_menu";
        public Camera sceneCamera;
        public EventSystem eventSystem;
        public GameObject firstSelected;

        public bool IsOverlay { get; private set; }

        void Awake()
        {
            IsOverlay = SceneFlow.IsOverlay(gameObject.scene);
            if (IsOverlay)
            {
                if (sceneCamera != null) sceneCamera.gameObject.SetActive(false);
                if (eventSystem != null) eventSystem.gameObject.SetActive(false);
            }
        }

        void Start()
        {
            if (!IsOverlay && !string.IsNullOrEmpty(music) && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayMusic(music);
                AudioManager.Instance.StopAmbience();
                AudioManager.Instance.SetUnderwater(false);
            }
            Select(firstSelected);
        }

        public static void Select(GameObject go)
        {
            if (go == null) return;
            var es = EventSystem.current;
            if (es != null) es.SetSelectedGameObject(go);
        }

        public static void UiSound(string id)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.Play(id);
        }

        /// <summary>Back from a shell scene: closes the overlay or returns to the main menu.</summary>
        public void Back()
        {
            UiSound("sfx_ui_back");
            if (IsOverlay) SceneFlow.Instance.CloseOverlay(SceneFlow.Parse(gameObject.scene.name));
            else SceneFlow.Instance.Load(SceneId.MainMenu);
        }
    }
}
