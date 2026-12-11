using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AlDana
{
    /// <summary>HowToPlay and Credits: a Back button (and Esc / gamepad East) that returns where the scene was opened from.</summary>
    public class BackButtonController : MonoBehaviour
    {
        public ShellScene shell;
        public Button back;

        void Awake() => back.onClick.AddListener(shell.Back);

        void Update()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
                shell.Back();
        }
    }
}
