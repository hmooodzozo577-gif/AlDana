using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace AlDana
{
    /// <summary>Shows each tip of tips.json once per run when its trigger fires, unless tips are off (7.3). Unscaled time.</summary>
    public class TipService : MonoBehaviour
    {
        public CanvasGroup toast;
        public TextMeshProUGUI toastText;
        public float showSeconds = 4f;

        readonly HashSet<string> shown = new HashSet<string>();
        readonly Queue<TipDef> queue = new Queue<TipDef>();
        public readonly List<string> Fired = new List<string>();
        bool showing;

        void Awake()
        {
            if (toast != null) toast.alpha = 0f;
        }

        public void ResetRun() => shown.Clear();

        public bool HasFired(string trigger) => shown.Contains(trigger);

        /// <summary>Fires a trigger once per run. Returns true the first time (whether or not tips are shown).</summary>
        public bool Fire(string trigger)
        {
            if (shown.Contains(trigger)) return false;
            shown.Add(trigger);
            Fired.Add(trigger);
            if (!SaveService.ShowTips) return true;
            var tips = Bootstrap.Db.tips != null ? Bootstrap.Db.tips.tips : null;
            if (tips == null) return true;
            foreach (var t in tips)
                if (t.trigger == trigger) { queue.Enqueue(t); break; }
            if (!showing && isActiveAndEnabled) StartCoroutine(Run());
            return true;
        }

        /// <summary>Drops queued tips and hides the toast, for example when the market opens (bug B006).</summary>
        public void Hide()
        {
            queue.Clear();
            StopAllCoroutines();
            showing = false;
            if (toast != null) toast.alpha = 0f;
        }

        IEnumerator Run()
        {
            showing = true;
            while (queue.Count > 0)
            {
                var t = queue.Dequeue();
                if (toastText != null) toastText.text = Loc.T("tip." + (t.id ?? "").Replace("tip_", "") + (InputGlyphs.UsingGamepad ? ".gamepad" : ".keyboard"), InputGlyphs.UsingGamepad ? t.gamepad : t.keyboard);
                AudioManager.Instance?.Play("sfx_ui_toast");
                yield return FadeTo(1f, 0.25f);
                float end = Time.unscaledTime + showSeconds;
                while (Time.unscaledTime < end) yield return null;
                yield return FadeTo(0f, 0.3f);
            }
            showing = false;
        }

        IEnumerator FadeTo(float a, float s)
        {
            if (toast == null) yield break;
            float from = toast.alpha, t = 0f;
            while (t < s)
            {
                t += Time.unscaledDeltaTime;
                toast.alpha = Mathf.Lerp(from, a, t / s);
                yield return null;
            }
            toast.alpha = a;
        }
    }
}
