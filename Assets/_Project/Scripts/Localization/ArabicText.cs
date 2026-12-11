using TMPro;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// Sits on every TextMeshPro text. Whatever string the text gets, TMP passes it through PreprocessText before
    /// drawing: text with Arabic letters is shaped (ArabicShaper) and ordered (ArabicBidi). A text that holds Arabic
    /// is laid out right to left (TMP isRightToLeftText), its start alignment flips (left becomes right) and it is
    /// drawn with the Arabic font of the UI skin (P7 Readex Pro AD; the bold face for bold text, and no faux italic),
    /// as P7 asks; text without Arabic keeps its own direction and alignment. While the game is in Arabic every text
    /// uses the Arabic font (it has Latin letters and digits too), so a string set late in a frame never shows the
    /// English font's empty boxes; in English only texts holding Arabic switch. The check runs in LateUpdate after
    /// every other script (the HUD sets its texts in LateUpdate), before the canvas rebuilds, and on a language change.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10000)]
    [RequireComponent(typeof(TMP_Text))]
    public class ArabicText : MonoBehaviour, ITextPreprocessor
    {
        [Tooltip("A title: drawn with the Arabic title font (P7 Amiri Bold) in Arabic")]
        public bool title;

        TMP_Text tmp;
        string seen;
        bool rtl, arabicFont, haveBase;
        TextAlignmentOptions baseAlign;
        TMP_FontAsset baseFont;
        Material baseMaterial;
        FontStyles baseStyle;

        public static void AddTo(TMP_Text t)
        {
            if (t != null && t.GetComponent<ArabicText>() == null) t.gameObject.AddComponent<ArabicText>();
        }

        /// <summary>Marks a text as a title (P7: Amiri Bold in Arabic).</summary>
        public static void MarkTitle(TMP_Text t)
        {
            if (t == null) return;
            AddTo(t);
            var a = t.GetComponent<ArabicText>();
            a.title = true;
            if (a.isActiveAndEnabled) a.Restyle();
        }

        void Awake() => Hook();

        void OnEnable()
        {
            Hook();
            Loc.Changed += Restyle;
            Restyle();
        }

        void OnDisable() => Loc.Changed -= Restyle;

        void Restyle()
        {
            seen = null;
            Check(true);
        }

        void LateUpdate() => Check();

        void Hook()
        {
            if (tmp == null) tmp = GetComponent<TMP_Text>();
            if (tmp != null) tmp.textPreprocessor = this;
        }

        void Check(bool force = false)
        {
            if (tmp == null) return;
            var s = tmp.text;
            if (ReferenceEquals(s, seen) && !force) return;
            seen = s;
            if (!haveBase)
            {
                baseAlign = tmp.alignment; baseFont = tmp.font; baseMaterial = tmp.fontSharedMaterial; baseStyle = tmp.fontStyle;
                haveBase = true;
                force = true;
            }
            bool wantRtl = ArabicShaper.HasArabic(s);
            bool bold = (baseStyle & FontStyles.Bold) != 0;
            var arabic = wantRtl || Loc.UseArabic ? Loc.ArabicFont(bold, title) : null;
            bool wantFont = arabic != null;
            if (wantRtl == rtl && wantFont == arabicFont && !force) return;
            rtl = wantRtl;
            arabicFont = wantFont;
            tmp.isRightToLeftText = wantRtl;
            tmp.alignment = wantRtl ? MirrorAlignment(baseAlign) : baseAlign;
            var target = wantFont ? arabic : baseFont;
            if (target != null && tmp.font != target)
            {
                // an outline set on the text (world popups) lives in its material instance: carry it to the new font
                var m = tmp.fontSharedMaterial;
                bool outline = m != null && m.HasProperty(ShaderUtilities.ID_OutlineWidth) && m.GetFloat(ShaderUtilities.ID_OutlineWidth) > 0f;
                float ow = outline ? m.GetFloat(ShaderUtilities.ID_OutlineWidth) : 0f;
                Color oc = outline && m.HasProperty(ShaderUtilities.ID_OutlineColor) ? m.GetColor(ShaderUtilities.ID_OutlineColor) : Color.black;
                tmp.font = target;
                if (!wantFont && baseMaterial != null) tmp.fontSharedMaterial = baseMaterial;
                if (outline) { tmp.outlineWidth = ow; tmp.outlineColor = oc; }
            }
            tmp.fontStyle = wantFont ? baseStyle & ~(FontStyles.Bold | FontStyles.Italic | FontStyles.UpperCase | FontStyles.SmallCaps) : baseStyle;
        }

        public string PreprocessText(string text)
        {
            if (!ArabicShaper.HasArabic(text)) return text;
            string shaped = ArabicShaper.Shape(text);
            return tmp != null && tmp.isRightToLeftText ? ArabicBidi.ForRtlLayout(shaped) : ArabicBidi.Visual(shaped, false);
        }

        /// <summary>Left and right swap; centre, justified and the vertical part stay.</summary>
        public static TextAlignmentOptions MirrorAlignment(TextAlignmentOptions a)
        {
            int v = (int)a;
            int h = v & 0xFF, rest = v & ~0xFF;
            if (h == (int)HorizontalAlignmentOptions.Left) h = (int)HorizontalAlignmentOptions.Right;
            else if (h == (int)HorizontalAlignmentOptions.Right) h = (int)HorizontalAlignmentOptions.Left;
            return (TextAlignmentOptions)(rest | h);
        }
    }
}
