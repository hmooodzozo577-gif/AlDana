using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace AlDana.EditorTools
{
    /// <summary>
    /// Programmer-art UI sprites (rounded panel, button, circle, sea gradient) and the UISkin asset (7.4).
    /// Replaced by the P4 UI kit when it is imported; the skin keeps the same slots.
    /// </summary>
    public static class PlaceholderUI
    {
        public const string Dir = "Assets/_Project/Art/UI/Placeholder";
        public const string SkinPath = "Assets/_Project/Data/UISkin.asset";

        public static UISkin EnsureSkin()
        {
            Directory.CreateDirectory(Dir);
            var panel = Rounded("ui_panel", 64, 18, new Vector4(22, 22, 22, 22));
            var button = Rounded("ui_button", 64, 22, new Vector4(24, 24, 24, 24));
            var bar = Rounded("ui_bar", 32, 15, new Vector4(15, 15, 15, 15));
            var circle = Rounded("ui_circle", 128, 63.5f, Vector4.zero);
            Gradient("ui_bg_sea", 4, 512);

            var skin = AssetDatabase.LoadAssetAtPath<UISkin>(SkinPath);
            if (skin == null)
            {
                skin = ScriptableObject.CreateInstance<UISkin>();
                AssetDatabase.CreateAsset(skin, SkinPath);
            }
            if (skin.panel == null) skin.panel = panel;
            if (skin.button == null) skin.button = button;
            if (skin.roundedBar == null) skin.roundedBar = bar;
            if (skin.circle == null) skin.circle = circle;
            var font = TMP_Settings.defaultFontAsset;
            if (font == null) font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (skin.displayFont == null) skin.displayFont = font;
            if (skin.bodyFont == null) skin.bodyFont = font;
            EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssets();
            return skin;
        }

        public static Sprite SeaGradient => AssetDatabase.LoadAssetAtPath<Sprite>(Dir + "/ui_bg_sea.png");

        static Sprite Rounded(string name, int size, float radius, Vector4 border)
        {
            string path = $"{Dir}/{name}.png";
            if (!File.Exists(path))
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                float c = (size - 1) / 2f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // signed distance to a rounded square filling the texture
                    float dx = Mathf.Max(Mathf.Abs(x - c) - (c - radius), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y - c) - (c - radius), 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float a = Mathf.Clamp01(0.5f - d);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
            }
            Configure(path, border);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void Gradient(string name, int w, int h)
        {
            string path = $"{Dir}/{name}.png";
            if (!File.Exists(path))
            {
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                for (int y = 0; y < h; y++)
                {
                    // top of the image = surface, bottom = 80 m
                    float metres = (1f - y / (float)(h - 1)) * 80f;
                    var col = Palette.SeaAtDepth(metres);
                    for (int x = 0; x < w; x++) tex.SetPixel(x, y, col);
                }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
            }
            Configure(path, Vector4.zero);
        }

        static void Configure(string path, Vector4 border)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            bool changed = ti.textureType != TextureImporterType.Sprite || ti.spriteBorder != border;
            if (!changed) return;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spriteBorder = border;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }
    }
}
