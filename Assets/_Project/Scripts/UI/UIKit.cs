using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlDana
{
    /// <summary>Small UI helpers on top of UIFactory for the HUD, the market and Pause.</summary>
    public static class UIKit
    {
        /// <summary>An icon from the skin (icon_&lt;id&gt;), or a tinted circle until the design icons arrive.</summary>
        public static Image Icon(Transform parent, string name, string id, Vector2 anchor, Vector2 pos, float size, Color fallback)
        {
            var rt = UIFactory.Rect(parent, name, anchor, pos, new Vector2(size, size));
            var sprite = UIFactory.Skin != null ? UIFactory.Skin.Icon(id) : null;
            var img = UIFactory.Fill(rt, sprite != null ? Color.white : fallback, sprite != null ? sprite : UIFactory.Skin != null ? UIFactory.Skin.circle : null, false);
            img.preserveAspect = true;
            return img;
        }

        public static void SetIcon(Image img, string id)
        {
            var s = UIFactory.Skin != null ? UIFactory.Skin.Icon(id) : null;
            if (s != null) img.sprite = s;
        }

        /// <summary>A text placed by anchor, position and size.</summary>
        public static TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color color, Vector2 anchor, Vector2 pos, Vector2 box,
            TextAlignmentOptions align = TextAlignmentOptions.Left, bool display = false, FontStyles style = FontStyles.Normal)
        {
            var t = UIFactory.Text(parent, name, text, size, color, align, display, style);
            var rt = (RectTransform)t.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            return t;
        }

        /// <summary>A bar: a background with a child fill whose width follows Set01 (works without a sprite).</summary>
        public static RectTransform Bar(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color back, Color fill, out Image fillImage,
            string kitTrack = null, string kitFill = null)
        {
            var rt = UIFactory.Rect(parent, name, anchor, pos, size);
            var sprite = UIFactory.Skin != null ? UIFactory.Skin.roundedBar : null;
            Sprite track = UIFactory.KitSprite(kitTrack), fillSprite = UIFactory.KitSprite(kitFill);
            UIFactory.Fill(rt, track != null ? Color.white : back, track != null ? track : sprite);
            var f = UIFactory.Image(rt, "Fill", fillSprite != null ? Color.white : fill, fillSprite != null ? fillSprite : sprite, true);
            var frt = (RectTransform)f.transform;
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(1f, 1f);
            frt.offsetMin = new Vector2(4f, 4f);
            frt.offsetMax = new Vector2(-4f, -4f);
            fillImage = f;
            return rt;
        }

        /// <summary>Sets a bar's fill. In Arabic the bar fills from the right (P7: the full end is where reading starts).</summary>
        public static void SetBar(Image fill, float k)
        {
            var rt = (RectTransform)fill.transform;
            k = Mathf.Clamp01(k);
            if (Loc.UseArabic) { rt.anchorMin = new Vector2(1f - k, 0f); rt.anchorMax = new Vector2(1f, 1f); }
            else { rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(k, 1f); }
        }

        /// <summary>A radial vignette texture made in code (the low-breath screen edges, B8 says screen effects are code).</summary>
        public static Sprite VignetteSprite()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "vignette" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.1f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.25f, d));
                    px[y * n + x] = new Color32(0, 0, 0, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
