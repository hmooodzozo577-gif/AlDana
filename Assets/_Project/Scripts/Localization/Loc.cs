using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace AlDana
{
    public enum Language { English = 0, Arabic = 1 }

    /// <summary>
    /// Localization (English and Arabic). Every player-facing text comes from the strings table
    /// Tools/data/strings.json, imported into GameDatabase.strings: { "&lt;string_id&gt;": { "en": "...", "ar": "..." } }.
    /// The language is saved with PlayerPrefs (default Arabic). An empty Arabic string falls back to English, and
    /// so does all text while no font with Arabic letters is available (Arabic would show as empty boxes).
    /// Strings use {0}, {1} for values (formatted with the invariant culture, so digits stay Western) and
    /// {name} tokens filled by TokenText. ArabicText shapes and orders the result on screen.
    /// </summary>
    public static class Loc
    {
        public static event Action Changed;

        struct Entry { public string en, ar; }

        static Dictionary<string, Entry> table;
        static Language? current;
        static bool? arabicFont;

        public static Language Current
        {
            get
            {
                if (current == null) current = SaveService.Language;
                return current.Value;
            }
        }

        /// <summary>Arabic is shown only when it is chosen and a font can draw it.</summary>
        public static bool UseArabic => Current == Language.Arabic && ArabicFontReady;

        public static bool ArabicFontReady
        {
            get
            {
                if (arabicFont == null) arabicFont = FindArabicFont();
                return arabicFont.Value;
            }
        }

        public static void SetLanguage(Language lang)
        {
            SaveService.Language = lang;
            SaveService.Flush();
            current = lang;
            Changed?.Invoke();
        }

        /// <summary>Shows this language without saving it (QA runs with -qa-lang).</summary>
        public static void UseForThisRun(Language lang)
        {
            current = lang;
            Changed?.Invoke();
        }

        /// <summary>Forgets the cached language, font check and table (tests, and after a reimport).</summary>
        public static void Reset()
        {
            current = null;
            arabicFont = null;
            table = null;
        }

        /// <summary>Uses this table instead of the imported one (tests).</summary>
        public static void LoadTable(string json)
        {
            table = Parse(json);
        }

        /// <summary>Forces the font check result (tests).</summary>
        public static void OverrideArabicFont(bool? ready) => arabicFont = ready;

        public static bool Has(string id) => id != null && Table.ContainsKey(id);

        /// <summary>The text for an id in the current language, or the English when the Arabic is empty.</summary>
        public static string T(string id) => T(id, null);

        /// <summary>As T(id), with a fallback for ids that are not in the table (data-driven text).</summary>
        public static string T(string id, string fallback)
        {
            if (id != null && Table.TryGetValue(id, out var e))
            {
                if (UseArabic && !string.IsNullOrEmpty(e.ar)) return e.ar;
                if (!string.IsNullOrEmpty(e.en)) return e.en;
            }
            return fallback ?? id ?? "";
        }

        public static string English(string id) => id != null && Table.TryGetValue(id, out var e) ? e.en : id;

        public static string Arabic(string id) => id != null && Table.TryGetValue(id, out var e) ? e.ar : null;

        public static string F(string id, params object[] args)
        {
            string s = T(id);
            try { return string.Format(CultureInfo.InvariantCulture, s, args); }
            catch (FormatException) { return s; }
        }

        public static IEnumerable<string> Ids => Table.Keys;

        /// <summary>The name of a language as its speakers write it (Arabic in Latin letters until the font exists).</summary>
        public static string LanguageName(Language l) =>
            l == Language.English ? "English" : ArabicFontReady ? (Arabic("lang.arabic") ?? "Arabic") : English("lang.arabic") ?? "Arabic";

        static Dictionary<string, Entry> Table
        {
            get
            {
                if (table == null)
                {
                    var db = GameDatabase.Load();
                    table = db != null && db.strings != null ? Parse(db.strings.text) : new Dictionary<string, Entry>();
                }
                return table;
            }
        }

        static Dictionary<string, Entry> Parse(string json)
        {
            var t = new Dictionary<string, Entry>();
            if (string.IsNullOrEmpty(json)) return t;
            foreach (var kv in MiniJson.ParseObject(json))
                if (kv.Value is Dictionary<string, object> d)
                    t[kv.Key] = new Entry { en = d.Str("en", ""), ar = d.Str("ar", "") };
            return t;
        }

        /// <summary>The Arabic font of the UI skin (P7 Readex Pro AD), bold or regular, or Amiri Bold for a title;
        /// null when not imported.</summary>
        public static TMP_FontAsset ArabicFont(bool bold, bool title = false)
        {
            var db = GameDatabase.Load();
            var skin = db != null ? db.ui : null;
            if (skin == null) return null;
            if (title && skin.arabicTitleFont != null) return skin.arabicTitleFont;
            return bold && skin.arabicFontBold != null ? skin.arabicFontBold : skin.arabicFont;
        }

        /// <summary>The Arabic font can draw shaped Arabic (alef, beh, lam-alef presentation forms).</summary>
        static bool FindArabicFont()
        {
            var font = ArabicFont(false);
            if (font == null) return false;
            foreach (char c in "ﺍﺑﻻ")
                if (!font.HasCharacter(c, true, true)) return false;
            return true;
        }
    }
}
