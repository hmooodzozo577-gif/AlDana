using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// The diver (7.3): a Rigidbody2D with gravity 0 that steers its velocity toward input × swim speed,
    /// the water surface as a ceiling, the Kick, facing and tilt, knockback and invulnerability with a flash.
    /// Breath is ticked by the GameModeController; this class spends it for the Kick.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class DiverController : MonoBehaviour
    {
        [Tooltip("Child that holds the art; it is flipped and tilted, the body is not.")]
        public Transform visual;
        [Tooltip("Where carried Al-Dana hangs (loc_basket).")]
        public Transform carryPoint;
        [Tooltip("Plays the P2 rig clips; null with the placeholder art.")]
        public DiverAnimator animator;

        public Rigidbody2D Body { get; private set; }
        public IDiverInput Input { get; set; } = new PlayerDiverInput();
        public bool ControlEnabled { get; set; }
        public RunState Run { get; set; }

        public int Facing { get; private set; } = 1;
        public bool Kicking => Time.time < kickUntil;
        public float KickCooldown01 => cooldown <= 0f ? 0f : Mathf.Clamp01((cooldownUntil - Time.time) / cooldown);
        public bool Invulnerable => Time.time < invulnerableUntil;
        public float InvulnerableRemaining => Mathf.Max(0f, invulnerableUntil - Time.time);
        public bool KnockedBack => Time.time < knockUntil;

        /// <summary>At the surface: the body centre within the surface band of y = 0 (D4).</summary>
        public bool AtSurface => transform.position.y >= -Bal.breath.surfaceBand;

        public event Action Kicked;

        BalanceData Bal => Run != null ? Run.B : Bootstrap.Db.Balance;
        float SpeedBase => Run != null ? Run.SwimSpeed : Bal.movement.swimSpeed;

        float kickUntil, cooldownUntil, cooldown, invulnerableUntil, knockUntil;
        Vector2 kickDir = Vector2.right, knockVelocity;
        bool kickRequested;
        readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
        float tilt;

        void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            Body.gravityScale = 0f;
            Body.interpolation = RigidbodyInterpolation2D.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            Body.constraints = RigidbodyConstraints2D.FreezeRotation;
            if (visual == null) visual = transform;
            visual.GetComponentsInChildren(true, renderers);
        }

        void Update()
        {
            if (ControlEnabled && Input != null && Input.KickPressed()) kickRequested = true;
            UpdateVisual();
        }

        void FixedUpdate()
        {
            var b = Bal;
            float dt = Time.fixedDeltaTime;
            Vector2 v = Body.linearVelocity;

            if (KnockedBack)
            {
                v = knockVelocity;
                Body.linearDamping = 0f;
            }
            else
            {
                if (knockUntil > 0f)
                {
                    // the knockback covers its distance and stops; no glide afterwards
                    knockUntil = 0f;
                    v = Vector2.zero;
                }
                Vector2 move = ControlEnabled && Input != null ? Input.Move : Vector2.zero;
                if (move.sqrMagnitude > 0.0025f) kickDir = move.normalized;
                else if (!Kicking) kickDir = new Vector2(Facing, 0f);

                if (kickRequested)
                {
                    kickRequested = false;
                    TryKick(b);
                }

                float speed = SpeedBase;
                if (Kicking)
                {
                    // the Kick drives the diver at kick speed in its direction, whatever the stick does
                    Vector2 dir = move.sqrMagnitude > 0.0025f ? move.normalized : kickDir;
                    v = dir * speed * b.kick.speedMultiplier;
                    Body.linearDamping = 0f;
                }
                else if (move.sqrMagnitude > 0.0025f)
                {
                    v = Vector2.MoveTowards(v, move * speed, b.movement.acceleration * dt);
                    Body.linearDamping = 0f;
                }
                else
                {
                    Body.linearDamping = b.movement.linearDamping;
                }
            }

            // the water surface is a ceiling: the diver floats with the head out and cannot leave the water
            Vector2 p = Body.position;
            if (p.y >= 0f && v.y > 0f) v.y = 0f;
            if (p.y > 0f) Body.position = new Vector2(p.x, 0f);
            Body.linearVelocity = v;
        }

        void TryKick(BalanceData b)
        {
            if (Time.time < cooldownUntil) return;
            if (Run != null && !Run.Breath.TrySpend(b.kick.breathCost)) return; // ignored when breath is below its cost
            kickUntil = Time.time + b.kick.duration;
            cooldown = b.kick.cooldown;
            cooldownUntil = Time.time + cooldown;
            Kicked?.Invoke();
        }

        /// <summary>Pushes the diver a given distance away (jellyfish sting) over a short time; input is ignored meanwhile.</summary>
        public void Knockback(Vector2 direction, float distance, float seconds = 0.25f)
        {
            if (direction.sqrMagnitude < 0.0001f) direction = new Vector2(-Facing, 0f);
            knockVelocity = direction.normalized * (distance / seconds);
            knockUntil = Time.time + seconds;
            kickUntil = 0f;
        }

        public void SetInvulnerable(float seconds) => invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + seconds);

        /// <summary>Puts the diver at a position at rest (start, boat exit, tests).</summary>
        public void Teleport(Vector2 position)
        {
            Body.position = position;
            transform.position = position;
            Body.linearVelocity = Vector2.zero;
            kickUntil = knockUntil = 0f;
            kickRequested = false;
            tilt = 0f;
            UpdateVisual();
        }

        public void ResetKick()
        {
            kickUntil = cooldownUntil = 0f;
            kickRequested = false;
        }

        void UpdateVisual()
        {
            if (Body == null) return;
            Vector2 v = Body.linearVelocity;
            if (Mathf.Abs(v.x) > 0.15f) Facing = v.x > 0f ? 1 : -1;
            float maxTilt = Bal.movement.maxTiltDeg;
            float speed01 = Mathf.Clamp01(v.magnitude / Mathf.Max(0.01f, SpeedBase));
            float target = v.sqrMagnitude > 0.04f ? Mathf.Atan2(v.y, Mathf.Abs(v.x)) * Mathf.Rad2Deg * speed01 : 0f;
            if (AtSurface && v.y >= -0.05f) target = Mathf.Min(target, 0f);
            target = Mathf.Clamp(target, -maxTilt, maxTilt);
            tilt = Mathf.MoveTowards(tilt, target, 240f * Time.deltaTime);
            if (visual != transform)
            {
                visual.localScale = new Vector3(Facing, 1f, 1f);
                visual.localRotation = Quaternion.Euler(0f, 0f, Facing * tilt);
            }
            // flash the rig during invulnerability
            bool show = !Invulnerable || Mathf.Repeat(Time.time, 0.16f) < 0.1f;
            foreach (var r in renderers)
                if (r != null)
                {
                    var c = r.color;
                    c.a = show ? 1f : 0.35f;
                    r.color = c;
                }
        }

        public float Tilt => tilt;
    }
}
