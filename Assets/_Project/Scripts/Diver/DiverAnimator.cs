using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// Plays the P2 diver clips (specs/anim/diver.anim.json) on the rig's Animator: idle_float, swim and
    /// surface_breathe from the diver's motion; kick, collect and sting once; faint, board and cheer when the game
    /// asks. Also keeps the breath bubble stream (vfx_breath_bubbles) at loc_mouth while the diver is underwater.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class DiverAnimator : MonoBehaviour
    {
        public DiverController diver;
        [Tooltip("Speed (units/s) above which the swim clip plays")] public float swimThreshold = 0.5f;

        Animator anim;
        RigEventRouter router;
        string current;
        float lockUntil;
        string hold;
        ParticleSystem breath;

        public string Current => current;

        void Awake()
        {
            anim = GetComponent<Animator>();
            router = GetComponent<RigEventRouter>();
        }

        void OnEnable()
        {
            if (diver != null) diver.Kicked += OnKick;
            current = null;
            hold = null;
            lockUntil = 0f;
        }

        void OnDisable()
        {
            if (diver != null) diver.Kicked -= OnKick;
            StopBreath();
        }

        void OnKick() => PlayOnce("kick", 0.4f);

        /// <summary>Plays a one-off clip; the motion clips resume after 'seconds'.</summary>
        public void PlayOnce(string state, float seconds)
        {
            hold = null;
            current = null;
            Play(state, 0.05f);
            lockUntil = Time.time + seconds;
        }

        /// <summary>Holds a clip (faint, board, cheer) until Release.</summary>
        public void Hold(string state)
        {
            hold = state;
            current = null;
            Play(state, 0.1f);
        }

        public void Release()
        {
            hold = null;
            lockUntil = 0f;
        }

        void Play(string state, float fade)
        {
            if (anim == null || anim.runtimeAnimatorController == null || current == state) return;
            current = state;
            anim.CrossFadeInFixedTime(state, fade);
        }

        void Update()
        {
            if (diver == null || diver.Body == null) return;
            UpdateBreath();
            if (hold != null || Time.time < lockUntil) return;
            float speed = diver.Body.linearVelocity.magnitude;
            if (diver.AtSurface && speed < 1.2f) Play("surface_breathe", 0.2f);
            else if (speed > swimThreshold) Play("swim", 0.15f);
            else Play("idle_float", 0.25f);
        }

        void UpdateBreath()
        {
            bool under = diver.isActiveAndEnabled && !diver.AtSurface && hold != "faint";
            if (under && breath == null)
            {
                var mouth = router != null ? router.Locator("mouth") : transform;
                breath = VfxService.Spawn("vfx_breath_bubbles", mouth.position, mouth);
            }
            else if (!under && breath != null) StopBreath();
        }

        void StopBreath()
        {
            if (breath != null) VfxService.Stop(breath);
            breath = null;
        }
    }
}
