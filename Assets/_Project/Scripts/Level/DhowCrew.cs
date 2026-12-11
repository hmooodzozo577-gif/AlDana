using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// The P2 crew on the dhow deck (P3 locators): idle by default, the saib (rope man) pulls while the diver is hauled
    /// up, and everyone cheers on the Victory sail-home.
    /// </summary>
    public class DhowCrew : MonoBehaviour
    {
        public SpriteRenderer captain, tawwash, saib;
        public Sprite captainIdle, tawwashIdle, saibIdle, captainCheer, tawwashCheer, saibCheer, saibPull;

        public enum Pose { Idle, Pull, Cheer }
        public Pose Current { get; private set; }

        public void Set(Pose pose)
        {
            Current = pose;
            Swap(captain, pose == Pose.Cheer ? captainCheer : null, captainIdle);
            Swap(tawwash, pose == Pose.Cheer ? tawwashCheer : null, tawwashIdle);
            Swap(saib, pose == Pose.Cheer ? saibCheer : pose == Pose.Pull ? saibPull : null, saibIdle);
        }

        static void Swap(SpriteRenderer r, Sprite want, Sprite idle)
        {
            if (r == null) return;
            r.sprite = want != null ? want : idle;
        }
    }
}
