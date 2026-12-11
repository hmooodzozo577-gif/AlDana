using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace AlDana.EditorTools
{
    /// <summary>
    /// P7 Arabic fonts: copies Readex Pro AD (Regular and Bold) and its OFL licence from DesignHandoff/P7 into
    /// Assets/_Project/Fonts, makes a dynamic TextMeshPro font asset for each, fills it with every character of
    /// P7 specs/localization/charset.txt and puts both in the UI skin. The copy in DesignHandoff is not changed.
    /// </summary>
    public static class ArabicFontImporter
    {
        public const string FontDir = "Assets/_Project/Fonts";
        static string P7 => Path.Combine(BalanceImporter.ProjectRoot, "DesignHandoff", "P7", "handoff");

        [MenuItem("Al-Dana/Import/Arabic Fonts (P7)")]
        public static void ImportMenu() => Import(PlaceholderUI.EnsureSkin());

        public static void Import(UISkin skin)
        {
            if (!Directory.Exists(P7)) { Debug.LogWarning("[ArabicFont] P7 not received"); return; }
            Directory.CreateDirectory(Path.Combine(BalanceImporter.ProjectRoot, FontDir));
            Copy("fonts/OFL.txt", "ReadexProAD-OFL.txt");
            string charsetPath = Path.Combine(P7, "specs", "localization", "charset.txt");
            string charset = File.Exists(charsetPath) ? File.ReadAllText(charsetPath).Replace("\r", "").Replace("\n", "") : "";
            skin.arabicFont = Make("ReadexProAD-Regular", charset);
            skin.arabicFontBold = Make("ReadexProAD-Bold", charset);
            // P7 fonts.json: Amiri Bold for Arabic titles, from the copy installed on this PC (P0 localCopies; the file
            // is kept in Assets/_Project/Fonts with its licence). It already has every presentation form.
            skin.arabicTitleFont = Make("Amiri-Bold", charset, 4096, false);
            // characters Readex Pro AD lacks (the arrows U+2190 and U+2192) come from the English font;
            // Amiri falls back to Readex Pro AD (P7), then to the English font
            foreach (var fa in new[] { skin.arabicFont, skin.arabicFontBold, skin.arabicTitleFont })
            {
                if (fa == null || TMP_Settings.defaultFontAsset == null) continue;
                var list = new System.Collections.Generic.List<TMP_FontAsset>();
                if (fa == skin.arabicTitleFont && skin.arabicFont != null) list.Add(skin.arabicFont);
                list.Add(TMP_Settings.defaultFontAsset);
                fa.fallbackFontAssetTable = list;
                EditorUtility.SetDirty(fa);
            }
            EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssets();
            Loc.Reset();
        }

        static void Copy(string rel, string name)
        {
            string src = Path.Combine(P7, rel);
            string dst = Path.Combine(BalanceImporter.ProjectRoot, FontDir, name);
            if (!File.Exists(src)) return;
            if (!File.Exists(dst) || new FileInfo(dst).Length != new FileInfo(src).Length) File.Copy(src, dst, true);
            AssetDatabase.ImportAsset(FontDir + "/" + name);
        }

        static TMP_FontAsset Make(string name, string charset, int atlas = 2048, bool fromP7 = true)
        {
            if (fromP7) Copy("fonts/" + name + ".ttf", name + ".ttf");
            else AssetDatabase.ImportAsset(FontDir + "/" + name + ".ttf");
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/" + name + ".ttf");
            if (font == null) { Debug.LogWarning("[ArabicFont] missing " + name); return null; }
            string path = FontDir + "/" + name + " SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing; // made once; delete the asset to make it again from a new charset
            var fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, atlas, atlas, AtlasPopulationMode.Dynamic, true);
            fa.name = name + " SDF";
            AssetDatabase.CreateAsset(fa, path);
            fa.atlasTextures[0].name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            fa.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            bool all = fa.TryAddCharacters(charset, out string missing);
            // atlases that a full page created while adding are saved with the asset too
            for (int i = 1; i < fa.atlasTextures.Length; i++)
            {
                fa.atlasTextures[i].name = name + " Atlas " + i;
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[i], fa);
            }
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ArabicFont] {name}: {fa.characterTable.Count} characters, {fa.atlasTextures.Length} atlas page(s)" +
                      (all ? "" : $", not in the font: {missing.Length} ({Codes(missing)})"));
            return fa;
        }

        static string Codes(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in s) sb.Append(((int)c).ToString("X4")).Append(' ');
            return sb.ToString().Trim();
        }
    }
}
