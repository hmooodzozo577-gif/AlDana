using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AlDana
{
    /// <summary>Builds uGUI objects in code. Used by the editor scene builders and by runtime popups and toasts.</summary>
    public static class UIFactory
    {
        public static UISkin Skin;

        public static Canvas NewCanvas(string name, int order, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (parent != null) go.transform.SetParent(parent, false);
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            s.matchWidthOrHeight = 0.5f;
            return c;
        }

        public static EventSystem NewEventSystem(Transform parent = null)
        {
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            if (parent != null) go.transform.SetParent(parent, false);
            go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            return go.GetComponent<EventSystem>();
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(Transform parent, string name, float inset = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Image(Transform parent, string name, Color color, Sprite sprite = null, bool sliced = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            if (sprite != null && sliced) img.type = UnityEngine.UI.Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Adds an Image to an existing rect.</summary>
        public static Image Fill(RectTransform rt, Color color, Sprite sprite = null, bool sliced = true)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            if (sprite != null && sliced) img.type = UnityEngine.UI.Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        public static Sprite KitSprite(string id) => Skin != null && !string.IsNullOrEmpty(id) ? Skin.Kit(id) : null;

        /// <summary>A panel. With the P4 kit imported, an opaque panel (no colour, or alpha at least 0.5) uses the kit sprite
        /// 'kit' (default ui_panel_dialog) at its own colours; faint boxes (alpha below 0.5) stay plain tinted panels.</summary>
        public static RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color? color = null, Vector2? pivot = null, string kit = null)
        {
            var rt = Rect(parent, name, anchor, pos, size, pivot);
            var ks = KitSprite(kit ?? (color == null || color.Value.a >= 0.5f ? "ui_panel_dialog" : null));
            if (ks != null) Fill(rt, Color.white, ks, true);
            else Fill(rt, color ?? Palette.UIPanel, Skin != null ? Skin.panel : null);
            return rt;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool display = false, FontStyles style = FontStyles.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            var font = Skin != null ? (display ? Skin.displayFont : Skin.bodyFont) : null;
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            ArabicText.AddTo(t);
            if (Loc.Has(text)) LocText.Attach(t, text); // a string id: the text follows the language
            return t;
        }

        public static TextMeshProUGUI TextIn(RectTransform rt, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool display = false, FontStyles style = FontStyles.Normal)
        {
            var t = Text(rt, "Text", text, size, color, align, display, style);
            var trt = (RectTransform)t.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            return t;
        }

        public static Button Button(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, bool primary = false, float fontSize = 34f)
        {
            var rt = Rect(parent, name, anchor, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Skin != null ? Skin.button : null;
            img.type = img.sprite != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.color = Color.white;
            var b = rt.gameObject.AddComponent<Button>();
            var cb = b.colors;
            Color baseC = primary ? Palette.UIGold : Palette.Hex("#0B2E4A");
            cb.normalColor = baseC;
            cb.highlightedColor = primary ? Palette.Hex("#FFE29A") : Palette.Hex("#16709A");
            cb.selectedColor = cb.highlightedColor;
            cb.pressedColor = primary ? Palette.Hex("#D9A93A") : Palette.Hex("#27A8BD");
            cb.disabledColor = Palette.Hex("#3A4A58", 0.7f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            string kind = primary ? "ui_button_primary_" : "ui_button_secondary_";
            var normal = KitSprite(kind + "normal");
            if (normal != null)
            {
                // P4 kit: one sprite per state; hover doubles as the keyboard and gamepad selection
                img.sprite = normal;
                img.type = UnityEngine.UI.Image.Type.Sliced;
                b.transition = Selectable.Transition.SpriteSwap;
                var hover = KitSprite(kind + "hover");
                b.spriteState = new SpriteState
                {
                    highlightedSprite = hover,
                    selectedSprite = hover,
                    pressedSprite = KitSprite(kind + "pressed"),
                    disabledSprite = KitSprite(kind + "disabled"),
                };
            }
            var t = TextIn(rt, label, fontSize, primary ? Palette.Ink : Palette.UIText, TextAlignmentOptions.Center, true, FontStyles.Bold);
            t.name = "Label";
            var nav = b.navigation;
            nav.mode = Navigation.Mode.Automatic;
            b.navigation = nav;
            return b;
        }

        public static void SetLabel(Button b, string label)
        {
            var t = b.GetComponentInChildren<TextMeshProUGUI>(true);
            if (t != null) t.text = Loc.Has(label) ? Loc.T(label) : label;
        }

        public static Slider Slider(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = DefaultControls.CreateSlider(new DefaultControls.Resources());
            go.name = name;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var s = go.GetComponent<Slider>();
            Sprite track = KitSprite("ui_slider_track"), fill = KitSprite("ui_slider_fill"), knob = KitSprite("ui_slider_handle");
            foreach (var img in go.GetComponentsInChildren<Image>(true))
            {
                if (img.name == "Background") { img.color = track != null ? Color.white : Palette.Hex("#0B2E4A"); if (track != null) { img.sprite = track; img.type = UnityEngine.UI.Image.Type.Sliced; } }
                else if (img.name == "Fill") { img.color = fill != null ? Color.white : Palette.Breath; if (fill != null) { img.sprite = fill; img.type = UnityEngine.UI.Image.Type.Sliced; } }
                else if (img.name == "Handle") { img.color = knob != null ? Color.white : Palette.UIGold; img.sprite = knob != null ? knob : Skin != null ? Skin.circle : null; img.preserveAspect = true; }
            }
            var handle = s.handleRect;
            if (handle != null) handle.sizeDelta = new Vector2(size.y + 8, 0);
            return s;
        }

        public static Toggle Toggle(Transform parent, string name, Vector2 anchor, Vector2 pos, float size)
        {
            var go = DefaultControls.CreateToggle(new DefaultControls.Resources());
            go.name = name;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);
            var label = go.transform.Find("Label");
            if (label != null) Object.DestroyImmediate(label.gameObject);
            var bg = go.transform.Find("Background") as RectTransform;
            if (bg != null)
            {
                bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one; bg.offsetMin = bg.offsetMax = Vector2.zero;
                Sprite off = KitSprite("ui_toggle_off"), on = KitSprite("ui_toggle_on");
                if (off != null) rt.sizeDelta = new Vector2(size * 88f / 48f, size); // the P4 switch is 88 x 48
                var bgi = bg.GetComponent<Image>();
                bgi.color = off != null ? Color.white : Palette.Hex("#0B2E4A");
                if (off != null) { bgi.sprite = off; bgi.preserveAspect = true; }
                var check = bg.Find("Checkmark") as RectTransform;
                if (check != null)
                {
                    var ci = check.GetComponent<Image>();
                    if (on != null)
                    {
                        // the on sprite covers the off sprite whole (it carries its own tick)
                        check.anchorMin = Vector2.zero; check.anchorMax = Vector2.one;
                        ci.color = Color.white;
                        ci.sprite = on;
                        ci.preserveAspect = true;
                    }
                    else
                    {
                        check.anchorMin = new Vector2(0.18f, 0.18f); check.anchorMax = new Vector2(0.82f, 0.82f);
                        ci.color = Palette.UIGold;
                        ci.sprite = Skin != null ? Skin.circle : null;
                    }
                    check.offsetMin = check.offsetMax = Vector2.zero;
                }
            }
            return go.GetComponent<Toggle>();
        }

        public static TMP_Dropdown Dropdown(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
            go.name = name;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var d = go.GetComponent<TMP_Dropdown>();
            var box = KitSprite("ui_dropdown_box");
            var boxImg = go.GetComponent<Image>();
            boxImg.color = box != null ? Color.white : Palette.Hex("#0B2E4A");
            if (box != null)
            {
                boxImg.sprite = box;
                boxImg.type = UnityEngine.UI.Image.Type.Sliced;
                var arrow = go.transform.Find("Arrow"); // the P4 box draws its own arrow in the right inset
                if (arrow != null) arrow.gameObject.SetActive(false);
            }
            foreach (var t in go.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                t.color = Palette.UIText;
                t.fontSize = 26;
                ArabicText.AddTo(t);
                if (Skin != null && Skin.bodyFont != null) t.font = Skin.bodyFont;
            }
            var template = go.transform.Find("Template");
            if (template != null)
            {
                var list = KitSprite("ui_dropdown_list");
                var ti = template.GetComponent<Image>();
                ti.color = list != null ? Color.white : Palette.UIPanelSolid;
                if (list != null) { ti.sprite = list; ti.type = UnityEngine.UI.Image.Type.Sliced; }
                var item = template.GetComponentInChildren<Toggle>(true);
                if (item != null)
                {
                    ((RectTransform)item.transform).sizeDelta = new Vector2(0, 44);
                    var ib = item.transform.Find("Item Background");
                    if (ib != null) ib.GetComponent<Image>().color = Palette.Hex("#16709A");
                }
                var content = template.Find("Viewport/Content") as RectTransform;
                if (content != null) content.sizeDelta = new Vector2(0, 44);
            }
            return d;
        }
    }
}
