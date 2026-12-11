using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AlDana
{
    /// <summary>
    /// Plays a story file (B10: story/intro.json, story/victory.json): each panel's layers (bg, chars, fg)
    /// pan and zoom at their own parallax, with one line of text, fades between panels, and a skip.
    /// Layer sprites are named &lt;art&gt;_&lt;group&gt;; a panel imported whole (&lt;art&gt;) plays as one layer; a panel
    /// without art becomes a text card on the sea gradient (the M2 fallback).
    /// </summary>
    public class StoryPlayer : MonoBehaviour
    {
        public TextAsset storyJson;
        [Tooltip("Rasterised layers named <art file name>_<group>, e.g. intro_01_bg")] public Sprite[] layerSprites = new Sprite[0];
        public RectTransform stage;
        public CanvasGroup canvasGroup;
        public TextMeshProUGUI caption;
        public TextMeshProUGUI skipHint;
        public Image cardBackground;

        public bool Playing { get; private set; }
        public bool Skipped { get; private set; }
        public bool HasStory => storyJson != null;

        class Layer { public RectTransform rt; public float parallax; }

        public IEnumerator Play()
        {
            if (storyJson == null) yield break;
            Dictionary<string, object> story;
            try { story = MiniJson.ParseObject(storyJson.text); }
            catch (System.Exception e) { Debug.LogError("Story parse failed: " + e.Message); yield break; }

            Playing = true;
            Skipped = false;
            gameObject.SetActive(true);
            bool skippable = story.Bool("skippable", true);
            if (skipHint != null)
            {
                var pill = skipHint.transform.parent;
                (pill != null && pill.name == "SkipHintPill" ? pill.gameObject : skipHint.gameObject).SetActive(skippable);
                skipHint.text = Loc.F("story.skip", InputGlyphs.KickName);
            }
            string music = story.Str("music");
            if (!string.IsNullOrEmpty(music) && AudioManager.Instance != null) AudioManager.Instance.PlayMusic(music, 1f);

            var panels = story.Arr("panels") ?? new List<object>();
            canvasGroup.alpha = 0f;
            foreach (var po in panels)
            {
                var p = po as Dictionary<string, object>;
                if (p == null) continue;
                var layers = BuildPanel(p);
                caption.text = Loc.T(p.Str("textId", "story." + story.Str("id", "") + "." + p.Str("id", "")), p.Str("text", "")); // P7 v2: textId
                float duration = Mathf.Max(0.5f, p.F("duration", 4f));
                var cam = p.Obj("camera");
                Vector3 from = Vec(cam?.Arr("from"), new Vector3(0, 0, 1)), to = Vec(cam?.Arr("to"), new Vector3(0, 0, 1));
                bool inOut = (cam?.Str("ease", "inOut") ?? "inOut") == "inOut";

                float t = 0f;
                float fadeIn = 0.5f;
                while (t < duration)
                {
                    if (skippable && SkipPressed()) { Skipped = true; break; }
                    t += Time.unscaledDeltaTime;
                    float k = Mathf.Clamp01(t / duration);
                    if (inOut) k = k * k * (3f - 2f * k);
                    Vector3 c = Vector3.Lerp(from, to, k);
                    foreach (var l in layers) ApplyCamera(l, c);
                    canvasGroup.alpha = Mathf.Min(canvasGroup.alpha + Time.unscaledDeltaTime / fadeIn, 1f);
                    if (p.Str("transitionOut", "fade") == "fade" && duration - t < 0.4f) canvasGroup.alpha = Mathf.Clamp01((duration - t) / 0.4f);
                    yield return null;
                }
                if (Skipped) break;
            }
            float a = canvasGroup.alpha;
            for (float f = 0; f < 0.3f; f += Time.unscaledDeltaTime)
            {
                canvasGroup.alpha = Mathf.Lerp(a, 0f, f / 0.3f);
                yield return null;
            }
            canvasGroup.alpha = 0f;
            gameObject.SetActive(false);
            Playing = false;
        }

        List<Layer> BuildPanel(Dictionary<string, object> p)
        {
            for (int i = stage.childCount - 1; i >= 0; i--) Destroy(stage.GetChild(i).gameObject);
            var result = new List<Layer>();
            string art = System.IO.Path.GetFileNameWithoutExtension(p.Str("art", "") ?? "");
            var groups = p.Arr("layers");
            bool any = false;
            if (groups != null)
            {
                foreach (var go in groups)
                {
                    var g = go as Dictionary<string, object>;
                    if (g == null) continue;
                    var sprite = FindSprite(art + "_" + g.Str("group", "bg"));
                    if (sprite == null) continue;
                    any = true;
                    var rt = UIFactory.Stretch(stage, g.Str("group", "bg"));
                    var img = rt.gameObject.AddComponent<Image>();
                    img.sprite = sprite;
                    img.raycastTarget = false;
                    img.preserveAspect = false;
                    result.Add(new Layer { rt = rt, parallax = g.F("parallax", 1f) });
                }
            }
            if (!any)
            {
                // the P4 panels are imported whole (Art/Story/<art>.png): one layer that takes the camera move as drawn
                var whole = FindSprite(art);
                if (whole != null)
                {
                    any = true;
                    var rt = UIFactory.Stretch(stage, "panel");
                    var img = rt.gameObject.AddComponent<Image>();
                    img.sprite = whole;
                    img.raycastTarget = false;
                    result.Add(new Layer { rt = rt, parallax = 1f });
                }
            }
            if (cardBackground != null) cardBackground.enabled = !any;
            return result;
        }

        static void ApplyCamera(Layer l, Vector3 cam)
        {
            float zoom = 1f + (cam.z - 1f) * l.parallax;
            l.rt.localScale = new Vector3(zoom, zoom, 1f);
            l.rt.anchoredPosition = new Vector2(-cam.x * 1920f * l.parallax, -cam.y * 1080f * l.parallax);
        }

        Sprite FindSprite(string name)
        {
            foreach (var s in layerSprites)
                if (s != null && s.name == name) return s;
            return null;
        }

        static Vector3 Vec(List<object> a, Vector3 def)
        {
            if (a == null || a.Count < 3) return def;
            return new Vector3((float)(double)a[0], (float)(double)a[1], (float)(double)a[2]);
        }

        static bool SkipPressed()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            var mouse = Mouse.current;
            return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                   || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame))
                   || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        }
    }
}
