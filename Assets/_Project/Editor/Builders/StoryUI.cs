using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlDana.EditorTools
{
    /// <summary>Builds the full-screen story player UI used by the intro (Game) and the victory story.</summary>
    public static class StoryUI
    {
        public static StoryPlayer Build(Transform canvasRoot, UISkin skin, string name)
        {
            var root = UIFactory.Stretch(canvasRoot, name);
            var cg = root.gameObject.AddComponent<CanvasGroup>();
            var black = root.gameObject.AddComponent<Image>();
            black.color = Palette.Sea80;
            black.raycastTarget = true;

            var card = UIFactory.Stretch(root, "CardBackground");
            var cardImg = UIFactory.Fill(card, Color.white, PlaceholderUI.SeaGradient, false);

            var stageMask = UIFactory.Stretch(root, "StageMask");
            stageMask.gameObject.AddComponent<RectMask2D>();
            var stage = UIFactory.Stretch(stageMask, "Stage");

            var band = UIFactory.Rect(root, "CaptionBand", new Vector2(0.5f, 0f), new Vector2(0, 120), new Vector2(1500, 140));
            var toast = UIFactory.KitSprite("ui_panel_toast");
            UIFactory.Fill(band, toast != null ? Color.white : Palette.UIPanel, toast != null ? toast : skin != null ? skin.panel : null);
            var caption = UIFactory.TextIn(band, "", 40, Palette.UIText, TextAlignmentOptions.Center);
            caption.name = "Caption";

            // a dark pill behind the skip hint: the P4 story panels are light at the top
            var pill = UIFactory.Panel(root, "SkipHintPill", new Vector2(1f, 1f), new Vector2(-40, -36), new Vector2(240, 60), Palette.UIPanel, new Vector2(1f, 1f), "ui_panel_toast");
            var hint = UIFactory.TextIn(pill, "Space  Skip", 26, Palette.UIGold, TextAlignmentOptions.Center, false, FontStyles.Bold);
            hint.name = "SkipHint";
            root.gameObject.AddComponent<RtlMirror>().targets = new[] { pill }; // the skip hint moves to the left in Arabic

            var player = root.gameObject.AddComponent<StoryPlayer>();
            player.stage = stage;
            player.canvasGroup = cg;
            player.caption = caption;
            player.skipHint = hint;
            player.cardBackground = cardImg;
            player.layerSprites = skin != null ? skin.storyCards : new Sprite[0];
            root.gameObject.SetActive(false);
            return player;
        }
    }
}
