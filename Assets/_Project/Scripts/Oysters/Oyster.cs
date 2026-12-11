using UnityEngine;

namespace AlDana
{
    public enum OysterState { Closed, Opening, Open }

    /// <summary>
    /// An oyster on the seabed (D6): touching a closed oyster opens it in openTime and rolls the loot table of its zone.
    /// A full basket keeps it closed. It closes again regrowTime seconds after opening.
    /// </summary>
    public class Oyster : MonoBehaviour
    {
        public SpriteRenderer art;
        public Sprite closed, openEmpty, openPearl;

        public OysterState State { get; private set; } = OysterState.Closed;
        public Zone Zone { get; private set; }
        public PearlType LastRoll { get; private set; }
        public float OpenedAt { get; private set; } = -999f;

        float stateUntil, fullMessageAt = -999f;

        void Awake()
        {
            var b = Bootstrap.Db.Balance;
            // the zone of the tile the oyster sits in (its origin is the ground contact, so look a little above it)
            Zone = b.zones.ZoneAtY(transform.position.y + 0.25f);
            SetSprite(closed);
        }

        void OnTriggerEnter2D(Collider2D other) => Touch(other);
        void OnTriggerStay2D(Collider2D other) { if (State == OysterState.Closed && Time.time - fullMessageAt > 2f) Touch(other); }

        void Touch(Collider2D other)
        {
            var gm = GameModeController.Instance;
            if (gm == null || gm.Mode != GameMode.Dive || State != OysterState.Closed) return;
            if (other.attachedRigidbody == null || other.attachedRigidbody.GetComponent<DiverController>() == null) return;
            TryOpen(gm);
        }

        /// <summary>Opens the oyster if the basket has room. Public for tests and the autopilot.</summary>
        public bool TryOpen(GameModeController gm)
        {
            if (State != OysterState.Closed) return false;
            var run = gm.Run;
            if (run.Basket.IsFull)
            {
                if (Time.time - fullMessageAt > 2f)
                {
                    fullMessageAt = Time.time;
                    gm.Feedback.Popup(transform.position + Vector3.up * 0.8f, Loc.T("popup.basket_full"), Palette.Danger);
                    gm.Feedback.Sfx("sfx_world_basket_full");
                    gm.Tips.Fire("basketFull");
                }
                return false;
            }
            var b = run.B;
            LastRoll = run.OpenOyster(Zone);
            OpenedAt = Time.time;
            State = OysterState.Opening;
            stateUntil = Time.time + b.oysters.openTime;
            gm.Feedback.Sfx("sfx_world_oyster_open");
            VfxService.Spawn("vfx_oyster_open", transform.position);
            gm.OnOysterOpened(this, LastRoll);
            return true;
        }

        void Update()
        {
            var b = Bootstrap.Db.Balance;
            if (State == OysterState.Opening)
            {
                float k = 1f - Mathf.Clamp01((stateUntil - Time.time) / Mathf.Max(0.01f, b.oysters.openTime));
                if (art != null) art.transform.localScale = new Vector3(1f, Mathf.Lerp(0.85f, 1f, k), 1f);
                if (Time.time >= stateUntil)
                {
                    State = OysterState.Open;
                    SetSprite(LastRoll == PearlType.None ? openEmpty : openPearl);
                    if (art != null) art.transform.localScale = Vector3.one;
                }
            }
            else if (State == OysterState.Open && Time.time >= OpenedAt + b.oysters.regrowTime)
            {
                State = OysterState.Closed;
                SetSprite(closed);
            }
        }

        void SetSprite(Sprite s)
        {
            if (art != null && s != null) art.sprite = s;
        }
    }
}
