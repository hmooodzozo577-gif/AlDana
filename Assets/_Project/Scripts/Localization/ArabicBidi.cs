using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace AlDana
{
    /// <summary>
    /// A small bidirectional reordering for one-paragraph UI strings (a subset of the Unicode Bidirectional
    /// Algorithm, UAX #9: no explicit embeddings). Characters are typed as strong right-to-left (Arabic), strong
    /// left-to-right (Latin), European numbers, number separators and terminators, marks and neutrals; weak types
    /// follow rules W1-W7, bracket pairs follow N0 (so "Python (numpy)" stays one Latin run, as P7 asks), other
    /// neutrals follow N1-N2, levels follow I1-I2 and the line is reordered by L2, with mirrored
    /// brackets (L4) on right-to-left levels. Western digits stay in reading order inside Arabic text, and each
    /// number group of P7 (an optional + - or ×, digits with . or : between them, an optional / digits and an
    /// optional %) is one left-to-right unit, so "+120", "2 / 3" and "25 %" read as written.
    ///
    /// TextMeshPro rich-text tags are taken out before reordering and put back around the characters they styled,
    /// so a coloured or resized word keeps its style wherever it moves. Each line (split at '\n') is reordered alone.
    ///
    /// <see cref="ForRtlLayout"/> gives the order to feed a TMP text with isRightToLeftText on: TMP then lays the
    /// characters out from the right, so the visual order is reversed once more and only the left-to-right runs
    /// (Latin words and numbers) come out reversed in the string. <see cref="Visual"/> gives the plain visual
    /// order for a left-to-right text that contains some Arabic.
    /// </summary>
    public static class ArabicBidi
    {
        enum T : byte { L, R, EN, ES, ET, CS, NSM, WS, ON, B }

        struct Item
        {
            public char c;
            public string token;   // a standalone tag such as <sprite=0>; null for a character
            public int style;      // index into the style snapshots
            public T type;
            public int level;
        }

        static readonly Regex NumberGroup = new Regex(@"[+\-×]?[0-9]+(?:[.:][0-9]+)*(?:\s?/\s?[0-9]+)?(?:\s?%)?");

        static readonly HashSet<string> Standalone = new HashSet<string> { "sprite", "br", "space", "page", "pos", "voffset" };

        static readonly Dictionary<char, char> Mirror = new Dictionary<char, char>
        {
            { '(', ')' }, { ')', '(' }, { '[', ']' }, { ']', '[' }, { '{', '}' }, { '}', '{' },
            { '<', '>' }, { '>', '<' }, { '«', '»' }, { '»', '«' }, { '‹', '›' }, { '›', '‹' },
        };

        public static string Visual(string s, bool rtlBase) => Run(s, rtlBase, false);

        public static string ForRtlLayout(string s) => Run(s, true, true);

        static string Run(string s, bool rtlBase, bool reverseForLayout)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var styles = new List<List<string>>();
            var items = Parse(s, styles);
            var sb = new StringBuilder(s.Length + 16);
            var open = new List<string>();
            int start = 0;
            for (int i = 0; i <= items.Count; i++)
            {
                if (i < items.Count && items[i].type != T.B) continue;
                var line = items.GetRange(start, i - start);
                Resolve(line, rtlBase);
                var order = Reorder(line);
                if (reverseForLayout) order.Reverse();
                foreach (var it in order) Emit(sb, open, styles[it.style], it);
                if (i < items.Count) sb.Append(items[i].c); // the line break keeps the current tags open
                start = i + 1;
            }
            for (int k = open.Count - 1; k >= 0; k--) sb.Append("</").Append(TagName(open[k])).Append('>');
            return sb.ToString();
        }

        // ------------------------------------------------------------------ parsing
        static List<Item> Parse(string s, List<List<string>> styles)
        {
            var items = new List<Item>(s.Length);
            var stack = new List<string>();
            styles.Add(new List<string>());
            int cur = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '<')
                {
                    int end = s.IndexOf('>', i + 1);
                    if (end > i + 1 && (char.IsLetter(s[i + 1]) || s[i + 1] == '/'))
                    {
                        string tag = s.Substring(i, end - i + 1);
                        string name = TagName(tag);
                        if (tag[1] == '/')
                        {
                            for (int k = stack.Count - 1; k >= 0; k--)
                                if (TagName(stack[k]) == name) { stack.RemoveAt(k); break; }
                            styles.Add(new List<string>(stack));
                            cur = styles.Count - 1;
                        }
                        else if (Standalone.Contains(name) || tag.EndsWith("/>"))
                            items.Add(new Item { token = tag, style = cur, type = T.ON });
                        else
                        {
                            stack.Add(tag);
                            styles.Add(new List<string>(stack));
                            cur = styles.Count - 1;
                        }
                        i = end;
                        continue;
                    }
                }
                items.Add(new Item { c = c, style = cur, type = Classify(c) });
            }
            return items;
        }

        static string TagName(string tag)
        {
            int a = tag.StartsWith("</") ? 2 : 1;
            int b = a;
            while (b < tag.Length && tag[b] != '=' && tag[b] != '>' && tag[b] != ' ' && tag[b] != '/') b++;
            return tag.Substring(a, b - a).ToLowerInvariant();
        }

        static T Classify(char c)
        {
            if (c == '\n' || c == '\r') return T.B;
            if (ArabicShaper.IsTransparent(c)) return T.NSM;
            if (c >= '0' && c <= '9') return T.EN;
            if (c >= '٠' && c <= '٩') return T.EN; // Arabic-Indic digits are read like numbers here
            if (ArabicShaper.IsArabic(c)) return T.R;
            if (c == '+' || c == '-' || c == '−') return T.ES;
            if (c == '%' || c == '#' || c == '$' || c == '°' || c == '±' || c == '‰' || c == '٪' || c == '€' || c == '£') return T.ET;
            if (c == ',' || c == '.' || c == ':' || c == '/') return T.CS;
            if (c == ' ' || c == '\t' || c == ' ') return T.WS;
            if (char.IsLetter(c)) return T.L;
            return T.ON;
        }

        // ------------------------------------------------------------------ resolving
        static void Resolve(List<Item> line, bool rtlBase)
        {
            int n = line.Count;
            T sos = rtlBase ? T.R : T.L;
            var t = new T[n];
            for (int i = 0; i < n; i++) t[i] = line[i].type;

            // P7 number groups: every character of a group is a number, so the group stays one left-to-right unit
            var chars = new char[n];
            for (int i = 0; i < n; i++) chars[i] = line[i].token != null ? '￼' : line[i].c;
            foreach (Match m in NumberGroup.Matches(new string(chars)))
                for (int k = m.Index; k < m.Index + m.Length; k++) t[k] = T.EN;

            // W1: a mark takes the type of the character before it
            for (int i = 0; i < n; i++) if (t[i] == T.NSM) t[i] = i > 0 ? t[i - 1] : sos;
            // W4: one separator between two numbers becomes a number
            for (int i = 1; i < n - 1; i++)
                if ((t[i] == T.ES || t[i] == T.CS) && t[i - 1] == T.EN && t[i + 1] == T.EN) t[i] = T.EN;
            // W5: terminators next to numbers become numbers
            for (int i = 0; i < n; i++)
            {
                if (t[i] != T.ET) continue;
                int j = i;
                while (j < n && t[j] == T.ET) j++;
                bool num = (i > 0 && t[i - 1] == T.EN) || (j < n && t[j] == T.EN);
                for (int k = i; k < j; k++) t[k] = num ? T.EN : T.ON;
                i = j - 1;
            }
            // W6: remaining separators and terminators are neutral
            for (int i = 0; i < n; i++) if (t[i] == T.ES || t[i] == T.CS || t[i] == T.ET) t[i] = T.ON;
            // W7: a number after left-to-right text (or at the start of a left-to-right line) is left-to-right
            T last = sos;
            for (int i = 0; i < n; i++)
            {
                if (t[i] == T.L || t[i] == T.R) last = t[i];
                else if (t[i] == T.EN && last == T.L) t[i] = T.L;
            }
            // N0: a bracket pair takes the base direction if it holds that direction, else the other direction when
            // it holds it and the text before the pair has it too ("Python (numpy)" in Arabic text stays Latin)
            foreach (var p in BracketPairs(line, t))
            {
                bool hasBase = false, hasOther = false;
                for (int k = p.Key + 1; k < p.Value; k++)
                {
                    if (t[k] != T.L && t[k] != T.R && t[k] != T.EN) continue;
                    if (Dir(t[k]) == sos) hasBase = true; else hasOther = true;
                }
                T res;
                if (hasBase) res = sos;
                else if (hasOther)
                {
                    T before = sos;
                    for (int k = p.Key - 1; k >= 0; k--)
                        if (t[k] == T.L || t[k] == T.R || t[k] == T.EN) { before = Dir(t[k]); break; }
                    res = before != sos ? before : sos;
                }
                else continue;
                t[p.Key] = res;
                t[p.Value] = res;
            }
            // N1, N2: neutrals between two equal directions take it (numbers count as R), otherwise the base direction
            for (int i = 0; i < n; i++)
            {
                if (t[i] != T.ON && t[i] != T.WS) continue;
                int j = i;
                while (j < n && (t[j] == T.ON || t[j] == T.WS)) j++;
                T before = i == 0 ? sos : Dir(t[i - 1]);
                T after = j == n ? sos : Dir(t[j]);
                T res = before == after ? before : sos;
                for (int k = i; k < j; k++) t[k] = res;
                i = j - 1;
            }
            // I1, I2: levels
            int baseLevel = rtlBase ? 1 : 0;
            for (int i = 0; i < n; i++)
            {
                var it = line[i];
                int lv = baseLevel;
                if (baseLevel == 0) lv = t[i] == T.R ? 1 : t[i] == T.EN ? 2 : 0;
                else lv = t[i] == T.L || t[i] == T.EN ? 2 : 1;
                it.level = lv;
                if ((lv & 1) == 1 && it.token == null && Mirror.TryGetValue(it.c, out var m)) it.c = m; // L4
                line[i] = it;
            }
        }

        static T Dir(T t) => t == T.EN ? T.R : t == T.L ? T.L : T.R;

        /// <summary>BD16 in short: ( [ { pairs, matched with a stack, in the order of their opening bracket.</summary>
        static List<KeyValuePair<int, int>> BracketPairs(List<Item> line, T[] t)
        {
            var pairs = new List<KeyValuePair<int, int>>();
            var stack = new List<int>();
            for (int i = 0; i < line.Count; i++)
            {
                if (line[i].token != null || t[i] != T.ON) continue;
                char c = line[i].c;
                if (c == '(' || c == '[' || c == '{')
                {
                    if (stack.Count == 63) break;
                    stack.Add(i);
                }
                else if (c == ')' || c == ']' || c == '}')
                {
                    char open = c == ')' ? '(' : c == ']' ? '[' : '{';
                    for (int k = stack.Count - 1; k >= 0; k--)
                    {
                        if (line[stack[k]].c != open) continue;
                        pairs.Add(new KeyValuePair<int, int>(stack[k], i));
                        stack.RemoveRange(k, stack.Count - k);
                        break;
                    }
                }
            }
            pairs.Sort((a, b) => a.Key.CompareTo(b.Key));
            return pairs;
        }

        // L2: from the highest level down to the lowest odd level, reverse every run at that level or higher
        static List<Item> Reorder(List<Item> line)
        {
            var r = new List<Item>(line);
            int max = 0, minOdd = int.MaxValue;
            foreach (var it in r)
            {
                if (it.level > max) max = it.level;
                if ((it.level & 1) == 1 && it.level < minOdd) minOdd = it.level;
            }
            if (minOdd == int.MaxValue) minOdd = max + 1;
            for (int lv = max; lv >= minOdd; lv--)
            {
                for (int i = 0; i < r.Count; i++)
                {
                    if (r[i].level < lv) continue;
                    int j = i;
                    while (j < r.Count && r[j].level >= lv) j++;
                    r.Reverse(i, j - i);
                    i = j;
                }
            }
            return r;
        }

        // ------------------------------------------------------------------ output
        static void Emit(StringBuilder sb, List<string> open, List<string> want, Item it)
        {
            int common = 0;
            while (common < open.Count && common < want.Count && open[common] == want[common]) common++;
            for (int k = open.Count - 1; k >= common; k--) sb.Append("</").Append(TagName(open[k])).Append('>');
            open.RemoveRange(common, open.Count - common);
            for (int k = common; k < want.Count; k++) { sb.Append(want[k]); open.Add(want[k]); }
            if (it.token != null) sb.Append(it.token); else sb.Append(it.c);
        }
    }
}
