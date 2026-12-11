using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace AlDana
{
    /// <summary>Checks a strings table: every entry has English, and each Arabic text keeps the same {n} values,
    /// {tokens} and rich-text tags as its English text, and follows the P7 Arabic text rules (section 8): no vowel
    /// marks, no Arabic-Indic digits, no bidi control characters, no Latin , ; ? after an Arabic letter and no
    /// right arrow (it does not mirror). Used by the importer and the EditMode tests.</summary>
    public static class StringsCheck
    {
        static readonly Regex Holes = new Regex(@"\{[a-z0-9_]+\}");
        static readonly Regex Tags = new Regex(@"</?[a-z]+[^>]*>");

        public static List<string> Problems(string json, ref int total, ref int arabic)
        {
            var list = new List<string>();
            var root = MiniJson.ParseObject(json);
            foreach (var kv in root)
            {
                total++;
                if (!(kv.Value is Dictionary<string, object> d)) { list.Add(kv.Key + ": not an object"); continue; }
                string en = d.Str("en", ""), ar = d.Str("ar", "");
                if (string.IsNullOrEmpty(en)) list.Add(kv.Key + ": no English");
                if (string.IsNullOrEmpty(ar)) continue;
                arabic++;
                if (!Same(Holes, en, ar)) list.Add(kv.Key + ": the Arabic does not keep the {values} of the English");
                if (!Same(Tags, en, ar)) list.Add(kv.Key + ": the Arabic does not keep the rich-text tags of the English");
                foreach (var rule in ArabicRules(ar)) list.Add(kv.Key + ": " + rule);
            }
            return list;
        }

        public static IEnumerable<string> ArabicRules(string ar)
        {
            for (int i = 0; i < ar.Length; i++)
            {
                char c = ar[i];
                int u = c;
                if ((u >= 0x064B && u <= 0x0652) || u == 0x0670) yield return "vowel mark at " + i;
                if ((u >= 0x0660 && u <= 0x0669) || (u >= 0x06F0 && u <= 0x06F9)) yield return "Arabic-Indic digit at " + i;
                if (u == 0x200E || u == 0x200F || (u >= 0x202A && u <= 0x202E) || (u >= 0x2066 && u <= 0x2069)) yield return "bidi control character at " + i;
                if (u == 0x2192) yield return "right arrow U+2192 (use U+2190)";
                if ((c == ',' || c == ';' || c == '?') && i > 0 && ArabicShaper.IsArabic(ar[i - 1])) yield return "Latin '" + c + "' after Arabic at " + i;
            }
        }

        static bool Same(Regex r, string a, string b)
        {
            var x = new List<string>();
            var y = new List<string>();
            foreach (Match m in r.Matches(a)) x.Add(m.Value);
            foreach (Match m in r.Matches(b)) y.Add(m.Value);
            x.Sort(System.StringComparer.Ordinal);
            y.Sort(System.StringComparer.Ordinal);
            return string.Join("|", x) == string.Join("|", y);
        }
    }
}
