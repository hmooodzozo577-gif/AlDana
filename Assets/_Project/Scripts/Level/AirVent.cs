using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    /// <summary>An air vent (D11): when active, a touch restores a fraction of max breath; then it rests and its bubbles stop.</summary>
    public class AirVent : MonoBehaviour
    {
        public SpriteRenderer art;
        public Sprite active, resting;
        [Tooltip("Bubble sprites that rise in a column while the vent is active (placeholder for vfx_vent_column).")]
        public List<Transform> bubbles = new List<Transform>();
        public float columnHeight = 3f;
        [Tooltip("The bubbling loop plays while the diver is this close to an active vent (units).")]
        public float hearRadius = 5f;

        public bool Active => Time.time >= restUntil;
        public float RestRemaining => Mathf.Max(0f, restUntil - Time.time);

        float restUntil = -1f;
        bool shownActive = true;
        float[] phase;
        ParticleSystem column;
        bool hearing;

        void Awake()
        {
            phase = new float[bubbles.Count];
            for (int i = 0; i < phase.Length; i++) phase[i] = (float)i / Mathf.Max(1, phase.Length);
        }

        void Start()
        {
            // P4 vfx_vent_column replaces the placeholder bubble sprites when the VFX library has it
            if (VfxService.Has("vfx_vent_column"))
            {
                column = VfxService.Spawn("vfx_vent_column", transform.position + Vector3.up * 0.3f, transform);
                foreach (var b in bubbles) if (b != null) b.gameObject.SetActive(false);
                bubbles.Clear();
            }
        }

        void OnDisable()
        {
            if (hearing) AudioManager.Instance?.StopLoop(this, "sfx_world_vent_bubbling");
            hearing = false;
        }

        void OnTriggerEnter2D(Collider2D other) => Touch(other);
        void OnTriggerStay2D(Collider2D other) => Touch(other);

        void Touch(Collider2D other)
        {
            var gm = GameModeController.Instance;
            if (gm == null || gm.Mode != GameMode.Dive || !Active) return;
            if (other.attachedRigidbody == null || other.attachedRigidbody.GetComponent<DiverController>() == null) return;
            Use(gm);
        }

        public void Use(GameModeController gm)
        {
            if (!Active) return;
            var v = gm.Run.B.vent;
            gm.Run.Breath.Restore(v.restoreFraction);
            restUntil = Time.time + v.rest;
            gm.Feedback.Sfx("sfx_world_vent_burst");
            VfxService.Spawn("vfx_vent_burst", transform.position + Vector3.up * 0.5f);
            gm.Feedback.Popup(transform.position + Vector3.up * 1.0f, Loc.T("popup.breath_restored"), Palette.Breath);
            gm.Log("vent", $"{transform.position.x:F1},{transform.position.y:F1}");
        }

        void Update()
        {
            bool a = Active;
            if (a != shownActive)
            {
                shownActive = a;
                if (art != null) art.sprite = a ? active : resting;
                if (column != null) { if (a) column.Play(true); else column.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
            }
            var gm = GameModeController.Instance;
            bool near = a && gm != null && gm.Mode == GameMode.Dive && gm.diver != null
                        && ((Vector2)(gm.diver.transform.position - transform.position)).sqrMagnitude < hearRadius * hearRadius;
            if (near != hearing)
            {
                hearing = near;
                if (near) AudioManager.Instance?.StartLoop(this, "sfx_world_vent_bubbling");
                else AudioManager.Instance?.StopLoop(this, "sfx_world_vent_bubbling");
            }
            for (int i = 0; i < bubbles.Count; i++)
            {
                var b = bubbles[i];
                if (b == null) continue;
                b.gameObject.SetActive(a);
                if (!a) continue;
                phase[i] = Mathf.Repeat(phase[i] + Time.deltaTime * 0.45f, 1f);
                float y = 0.35f + phase[i] * columnHeight;
                float x = Mathf.Sin((phase[i] * 6f + i) * 2.1f) * 0.12f;
                b.localPosition = new Vector3(x, y, 0f);
                float s = Mathf.Lerp(0.6f, 1.3f, phase[i]);
                b.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
