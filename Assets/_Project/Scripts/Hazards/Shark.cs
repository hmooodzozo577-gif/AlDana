using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    public enum SharkState { Patrol, Warning, Chase, Return }

    /// <summary>
    /// The shark (D10): Patrol → Warning → Chase → Return with a chase cooldown. It never leaves the Deep
    /// (it turns back at the top of the Deep), ignores an invulnerable diver, and its bite makes the diver faint.
    /// Tail and jaw are animated in code from the spec's procedural values.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Shark : MonoBehaviour
    {
        public Transform visual, tail, jaw, warningMark;
        [Tooltip("-1 when the jaw sits in a mirrored rig, so 'open' still turns it downward")] public float jawSign = 1f;
        [Tooltip("loc_mouth of the P2 rig: the warning pulses and the bite come from here")] public Transform mouth;
        public List<Vector2> waypoints = new List<Vector2>();

        public SharkState State { get; private set; } = SharkState.Patrol;
        public float CooldownRemaining => Mathf.Max(0f, cooldownUntil - Time.time);
        public bool CanNotice => Time.time >= cooldownUntil;
        /// <summary>The waypoint the patrol is heading for (QA forecast).</summary>
        public int NextWaypoint => wp;
        public float DeepTopY { get; private set; }
        public float HalfHeight = 0.45f;

        Rigidbody2D body;
        SharkSpecData spec;
        int wp;
        float stateUntil, chaseStarted, cooldownUntil;
        int facing = 1;
        Vector2 pos;

        public SharkSpecData Spec => spec;

        void Awake()
        {
            spec = Bootstrap.Db.shark.spec;
            body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            DeepTopY = Bootstrap.Db.Balance.zones.TopY(Zone.Deep);
            pos = transform.position;
            if (warningMark != null) warningMark.gameObject.SetActive(false);
        }

        DiverController Diver => GameModeController.Instance != null ? GameModeController.Instance.Diver : null;
        bool Hunting => GameModeController.Instance != null && GameModeController.Instance.Mode == GameMode.Dive;

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            var diver = Diver;
            Vector2 dp = diver != null ? (Vector2)diver.transform.position : pos;
            bool diverValid = diver != null && Hunting && !diver.Invulnerable;

            switch (State)
            {
                case SharkState.Patrol:
                    if (waypoints.Count > 0)
                    {
                        Vector2 target = waypoints[wp];
                        Step(target, spec.patrolSpeed, dt);
                        if (Vector2.Distance(pos, target) < 0.1f) wp = (wp + 1) % waypoints.Count;
                    }
                    if (diverValid && CanNotice && Vector2.Distance(pos, dp) <= spec.noticeRadius) Enter(SharkState.Warning);
                    break;
                case SharkState.Warning:
                    Face(dp.x - pos.x);
                    if (!diverValid) Enter(SharkState.Return);
                    else if (Time.time >= stateUntil) Enter(SharkState.Chase);
                    break;
                case SharkState.Chase:
                    if (!diverValid || Time.time - chaseStarted >= spec.chaseMax) Enter(SharkState.Return);
                    else Step(dp, spec.chaseSpeed, dt);
                    break;
                case SharkState.Return:
                    Vector2 back = NearestWaypoint();
                    Step(back, spec.patrolSpeed, dt);
                    if (Vector2.Distance(pos, back) < 0.15f) Enter(SharkState.Patrol);
                    break;
            }
            body.MovePosition(pos);
        }

        void Step(Vector2 target, float speed, float dt)
        {
            Vector2 next = Vector2.MoveTowards(pos, target, speed * dt);
            // never leave the Deep: the body stays below the top of the Deep
            next.y = Mathf.Min(next.y, DeepTopY - HalfHeight);
            Face(next.x - pos.x);
            pos = next;
        }

        void Face(float dx)
        {
            if (Mathf.Abs(dx) > 0.001f) facing = dx > 0f ? 1 : -1;
        }

        Vector2 NearestWaypoint()
        {
            if (waypoints.Count == 0) return pos;
            int best = 0;
            for (int i = 1; i < waypoints.Count; i++)
                if (Vector2.Distance(pos, waypoints[i]) < Vector2.Distance(pos, waypoints[best])) best = i;
            wp = best;
            return waypoints[best];
        }

        void Enter(SharkState s)
        {
            var gm = GameModeController.Instance;
            if (State == SharkState.Chase && s != SharkState.Chase)
            {
                cooldownUntil = Time.time + spec.cooldown;
                gm?.Feedback.StopLoop(this, spec.sfxChase);
                gm?.SetSharkChasing(false);
            }
            State = s;
            if (warningMark != null) warningMark.gameObject.SetActive(s == SharkState.Warning);
            if (s == SharkState.Warning)
            {
                stateUntil = Time.time + spec.warning;
                gm?.Feedback.Sfx(spec.sfxWarning);
                VfxService.Spawn("vfx_shark_warning", mouth != null ? mouth.position : transform.position, mouth);
                gm?.Log("shark_warning");
            }
            else if (s == SharkState.Chase)
            {
                chaseStarted = Time.time;
                gm?.Feedback.StartLoop(this, spec.sfxChase);
                gm?.SetSharkChasing(true);
                gm?.Log("shark_chase");
            }
            else if (s == SharkState.Return && waypoints.Count == 0) State = SharkState.Patrol;
        }

        void Update()
        {
            float hz = State == SharkState.Chase ? spec.tailHzChase : spec.tailHzPatrol;
            if (tail != null) tail.localRotation = Quaternion.Euler(0f, 0f, spec.tailWagDeg * Mathf.Sin(2f * Mathf.PI * hz * Time.time));
            if (jaw != null) jaw.localRotation = Quaternion.Euler(0f, 0f, State == SharkState.Chase ? -jawSign * spec.jawOpenDeg * (0.5f + 0.5f * Mathf.Sin(Time.time * 8f)) : 0f);
            if (visual != null) visual.localScale = new Vector3(facing, 1f, 1f);
        }

        void OnTriggerEnter2D(Collider2D other) => Touch(other);
        void OnTriggerStay2D(Collider2D other) => Touch(other);

        void Touch(Collider2D other)
        {
            var gm = GameModeController.Instance;
            if (gm == null || gm.Mode != GameMode.Dive) return;
            var diver = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<DiverController>() : null;
            if (diver == null || diver.Invulnerable) return;
            Bite(gm);
        }

        public void Bite(GameModeController gm)
        {
            gm.Feedback.Sfx(spec.sfxBite);
            gm.Feedback.Shake(0.35f, 0.4f);
            gm.Log("shark_bite");
            if (State == SharkState.Chase || State == SharkState.Warning) Enter(SharkState.Return);
            else cooldownUntil = Time.time + spec.cooldown;
            gm.Faint("bite");
        }

        /// <summary>Puts the shark at a position (tests).</summary>
        public void Place(Vector2 p)
        {
            pos = p;
            body.position = p;
            transform.position = p;
        }

        public void ForceState(SharkState s) => Enter(s);
    }
}
