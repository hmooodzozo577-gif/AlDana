using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace AlDana
{
    /// <summary>Tracks the last device used, so prompts and tips show keyboard or gamepad glyphs (B7).</summary>
    public class InputGlyphs : MonoBehaviour
    {
        public static bool UsingGamepad { get; private set; }
        public static event Action Changed;

        IDisposable listener;

        void OnEnable()
        {
            listener = InputSystem.onAnyButtonPress.Call(ctrl => Set(ctrl.device is Gamepad));
        }

        void OnDisable() => listener?.Dispose();

        void Update()
        {
            var pad = Gamepad.current;
            if (!UsingGamepad && pad != null && pad.leftStick.ReadValue().sqrMagnitude > 0.25f) Set(true);
            var mouse = Mouse.current;
            if (UsingGamepad && mouse != null && mouse.delta.ReadValue().sqrMagnitude > 4f) Set(false);
        }

        static void Set(bool pad)
        {
            if (pad == UsingGamepad) return;
            UsingGamepad = pad;
            Changed?.Invoke();
        }

        /// <summary>Display name of the Kick control for the current device.</summary>
        public static string KickName => Loc.T(UsingGamepad ? "key.pad_south" : "key.space");
        public static string PauseName => Loc.T(UsingGamepad ? "key.pad_start" : "key.esc");
    }
}
