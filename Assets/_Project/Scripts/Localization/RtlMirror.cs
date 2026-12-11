using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// Mirrors the horizontal place of UI elements while Arabic is shown (P7 rtl_layout.json): each target's anchors,
    /// pivot and x position flip around its parent, so a label on the left moves to the right and a row of cards
    /// reverses. With allChildren the targets are this object's direct children. Flip targets are also drawn
    /// mirrored (scale x -1): only art without text, such as the main menu key art and its shade. The game world,
    /// the depth gauge, icons and glyphs never get this component.
    /// </summary>
    public class RtlMirror : MonoBehaviour
    {
        public bool allChildren;
        public RectTransform[] targets = new RectTransform[0];
        public RectTransform[] flip = new RectTransform[0];

        struct Saved { public RectTransform t; public Vector2 pos, pivot, min, max; public Vector3 scale; public bool flip; }

        List<Saved> saved;
        bool mirrored;

        /// <summary>Mirrors every direct child of rt in Arabic.</summary>
        public static RtlMirror Children(RectTransform rt)
        {
            var m = rt.gameObject.AddComponent<RtlMirror>();
            m.allChildren = true;
            return m;
        }

        void OnEnable()
        {
            Loc.Changed += Apply;
            Apply();
        }

        void OnDisable() => Loc.Changed -= Apply;

        void Remember()
        {
            if (saved != null) return;
            saved = new List<Saved>();
            var list = new List<RectTransform>(targets);
            if (allChildren) foreach (Transform c in transform) if (c is RectTransform r) list.Add(r);
            foreach (var t in list) Add(t, false);
            foreach (var t in flip) Add(t, true);
        }

        void Add(RectTransform t, bool isFlip)
        {
            if (t == null) return;
            saved.Add(new Saved { t = t, pos = t.anchoredPosition, pivot = t.pivot, min = t.anchorMin, max = t.anchorMax, scale = t.localScale, flip = isFlip });
        }

        public void Apply()
        {
            Remember();
            bool want = Loc.UseArabic;
            if (want == mirrored) return;
            mirrored = want;
            foreach (var s in saved)
            {
                var t = s.t;
                if (t == null) continue;
                if (!want)
                {
                    t.anchorMin = s.min; t.anchorMax = s.max; t.pivot = s.pivot; t.anchoredPosition = s.pos; t.localScale = s.scale;
                    continue;
                }
                t.anchorMin = new Vector2(1f - s.max.x, s.min.y);
                t.anchorMax = new Vector2(1f - s.min.x, s.max.y);
                t.pivot = new Vector2(1f - s.pivot.x, s.pivot.y);
                t.anchoredPosition = new Vector2(-s.pos.x, s.pos.y);
                if (s.flip) t.localScale = new Vector3(-s.scale.x, s.scale.y, s.scale.z);
            }
        }
    }
}
