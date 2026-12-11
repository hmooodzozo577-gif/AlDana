using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AlDana.EditorTools
{
    /// <summary>
    /// Imports rasterised art (Tools/rasterize_svgs.py) with the settings in its &lt;name&gt;.sprite.json sidecar:
    /// pixels per unit (B1: 200 for sprites, 100 for parallax and UI), the pivot taken from the SVG origin, and the
    /// 9-slice border. Applies to PNGs under Assets/_Project/Art/ that have a sidecar.
    /// </summary>
    public class SpriteSidecarPostprocessor : AssetPostprocessor
    {
        public static string SidecarPath(string pngPath) => Path.ChangeExtension(pngPath, null) + ".sprite.json";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/_Project/Art/")) return;
            string side = SidecarPath(assetPath);
            if (!File.Exists(side)) return;
            context.DependsOnSourceAsset(side);
            var j = MiniJson.ParseObject(File.ReadAllText(side));
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = j.F("ppu", 200f);
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 4096;

            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            s.spriteAlignment = (int)SpriteAlignment.Custom;
            var pv = j.Arr("pivot");
            s.spritePivot = pv != null && pv.Count == 2 ? new Vector2((float)(double)pv[0], (float)(double)pv[1]) : new Vector2(0.5f, 0.5f);
            ti.SetTextureSettings(s);

            var border = j.Arr("border");
            ti.spriteBorder = border != null && border.Count == 4
                ? new Vector4((float)(double)border[0], (float)(double)border[1], (float)(double)border[2], (float)(double)border[3])
                : Vector4.zero;
        }

        /// <summary>Loads a sprite by its path under Assets/_Project/Art without the extension.</summary>
        public static Sprite Load(string artRelativePathNoExt)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/" + artRelativePathNoExt + ".png");
        }

        /// <summary>All sprites in a folder (non-recursive), by file name.</summary>
        public static Dictionary<string, Sprite> Folder(string assetFolder)
        {
            var d = new Dictionary<string, Sprite>();
            if (!AssetDatabase.IsValidFolder(assetFolder)) return d;
            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { assetFolder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetDirectoryName(p).Replace('\\', '/') != assetFolder) continue;
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                if (sp != null) d[Path.GetFileNameWithoutExtension(p)] = sp;
            }
            return d;
        }
    }
}
