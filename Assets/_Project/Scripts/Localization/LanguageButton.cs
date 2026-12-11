using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlDana
{
    /// <summary>
    /// Language switch (P7 section 6), saved at once. Three uses:
    /// on the main menu (showOther) it shows the language it switches to, in that language's own name;
    /// in Settings each segment (segment) names one language, is gold while that language is chosen and picks it.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class LanguageButton : MonoBehaviour
    {
        public bool showOther;
        public bool segment;
        public Language language;
        public Sprite chosenSprite, chosenHover, otherSprite, otherHover;

        Button button;
        TMP_Text label;
        Image image;
        Color labelColor;

        void Awake()
        {
            button = GetComponent<Button>();
            image = GetComponent<Image>();
            label = GetComponentInChildren<TMP_Text>(true);
            if (label != null) labelColor = label.color;
            button.onClick.AddListener(Click);
        }

        void OnEnable()
        {
            Loc.Changed += Refresh;
            Refresh();
        }

        void OnDisable() => Loc.Changed -= Refresh;

        void Click()
        {
            ShellScene.UiSound("sfx_ui_confirm");
            var next = segment ? language : Loc.Current == Language.Arabic ? Language.English : Language.Arabic;
            if (next != Loc.Current) Loc.SetLanguage(next);
        }

        void Refresh()
        {
            if (label == null) return;
            Language shown = segment ? language : showOther ? (Loc.Current == Language.Arabic ? Language.English : Language.Arabic) : Loc.Current;
            label.text = Loc.LanguageName(shown);
            if (!segment) return;
            bool chosen = Loc.Current == language;
            if (image != null && chosenSprite != null && otherSprite != null)
            {
                image.sprite = chosen ? chosenSprite : otherSprite;
                var st = button.spriteState;
                st.highlightedSprite = st.selectedSprite = chosen ? chosenHover : otherHover;
                button.spriteState = st;
            }
            label.color = chosen ? Palette.Ink : labelColor;
        }
    }
}
