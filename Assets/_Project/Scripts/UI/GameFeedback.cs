using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// One place for gameplay feedback: world popups near the diver ("+ Large pearl", "Empty", "Basket full"),
    /// sounds through the AudioManager, the camera shake and ducking. Popups run on unscaled time.
    /// </summary>
    public class GameFeedback : MonoBehaviour
    {
        public RectTransform popupLayer;
        public Camera worldCamera;
        public CameraFollow cameraFollow;

        class PopupItem { public TextMeshProUGUI text; public Vector3 world; public float born; }
        readonly List<PopupItem> live = new List<PopupItem>();
        readonly Queue<TextMeshProUGUI> pool = new Queue<TextMeshProUGUI>();
        public const float PopupSeconds = 1.3f;

        /// <summary>The last popups shown (QA log and tests).</summary>
        public readonly List<string> History = new List<string>();

        public void Popup(Vector3 world, string text, Color color)
        {
            History.Add(text);
            if (History.Count > 50) History.RemoveAt(0);
            if (popupLayer == null) return;
            var t = pool.Count > 0 ? pool.Dequeue() : CreateText();
            t.gameObject.SetActive(true);
            t.text = text;
            t.color = color;
            live.Add(new PopupItem { text = t, world = world, born = Time.unscaledTime });
            Place(live[live.Count - 1], 0f);
        }

        TextMeshProUGUI CreateText()
        {
            var t = UIFactory.Text(popupLayer, "Popup", "", 34, Color.white, TextAlignmentOptions.Center, true, FontStyles.Bold);
            ((RectTransform)t.transform).sizeDelta = new Vector2(420, 60);
            t.outlineWidth = 0.18f;
            t.outlineColor = new Color32(4, 24, 42, 220);
            return t;
        }

        void LateUpdate()
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                float k = (Time.unscaledTime - p.born) / PopupSeconds;
                if (k >= 1f)
                {
                    p.text.gameObject.SetActive(false);
                    pool.Enqueue(p.text);
                    live.RemoveAt(i);
                    continue;
                }
                Place(p, k);
            }
        }

        void Place(PopupItem p, float k)
        {
            var cam = worldCamera != null ? worldCamera : Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(p.world + Vector3.up * (k * 0.8f));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(popupLayer, sp, null, out Vector2 local);
            ((RectTransform)p.text.transform).anchoredPosition = local;
            var c = p.text.color;
            c.a = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
            p.text.color = c;
        }

        public void Sfx(string id, float volume = 1f)
        {
            if (!string.IsNullOrEmpty(id) && AudioManager.Instance != null) AudioManager.Instance.Play(id, volume);
        }

        public void StartLoop(object owner, string id) { if (!string.IsNullOrEmpty(id) && AudioManager.Instance != null) AudioManager.Instance.StartLoop(owner, id); }
        public void StopLoop(object owner, string id) { if (!string.IsNullOrEmpty(id) && AudioManager.Instance != null) AudioManager.Instance.StopLoop(owner, id); }
        public void Duck(float amount, float seconds) { if (AudioManager.Instance != null) AudioManager.Instance.Duck(amount, seconds); }
        public void Shake(float amplitude, float seconds) { if (cameraFollow != null) cameraFollow.Shake(amplitude, seconds); }
    }
}
