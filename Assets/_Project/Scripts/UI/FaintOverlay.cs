using System.Collections;
using TMPro;
using UnityEngine;

namespace AlDana
{
    /// <summary>The gentle faint (D5, D14): the screen fades to black with "The saib pulls you up…". Unscaled time.</summary>
    public class FaintOverlay : MonoBehaviour
    {
        public CanvasGroup group;
        public TextMeshProUGUI line;

        void Awake()
        {
            group.alpha = 0f;
            group.blocksRaycasts = false;
        }

        public IEnumerator FadeIn(float seconds, string text)
        {
            line.text = text;
            group.blocksRaycasts = true;
            yield return Fade(0f, 1f, seconds);
            float end = Time.unscaledTime + 0.6f;
            while (Time.unscaledTime < end) yield return null;
        }

        public IEnumerator FadeOut(float seconds)
        {
            yield return Fade(group.alpha, 0f, seconds);
            group.blocksRaycasts = false;
        }

        IEnumerator Fade(float a, float b, float s)
        {
            float t = 0f;
            while (t < s)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(a, b, Mathf.Clamp01(t / Mathf.Max(0.01f, s)));
                yield return null;
            }
            group.alpha = b;
        }

        public static FaintOverlay Build(Transform canvas)
        {
            var root = UIFactory.Stretch(canvas, "FaintOverlay");
            UIFactory.Fill(root, Color.black);
            var f = root.gameObject.AddComponent<FaintOverlay>();
            f.group = root.gameObject.AddComponent<CanvasGroup>();
            f.line = UIFactory.TextIn(UIFactory.Stretch(root, "Line", 200f), "faint.line", 48f, Palette.Paper, TextAlignmentOptions.Center, true, FontStyles.Italic);
            return f;
        }
    }
}
