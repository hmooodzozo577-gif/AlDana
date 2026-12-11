using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// The P4 ambient particles that follow the camera: vfx_amb_plankton at every depth underwater and
    /// vfx_amb_motes (sunlit motes in the light rays) in the Shallows and the Middle only.
    /// </summary>
    public class AmbientVfx : MonoBehaviour
    {
        [Tooltip("The motes stop below this y (top of the Deep)")] public float motesBottomY = -25f;
        [Tooltip("Both stop when the camera centre is above this y")] public float underwaterTopY = -2f;

        ParticleSystem plankton, motes;
        bool planktonOn, motesOn;

        void Start()
        {
            plankton = VfxService.Spawn("vfx_amb_plankton", transform.position, transform);
            motes = VfxService.Spawn("vfx_amb_motes", transform.position, transform);
            Fix(plankton);
            Fix(motes);
            planktonOn = motesOn = true;
        }

        static void Fix(ParticleSystem ps)
        {
            if (ps == null) return;
            var p = ps.transform.localPosition;
            ps.transform.localPosition = new Vector3(p.x, p.y, 10f); // in front of the camera's near plane
        }

        void LateUpdate()
        {
            float y = transform.position.y;
            Set(plankton, ref planktonOn, y < underwaterTopY);
            Set(motes, ref motesOn, y < underwaterTopY && y > motesBottomY);
        }

        static void Set(ParticleSystem ps, ref bool on, bool want)
        {
            if (ps == null || on == want) return;
            on = want;
            if (want) ps.Play(true);
            else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
