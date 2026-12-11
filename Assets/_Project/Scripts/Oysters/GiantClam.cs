using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// The giant clam with Al-Dana (D12): on touch it opens and Al-Dana attaches to the diver with its glow.
    /// On a faint Al-Dana returns here and the clam closes.
    /// </summary>
    public class GiantClam : MonoBehaviour
    {
        public SpriteRenderer art;
        public Sprite closed, open, openEmpty;
        [Tooltip("Al-Dana with its glow; it moves to the diver when taken.")]
        public Transform dana;
        public Vector3 danaRestLocal = new Vector3(0f, 0.34f, 0f);

        public bool HasDana { get; private set; } = true;

        ParticleSystem glow; // vfx_dana_glow: on the clam while Al-Dana is inside, on the pearl while it is carried

        void Awake()
        {
            if (art != null && closed != null) art.sprite = closed;
            if (dana != null) dana.gameObject.SetActive(false);
        }

        void Start()
        {
            glow = VfxService.Spawn("vfx_dana_glow", transform.position + danaRestLocal, transform);
        }

        void MoveGlow(Transform to, Vector3 local)
        {
            if (glow == null || to == null) return;
            glow.transform.SetParent(to, false);
            glow.transform.localPosition = local;
        }

        void OnTriggerEnter2D(Collider2D other) => Touch(other);
        void OnTriggerStay2D(Collider2D other) => Touch(other);

        void Touch(Collider2D other)
        {
            var gm = GameModeController.Instance;
            if (gm == null || gm.Mode != GameMode.Dive || !HasDana) return;
            var diver = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<DiverController>() : null;
            if (diver == null) return;
            Take(gm, diver);
        }

        public void Take(GameModeController gm, DiverController diver)
        {
            if (!HasDana) return;
            HasDana = false;
            gm.Run.CarryingDana = true;
            if (art != null && openEmpty != null) art.sprite = openEmpty;
            if (dana != null)
            {
                dana.gameObject.SetActive(true);
                dana.SetParent(diver.carryPoint != null ? diver.carryPoint : diver.transform, false);
                dana.localPosition = Vector3.zero;
            }
            VfxService.Spawn("vfx_dana_rays", transform.position + danaRestLocal);
            MoveGlow(dana, Vector3.zero);
            gm.Feedback.Sfx("sfx_world_clam_open");
            gm.Feedback.Sfx("sfx_world_dana_shimmer");
            gm.Feedback.Popup(transform.position + Vector3.up * 1.2f, Loc.T("popup.al_dana"), Palette.DanaGlow);
            gm.OnDanaTaken();
        }

        /// <summary>A faint: Al-Dana goes back to its clam (D5).</summary>
        public void ReturnDana()
        {
            HasDana = true;
            if (art != null && closed != null) art.sprite = closed;
            MoveGlow(transform, danaRestLocal);
            if (glow != null && !glow.isPlaying) glow.Play(true);
            if (dana != null)
            {
                dana.SetParent(transform, false);
                dana.localPosition = danaRestLocal;
                dana.gameObject.SetActive(false);
            }
        }
    }
}
