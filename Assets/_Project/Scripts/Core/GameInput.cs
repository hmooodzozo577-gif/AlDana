using UnityEngine;
using UnityEngine.InputSystem;

namespace AlDana
{
    /// <summary>
    /// The game's input actions (D9), built in code so they are the single source for gameplay, glyphs and tests.
    /// The editor also saves them as Settings/AlDanaControls.inputactions for reference.
    /// Maps: Dive (Move, Kick, Pause) and Boat (Dive, Pause). Menus use the UI module's default actions.
    /// </summary>
    public static class GameInput
    {
        static InputActionAsset asset;

        public static InputActionAsset Asset
        {
            get
            {
                if (asset == null)
                {
                    asset = Create();
                    asset.Enable();
                }
                return asset;
            }
        }

        public static InputAction Move => Asset.FindAction("Dive/Move", true);
        public static InputAction Kick => Asset.FindAction("Dive/Kick", true);
        public static InputAction Pause => Asset.FindAction("Dive/Pause", true);
        public static InputAction BoatDive => Asset.FindAction("Boat/Dive", true);
        public static InputAction BoatPause => Asset.FindAction("Boat/Pause", true);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => asset = null;

        public static InputActionAsset Create()
        {
            var a = ScriptableObject.CreateInstance<InputActionAsset>();
            a.name = "AlDanaControls";

            var dive = a.AddActionMap("Dive");
            var move = dive.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick");
            move.AddBinding("<Gamepad>/dpad");

            var kick = dive.AddAction("Kick", InputActionType.Button);
            kick.AddBinding("<Keyboard>/space");
            kick.AddBinding("<Gamepad>/buttonSouth");

            var pause = dive.AddAction("Pause", InputActionType.Button);
            pause.AddBinding("<Keyboard>/escape");
            pause.AddBinding("<Gamepad>/start");

            var boat = a.AddActionMap("Boat");
            var go = boat.AddAction("Dive", InputActionType.Button);
            go.AddBinding("<Keyboard>/space");
            go.AddBinding("<Keyboard>/enter");
            go.AddBinding("<Keyboard>/numpadEnter");
            var bpause = boat.AddAction("Pause", InputActionType.Button);
            bpause.AddBinding("<Keyboard>/escape");
            bpause.AddBinding("<Gamepad>/start");
            return a;
        }
    }
}
