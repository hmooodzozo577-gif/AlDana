using UnityEditor;
using UnityEngine;

namespace AlDana.EditorTools
{
    /// <summary>
    /// Links the P0 brand sprites (rasterised by Tools/design/import_p0.py into Art/UI/Brand) into the UI skin and
    /// sets the Windows app icon. Missing files leave the placeholder text logo and the default icon in place.
    /// </summary>
    public static class BrandImporter
    {
        public const string BrandDir = "Assets/_Project/Art/UI/Brand";

        public static void Apply(UISkin skin)
        {
            AssetDatabase.ImportAsset(BrandDir, ImportAssetOptions.ImportRecursive);
            var logo = AssetDatabase.LoadAssetAtPath<Sprite>(BrandDir + "/logo_light.png");
            var key = AssetDatabase.LoadAssetAtPath<Sprite>(BrandDir + "/keyart_main.png");
            if (logo != null) skin.logoLight = logo;
            if (key != null) skin.keyArt = key;
            EditorUtility.SetDirty(skin);

            var big = AssetDatabase.LoadAssetAtPath<Texture2D>(BrandDir + "/icon_app_512.png");
            var small = AssetDatabase.LoadAssetAtPath<Texture2D>(BrandDir + "/icon_app_small_48.png");
            if (big != null)
            {
                var sizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Standalone);
                var icons = new Texture2D[sizes.Length];
                for (int i = 0; i < sizes.Length; i++) icons[i] = sizes[i] <= 48 && small != null ? small : big;
                PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Standalone, icons);
                PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { big });
            }
            Debug.Log($"[Brand] logo={(logo != null)} keyart={(key != null)} icon={(big != null)}");
        }
    }
}
