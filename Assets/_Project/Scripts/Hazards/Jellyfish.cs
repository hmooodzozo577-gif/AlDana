using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// A jellyfish (D10): bobs and drifts from its spec, tentacles swayed in code. A touch removes a fraction of max breath,
    /// knocks the diver back and gives a short invulnerability.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Jellyfish : MonoBehaviour
    {
        public Transform bell;
        public List<Transform> tentacles = new List<Transform>();
        [Tooltip("Horizontal drift range from the map meta (driftX); NaN or negative uses the spec value.")]
        public float driftOverride = -1f;
        public Vector2 home;

        Rigidbody2D body;
        JellyfishSpecData spec;
        float t0;

        public JellyfishSpecData Spec => spec;

        void Awake()
        {
            spec = Bootstrap.Db.jellyfish.spec;
            body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            if (home == Vector2.zero) home = transform.position;
            t0 = Random.Range(0f, 10f);
        }

        float Drift => driftOverride >= 0f ? driftOverride : spec.driftRange;

        /// <summary>Position at time t: a sine bob and a ping-pong drift at driftSpeed.</summary>
        public Vector2 PositionAt(float t)
        {
            float bob = spec.bobAmplitude * Mathf.Sin(2f * Mathf.PI * t / Mathf.Max(0.01f, spec.bobPeriod));
            float range = Drift;
            float dx = 0f;
            if (range > 0f && spec.driftSpeed > 0f)
                dx = Mathf.PingPong(t * spec.driftSpeed + range, 2f * range) - range;
            return home + new Vector2(dx, bob);
        }

        /// <summary>Where the jellyfish will be in <paramref name="ahead"/> seconds (QA forecast).</summary>
        public Vector2 PredictPosition(float ahead) => PositionAt(Time.time + t0 + ahead);

        void FixedUpdate() => body.MovePosition(PositionAt(Time.time + t0));

        void Update()
        {
            float t = Time.time + t0;
            for (int i = 0; i < tentacles.Count; i++)
            {
                if (tentacles[i] == null) continue;
                float a = spec.tentacleSwayDeg * Mathf.Sin(2f * Mathf.PI * spec.tentacleHz * t + i * 0.9f);
                tentacles[i].localRotation = Quaternion.Euler(0f, 0f, a);
            }
            if (bell != null)
            {
                float p = 1f + spec.bellPulse * Mathf.Sin(2f * Mathf.PI * t / Mathf.Max(0.01f, spec.bobPeriod) * 2f);
                bell.localScale = new Vector3(p, 2f - p, 1f);
            }
        }

        void OnTriggerEnter2D(Collider2D other) => Touch(other);
        void OnTriggerStay2D(Collider2D other) => Touch(other);

        void Touch(Collider2D other)
        {
            var gm = GameModeController.Instance;
            if (gm == null || gm.Mode != GameMode.Dive) return;
            var diver = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<DiverController>() : null;
            if (diver == null || diver.Invulnerable) return;
            Sting(gm, diver);
        }

        public void Sting(GameModeController gm, DiverController diver)
        {
            gm.Run.Breath.Sting(spec.stingFraction);
            Vector2 away = (Vector2)diver.transform.position - (Vector2)transform.position;
            diver.Knockback(away, spec.knockback);
            diver.SetInvulnerable(spec.invulnerability);
            gm.Feedback.Sfx(string.IsNullOrEmpty(spec.sfxSting) ? "sfx_hazard_jellyfish_sting" : spec.sfxSting);
            VfxService.Spawn("vfx_sting", diver.transform.position);
            if (diver.animator != null) diver.animator.PlayOnce("sting", 0.4f);
            gm.Feedback.Popup(diver.transform.position + Vector3.up * 0.9f, Loc.T("popup.sting"), Palette.Jelly);
            gm.Log("sting", $"{transform.position.x:F1},{transform.position.y:F1}");
        }
    }
}
