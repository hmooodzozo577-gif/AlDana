using TMPro;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// A text that shows one string from the strings table and follows the language. With tokens on, the
    /// {balance} tokens are filled (TokenText.Apply); named arguments fill {name} with fixed values (the credits).
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class LocText : MonoBehaviour
    {
        public string key;
        public bool tokens;
        public string[] argNames = new string[0];
        [TextArea] public string[] argValues = new string[0];

        public static LocText Attach(TMP_Text t, string key, bool tokens = false)
        {
            var l = t.GetComponent<LocText>();
            if (l == null) l = t.gameObject.AddComponent<LocText>();
            l.key = key;
            l.tokens = tokens;
            t.text = l.Compose(Loc.English(key), true); // what the scene file holds; the language is applied at run time
            return l;
        }

        void OnEnable()
        {
            Loc.Changed += Refresh;
            InputGlyphs.Changed += Refresh;
            Refresh();
        }

        void OnDisable()
        {
            Loc.Changed -= Refresh;
            InputGlyphs.Changed -= Refresh;
        }

        public void Refresh()
        {
            var t = GetComponent<TMP_Text>();
            if (t != null && !string.IsNullOrEmpty(key)) t.text = Compose(Loc.T(key));
        }

        string Compose(string s, bool english = false)
        {
            if (s == null) return "";
            for (int i = 0; i < argNames.Length && i < argValues.Length; i++) s = s.Replace("{" + argNames[i] + "}", argValues[i]);
            s = english ? EnglishIds(s) : Ids(s);
            return tokens ? TokenText.Apply(s) : s;
        }

        /// <summary>Replaces {@string_id} with the English string (what the scene file holds).</summary>
        public static string EnglishIds(string s) =>
            string.IsNullOrEmpty(s) ? s : System.Text.RegularExpressions.Regex.Replace(s, @"\{@([a-z0-9_.]+)\}", m => Loc.English(m.Groups[1].Value));

        /// <summary>Replaces {@string_id} with that string in the current language (credits lines built from data).</summary>
        public static string Ids(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf("{@", System.StringComparison.Ordinal) < 0) return s;
            return System.Text.RegularExpressions.Regex.Replace(s, @"\{@([a-z0-9_.]+)\}", m => Loc.T(m.Groups[1].Value));
        }
    }
}
