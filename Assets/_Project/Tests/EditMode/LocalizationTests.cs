using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace AlDana.Tests
{
    /// <summary>Arabic shaping, bidi order, the strings table and the language fallback (FR16).</summary>
    public class LocalizationTests
    {
        [TearDown]
        public void Restore()
        {
            Loc.Reset();
            Loc.OverrideArabicFont(null);
        }

        // ------------------------------------------------------------------ shaping
        [TestCase("ب", "ﺏ", TestName = "Shape_IsolatedBeh")]
        [TestCase("بيت", "ﺑﻴﺖ", TestName = "Shape_Bayt_InitialMedialFinal")]
        [TestCase("سلام", "ﺳﻼﻡ", TestName = "Shape_Salam_LamAlefLigature")]
        [TestCase("باب", "ﺑﺎﺏ", TestName = "Shape_Bab_AlefBreaksTheJoin")]
        [TestCase("لا", "ﻻ", TestName = "Shape_LamAlef_Isolated")]
        [TestCase("سلا", "ﺳﻼ", TestName = "Shape_LamAlef_Final")]
        [TestCase("الدانة", "ﺍﻟﺪﺍﻧﺔ", TestName = "Shape_AlDana")]
        [TestCase("مَرحبا", "ﻣَﺮﺣﺒﺎ", TestName = "Shape_Marhaba_TashkeelPassesThrough")]
        [TestCase("بـ", "ﺑـ", TestName = "Shape_Tatweel_Joins")]
        [TestCase("ماء", "ﻣﺎﺀ", TestName = "Shape_Hamza_NeverJoins")]
        [TestCase("لأن", "ﻷﻥ", TestName = "Shape_LamAlefHamza")]
        public void Shape(string input, string expected)
        {
            Assert.AreEqual(Hex(expected), Hex(ArabicShaper.Shape(input)));
        }

        [Test]
        public void Shape_LatinUnchanged()
        {
            const string s = "Breath restored 25 %";
            Assert.AreSame(s, ArabicShaper.Shape(s));
        }

        // ------------------------------------------------------------------ bidi
        [TestCase("ب 25", "ب 52", TestName = "Rtl_DigitsReadLeftToRight")]
        [TestCase("ب abc ت", "ب cba ت", TestName = "Rtl_LatinWordKeepsItsOrder")]
        [TestCase("ب Al-Dana ت", "ب anaD-lA ت", TestName = "Rtl_LatinPhraseWithHyphen")]
        [TestCase("ب 1,200 ت", "ب 002,1 ت", TestName = "Rtl_NumberWithSeparator")]
        [TestCase("ب 20% ت", "ب %02 ت", TestName = "Rtl_PercentStaysWithTheNumber")]
        [TestCase("(ب)", ")ب(", TestName = "Rtl_BracketsMirror")]
        [TestCase("ب Python (numpy) ت", "ب )ypmun( nohtyP ت", TestName = "Rtl_BracketsInLatinRunStayLatin")]
        [TestCase("TODO (needs)", ")sdeen( ODOT", TestName = "Rtl_LatinLineKeepsItsBrackets")]
        [TestCase("ب (ت) Space", "ب )ت( ecapS", TestName = "Rtl_BracketsAroundArabicMirror")]
        [TestCase("ب\n25", "ب\n52", TestName = "Rtl_EachLineAlone")]
        // P7 number groups: a sign, ratio, time or percent reads as one left-to-right unit
        [TestCase("ب +120 ت", "ب 021+ ت", TestName = "Rtl_SignedNumberIsOneUnit")]
        [TestCase("ب 2 / 3 ت", "ب 3 / 2 ت", TestName = "Rtl_RatioIsOneUnit")]
        [TestCase("ب 25 % ت", "ب % 52 ت", TestName = "Rtl_SpacedPercentIsOneUnit")]
        [TestCase("ب ×1.5 ت", "ب 5.1× ت", TestName = "Rtl_MultiplierIsOneUnit")]
        [TestCase("ب 1:30 ت", "ب 03:1 ت", TestName = "Rtl_TimeIsOneUnit")]
        [TestCase("ب Unity 6000.3.25f1 ت", "ب 1f52.3.0006 ytinU ت", TestName = "Rtl_VersionInsideLatinRun")]
        public void ForRtlLayout(string input, string expected)
        {
            Assert.AreEqual(expected, ArabicBidi.ForRtlLayout(input));
        }

        [Test]
        public void Rtl_TagsFollowTheirCharacters()
        {
            Assert.AreEqual("<color=#FFE29A>ب</color> 52", ArabicBidi.ForRtlLayout("<color=#FFE29A>ب</color> 25"));
            Assert.AreEqual("ب <size=70%>52</size>", ArabicBidi.ForRtlLayout("ب <size=70%>25</size>"));
        }

        [Test]
        public void Ltr_ArabicWordIsReversedForDisplay()
        {
            Assert.AreEqual("Pearl تب!", ArabicBidi.Visual("Pearl بت!", false));
        }

        [Test]
        public void TextMeshPro_RightToLeftLaysOutFromTheRight()
        {
            // the assumption ForRtlLayout rests on: with isRightToLeftText the first character is drawn rightmost
            var go = new GameObject("rtl");
            try
            {
                var t = go.AddComponent<TextMeshPro>();
                t.isRightToLeftText = true;
                t.text = "ab";
                t.ForceMeshUpdate();
                Assert.Greater(t.textInfo.characterInfo[0].origin, t.textInfo.characterInfo[1].origin);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void MirrorAlignment_SwapsLeftAndRightOnly()
        {
            Assert.AreEqual(TextAlignmentOptions.TopRight, ArabicText.MirrorAlignment(TextAlignmentOptions.TopLeft));
            Assert.AreEqual(TextAlignmentOptions.Left, ArabicText.MirrorAlignment(TextAlignmentOptions.Right));
            Assert.AreEqual(TextAlignmentOptions.Center, ArabicText.MirrorAlignment(TextAlignmentOptions.Center));
        }

        // ------------------------------------------------------------------ table and fallback
        [Test]
        public void Language_ArabicNeedsTextAndFont()
        {
            Loc.LoadTable("{\"a\":{\"en\":\"Pearl\",\"ar\":\"لؤلؤة\"},\"b\":{\"en\":\"Boat\",\"ar\":\"\"}}");
            Loc.UseForThisRun(Language.Arabic);
            Loc.OverrideArabicFont(false);
            Assert.AreEqual("Pearl", Loc.T("a"), "no Arabic font: English");
            Loc.OverrideArabicFont(true);
            Assert.AreEqual("لؤلؤة", Loc.T("a"));
            Assert.AreEqual("Boat", Loc.T("b"), "empty Arabic falls back to English");
            Assert.AreEqual("fallback", Loc.T("missing", "fallback"));
            Loc.UseForThisRun(Language.English);
            Assert.AreEqual("Pearl", Loc.T("a"));
        }

        [Test]
        public void Language_FormatKeepsWesternDigits()
        {
            Loc.LoadTable("{\"p\":{\"en\":\"{0} rupees\",\"ar\":\"{0} روبية\"}}");
            Loc.UseForThisRun(Language.Arabic);
            Loc.OverrideArabicFont(true);
            Assert.AreEqual("1200 روبية", Loc.F("p", 1200));
        }

        [Test]
        public void StringsTable_IsCompleteAndConsistent()
        {
            string json = File.ReadAllText(Path.Combine(EditorTools.BalanceImporter.SpecDir, "strings.json"));
            int total = 0, arabic = 0;
            var problems = StringsCheck.Problems(json, ref total, ref arabic);
            Assert.IsEmpty(problems, string.Join("\n", problems));
            Assert.Greater(total, 100);
        }

        [Test]
        public void StringsTable_HasEveryIdTheCodeUses()
        {
            string json = File.ReadAllText(Path.Combine(EditorTools.BalanceImporter.SpecDir, "strings.json"));
            var ids = new HashSet<string>(MiniJson.ParseObject(json).Keys);
            var used = new Regex("\"((?:menu|common|howto|settings|credits|end|pause|hud|boat|popup|faint|zone|pearl|story|key|lang|unit)\\.[a-z0-9_.]+)\"");
            var missing = new List<string>();
            foreach (var file in Directory.GetFiles(Path.Combine(Application.dataPath, "_Project"), "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains("Tests")) continue;
                foreach (Match m in used.Matches(File.ReadAllText(file)))
                    if (!m.Groups[1].Value.EndsWith(".") && !Regex.IsMatch(m.Groups[1].Value, @"\.(json|txt|png|wav|anim|asset|unity)$") && !ids.Contains(m.Groups[1].Value)) missing.Add(Path.GetFileName(file) + ": " + m.Groups[1].Value);
            }
            Assert.IsEmpty(missing, string.Join("\n", missing));
        }

        static string Hex(string s)
        {
            var parts = new List<string>();
            foreach (var c in s) parts.Add(((int)c).ToString("X4"));
            return string.Join(" ", parts);
        }
    }
}
