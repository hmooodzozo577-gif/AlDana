using System.Collections.Generic;
using System.Text;

namespace AlDana
{
    /// <summary>
    /// Arabic shaping for TextMeshPro, which draws one glyph per character and has no OpenType shaping. Each Arabic
    /// letter is replaced by its contextual presentation form (Unicode Arabic Presentation Forms-B: isolated, final,
    /// initial, medial) from the letters around it, and lam followed by alef becomes the lam-alef ligature. Tashkeel
    /// (harakat) is transparent for joining and is passed through unchanged. Text with no Arabic letters is returned
    /// as it is. Rich-text tags break joining across them, so a tag should not split an Arabic word.
    /// </summary>
    public static class ArabicShaper
    {
        // base code -> presentation form of the isolated shape; dual-joining letters have 4 forms in order
        // isolated, final, initial, medial; right-joining letters have 2 (isolated, final).
        struct Letter { public char iso; public bool dual; }

        static readonly Dictionary<char, Letter> Letters = new Dictionary<char, Letter>
        {
            { 'ء', new Letter { iso = 'ﺀ', dual = false } }, // hamza (does not join; only the isolated form is used)
            { 'آ', new Letter { iso = 'ﺁ', dual = false } }, // alef madda
            { 'أ', new Letter { iso = 'ﺃ', dual = false } }, // alef hamza above
            { 'ؤ', new Letter { iso = 'ﺅ', dual = false } }, // waw hamza
            { 'إ', new Letter { iso = 'ﺇ', dual = false } }, // alef hamza below
            { 'ئ', new Letter { iso = 'ﺉ', dual = true } },  // yeh hamza
            { 'ا', new Letter { iso = 'ﺍ', dual = false } }, // alef
            { 'ب', new Letter { iso = 'ﺏ', dual = true } },  // beh
            { 'ة', new Letter { iso = 'ﺓ', dual = false } }, // teh marbuta
            { 'ت', new Letter { iso = 'ﺕ', dual = true } },  // teh
            { 'ث', new Letter { iso = 'ﺙ', dual = true } },  // theh
            { 'ج', new Letter { iso = 'ﺝ', dual = true } },  // jeem
            { 'ح', new Letter { iso = 'ﺡ', dual = true } },  // hah
            { 'خ', new Letter { iso = 'ﺥ', dual = true } },  // khah
            { 'د', new Letter { iso = 'ﺩ', dual = false } }, // dal
            { 'ذ', new Letter { iso = 'ﺫ', dual = false } }, // thal
            { 'ر', new Letter { iso = 'ﺭ', dual = false } }, // reh
            { 'ز', new Letter { iso = 'ﺯ', dual = false } }, // zain
            { 'س', new Letter { iso = 'ﺱ', dual = true } },  // seen
            { 'ش', new Letter { iso = 'ﺵ', dual = true } },  // sheen
            { 'ص', new Letter { iso = 'ﺹ', dual = true } },  // sad
            { 'ض', new Letter { iso = 'ﺽ', dual = true } },  // dad
            { 'ط', new Letter { iso = 'ﻁ', dual = true } },  // tah
            { 'ظ', new Letter { iso = 'ﻅ', dual = true } },  // zah
            { 'ع', new Letter { iso = 'ﻉ', dual = true } },  // ain
            { 'غ', new Letter { iso = 'ﻍ', dual = true } },  // ghain
            { 'ف', new Letter { iso = 'ﻑ', dual = true } },  // feh
            { 'ق', new Letter { iso = 'ﻕ', dual = true } },  // qaf
            { 'ك', new Letter { iso = 'ﻙ', dual = true } },  // kaf
            { 'ل', new Letter { iso = 'ﻝ', dual = true } },  // lam
            { 'م', new Letter { iso = 'ﻡ', dual = true } },  // meem
            { 'ن', new Letter { iso = 'ﻥ', dual = true } },  // noon
            { 'ه', new Letter { iso = 'ﻩ', dual = true } },  // heh
            { 'و', new Letter { iso = 'ﻭ', dual = false } }, // waw
            { 'ى', new Letter { iso = 'ﻯ', dual = false } }, // alef maksura
            { 'ي', new Letter { iso = 'ﻱ', dual = true } },  // yeh
        };

        const char Tatweel = 'ـ';
        const char Lam = 'ل';

        /// <summary>Lam-alef ligatures: alef variant -> isolated form (the final form is the next code).</summary>
        static readonly Dictionary<char, char> LamAlef = new Dictionary<char, char>
        {
            { 'آ', 'ﻵ' }, { 'أ', 'ﻷ' }, { 'إ', 'ﻹ' }, { 'ا', 'ﻻ' },
        };

        /// <summary>Tashkeel and other combining marks: transparent for joining.</summary>
        public static bool IsTransparent(char c) =>
            (c >= 'ً' && c <= 'ٟ') || c == 'ٰ' || (c >= 'ۖ' && c <= 'ۭ') || (c >= 'ؐ' && c <= 'ؚ');

        /// <summary>True for Arabic script letters, digits and marks, base or presentation forms.</summary>
        public static bool IsArabic(char c) =>
            (c >= '؀' && c <= 'ۿ') || (c >= 'ݐ' && c <= 'ݿ') || (c >= 'ﭐ' && c <= '﷿') || (c >= 'ﹰ' && c <= '﻿');

        public static bool HasArabic(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (var c in s) if (IsArabic(c)) return true;
            return false;
        }

        static bool JoinsLeft(char c) => c == Tatweel || (Letters.TryGetValue(c, out var l) && l.dual);   // can connect to the next letter
        static bool JoinsRight(char c) => c == Tatweel || (Letters.ContainsKey(c) && c != 'ء');        // can connect to the previous letter

        /// <summary>Replaces Arabic letters with their contextual presentation forms and lam-alef ligatures.</summary>
        public static string Shape(string s)
        {
            if (!HasArabic(s)) return s;
            var sb = new StringBuilder(s.Length);
            int n = s.Length;
            for (int i = 0; i < n; i++)
            {
                char c = s[i];
                if (c != Tatweel && !Letters.ContainsKey(c)) { sb.Append(c); continue; }

                int prev = PrevBase(s, i), next = NextBase(s, i);
                bool p = prev >= 0 && JoinsLeft(s[prev]) && JoinsRight(c);

                if (c == Lam && next >= 0 && LamAlef.TryGetValue(s[next], out var lig))
                {
                    sb.Append(p ? (char)(lig + 1) : lig);
                    for (int k = i + 1; k < next; k++) sb.Append(s[k]); // marks between lam and alef stay with the ligature
                    i = next;
                    continue;
                }
                if (c == Tatweel) { sb.Append(c); continue; }

                var letter = Letters[c];
                bool nx = next >= 0 && JoinsLeft(c) && JoinsRight(s[next]);
                if (c == 'ء') { sb.Append(letter.iso); continue; }
                if (!letter.dual) { sb.Append(p ? (char)(letter.iso + 1) : letter.iso); continue; }
                int form = p && nx ? 3 : p ? 1 : nx ? 2 : 0;
                sb.Append((char)(letter.iso + form));
            }
            return sb.ToString();
        }

        static int PrevBase(string s, int i)
        {
            for (int k = i - 1; k >= 0; k--) if (!IsTransparent(s[k])) return k;
            return -1;
        }

        static int NextBase(string s, int i)
        {
            for (int k = i + 1; k < s.Length; k++) if (!IsTransparent(s[k])) return k;
            return -1;
        }
    }
}
