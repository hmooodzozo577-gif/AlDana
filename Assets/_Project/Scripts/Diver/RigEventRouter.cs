using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// Receives the AnimationEvents of rig clips (B3): "sfx:&lt;cue&gt;", "vfx:&lt;effect&gt;@&lt;locator&gt;" and "bubbles:&lt;count&gt;".
    /// Locators are child transforms named loc_&lt;name&gt;; bubbles come out of loc_mouth.
    /// </summary>
    public class RigEventRouter : MonoBehaviour
    {
        [Tooltip("Sound cues are skipped while this is false (for example on the menu diver).")]
        public bool playSounds = true;

        public void OnRigEvent(string payload)
        {
            if (string.IsNullOrEmpty(payload)) return;
            int c = payload.IndexOf(':');
            string kind = c < 0 ? payload : payload.Substring(0, c);
            string arg = c < 0 ? "" : payload.Substring(c + 1);
            switch (kind)
            {
                case "sfx":
                    if (playSounds) AudioManager.Instance?.Play(arg);
                    break;
                case "vfx":
                {
                    int at = arg.IndexOf('@');
                    string effect = at < 0 ? arg : arg.Substring(0, at);
                    var loc = Locator(at < 0 ? "" : arg.Substring(at + 1));
                    var ps = VfxService.Spawn(effect, loc.position, loc);
                    // the specs' angles are for a right-facing rig: turn the effect round for a left-facing one
                    if (ps != null) ps.transform.rotation = transform.lossyScale.x < 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
                    break;
                }
                case "bubbles":
                {
                    if (transform.position.y > -0.3f) break; // no breath bubbles with the head above water
                    int.TryParse(arg, out int count);
                    var mouth = Locator("mouth");
                    VfxService.Bubbles(mouth.position, Mathf.Max(1, count));
                    break;
                }
            }
        }

        public Transform Locator(string name)
        {
            if (string.IsNullOrEmpty(name)) return transform;
            var t = FindDeep(transform, "loc_" + name);
            return t != null ? t : transform;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = FindDeep(root.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
