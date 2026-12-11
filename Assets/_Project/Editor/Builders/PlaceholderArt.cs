using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AlDana.EditorTools
{
    /// <summary>
    /// Puts the HUD and market icons into the UI skin: the design icons (Art/UI/Icons, from P4) when imported,
    /// otherwise the placeholder icons made by Tools/art/make_placeholders.py.
    /// </summary>
    public static class PlaceholderArt
    {
        public const string DesignIcons = "Assets/_Project/Art/UI/Icons";
        public const string PlaceholderIcons = "Assets/_Project/Art/Placeholder/UI";

        public static void ApplyIcons(UISkin skin)
        {
            var merged = new SortedDictionary<string, Sprite>();
            foreach (var kv in SpriteSidecarPostprocessor.Folder(PlaceholderIcons)) merged[kv.Key] = kv.Value;
            foreach (var kv in SpriteSidecarPostprocessor.Folder(DesignIcons)) merged[kv.Key] = kv.Value;
            skin.icons = merged.Values.ToArray();
            // P4 kit, input glyphs and story panels (Tools/design/import_p4.py); empty lists keep the programmer art
            skin.kit = SpriteSidecarPostprocessor.Folder("Assets/_Project/Art/UI/Kit").Values.ToArray();
            skin.glyphs = SpriteSidecarPostprocessor.Folder("Assets/_Project/Art/UI/Glyphs").Values.ToArray();
            skin.storyCards = SpriteSidecarPostprocessor.Folder("Assets/_Project/Art/Story").Values.ToArray();
            EditorUtility.SetDirty(skin);
            Debug.Log($"[PlaceholderArt] {skin.icons.Length} icons, {skin.kit.Length} kit sprites, {skin.glyphs.Length} glyphs, {skin.storyCards.Length} story panels in the UI skin");
        }
    }
}
