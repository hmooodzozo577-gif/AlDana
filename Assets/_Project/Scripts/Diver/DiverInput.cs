using UnityEngine;

namespace AlDana
{
    /// <summary>Where the diver's steering comes from: the player, the QA autopilot or a test.</summary>
    public interface IDiverInput
    {
        /// <summary>Swim direction; analog magnitude is kept (at most 1).</summary>
        Vector2 Move { get; }

        /// <summary>True once per Kick press. Called from Update.</summary>
        bool KickPressed();
    }

    /// <summary>Keyboard and gamepad through the Dive action map (D9).</summary>
    public sealed class PlayerDiverInput : IDiverInput
    {
        public Vector2 Move => Vector2.ClampMagnitude(GameInput.Move.ReadValue<Vector2>(), 1f);
        public bool KickPressed() => GameInput.Kick.WasPressedThisFrame();
    }

    /// <summary>Input set by code (autopilot and PlayMode tests).</summary>
    public sealed class ScriptedDiverInput : IDiverInput
    {
        public Vector2 move;
        bool kick;

        public Vector2 Move => Vector2.ClampMagnitude(move, 1f);
        public void Kick() => kick = true;

        public bool KickPressed()
        {
            bool k = kick;
            kick = false;
            return k;
        }
    }
}
