using TMPro;
using UnityEngine;

namespace AlDana
{
    /// <summary>Sprites and fonts used by the UI builders and by runtime popups. The P4 UI kit (Art/UI/Kit) when imported,
    /// programmer art otherwise; Kit(id) returns null for a missing kit sprite so callers keep their fallback.</summary>
    public class UISkin : ScriptableObject
    {
        public TMP_FontAsset displayFont;
        public TMP_FontAsset bodyFont;
        [Tooltip("P7 Readex Pro AD: Arabic text (it has the presentation forms the shaper produces)")]
        public TMP_FontAsset arabicFont;
        public TMP_FontAsset arabicFontBold;
        [Tooltip("P7: Amiri Bold for Arabic titles (Readex Pro AD is its fallback)")]
        public TMP_FontAsset arabicTitleFont;
        public Sprite panel;
        public Sprite button;
        public Sprite buttonPressed;
        public Sprite roundedBar;
        public Sprite circle;
        public Sprite logoLight;
        public Sprite logoDark;
        public Sprite keyArt;
        public Sprite[] icons = new Sprite[0];
        public Sprite[] glyphs = new Sprite[0];
        public Sprite[] storyCards = new Sprite[0];
        [Tooltip("P4 ui_kit.json nineSlice and fixed sprites (ui_panel_dialog, ui_button_primary_normal, ...)")]
        public Sprite[] kit = new Sprite[0];

        public Sprite Icon(string id) => Find(icons, "icon_" + id) ?? Find(icons, id);
        public Sprite Glyph(string id) => Find(glyphs, "glyph_" + id) ?? Find(glyphs, id);
        public Sprite Kit(string id) => Find(kit, id) ?? Find(kit, "ui_" + id);
        public Sprite Story(string id) => Find(storyCards, id);

        static Sprite Find(Sprite[] list, string name)
        {
            if (list == null) return null;
            foreach (var s in list)
                if (s != null && s.name == name) return s;
            return null;
        }
    }
}
