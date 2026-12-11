using System.Globalization;
using TMPro;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// Fills {tokens} in a text from the imported balance data, so on-screen numbers (How to Play, tips)
    /// always match the game rules and nothing is typed twice.
    /// </summary>
    [RequireComponent(typeof(TextMeshProUGUI))]
    public class TokenText : MonoBehaviour
    {
        [TextArea] public string template;

        void Awake() => Refresh();
        void OnEnable() { InputGlyphs.Changed += Refresh; Refresh(); }
        void OnDisable() => InputGlyphs.Changed -= Refresh;

        public void Refresh()
        {
            var t = GetComponent<TextMeshProUGUI>();
            if (string.IsNullOrEmpty(template)) template = t.text;
            t.text = Apply(template);
        }

        public static string Apply(string s)
        {
            var db = GameDatabase.Load();
            if (db == null || db.Balance == null || string.IsNullOrEmpty(s)) return s;
            var b = db.Balance;
            var ci = CultureInfo.InvariantCulture;
            int total = 0;
            if (db.upgrades != null) foreach (var u in db.upgrades.upgrades) foreach (var p in u.prices) total += p;
            return s
                .Replace("{breath_base}", b.breath.baseSeconds.ToString("0.#", ci))
                .Replace("{mult_shallows}", "×" + b.breath.multShallows.ToString("0.##", ci))
                .Replace("{mult_middle}", "×" + b.breath.multMiddle.ToString("0.##", ci))
                .Replace("{mult_deep}", "×" + b.breath.multDeep.ToString("0.##", ci))
                .Replace("{warn_pct}", (b.breath.warningFraction * 100f).ToString("0", ci) + " %")
                .Replace("{lives}", b.lives.perRun.ToString(ci))
                .Replace("{kick_cost}", b.kick.breathCost.ToString("0.#", ci))
                .Replace("{small}", b.pearls.small.ToString(ci))
                .Replace("{large}", b.pearls.large.ToString(ci))
                .Replace("{rare}", b.pearls.rare.ToString(ci))
                .Replace("{vent_pct}", (b.vent.restoreFraction * 100f).ToString("0", ci) + " %")
                .Replace("{vent_rest}", b.vent.rest.ToString("0", ci))
                .Replace("{shallows_m}", b.zones.shallowsMaxDepth.ToString("0", ci))
                .Replace("{middle_m}", b.zones.middleMaxDepth.ToString("0", ci))
                .Replace("{deep_m}", b.zones.deepMaxDepth.ToString("0", ci))
                .Replace("{upgrade_total}", total.ToString(ci))
                .Replace("{kick}", InputGlyphs.KickName)
                .Replace("{pause}", InputGlyphs.PauseName);
        }
    }
}
