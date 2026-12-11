using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlDana.EditorTools
{
    /// <summary>
    /// Generates the menu and end scenes (MainMenu, HowToPlay, Settings, Credits, GameOver, Victory) from code,
    /// and sets the build order (7.2). The Game scene comes from GameSceneBuilder.
    /// </summary>
    public static class SceneBuilder
    {
        public const string SceneDir = "Assets/_Project/Scenes";
        static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        public static string ScenePath(SceneId id) => $"{SceneDir}/{id}.unity";

        public static void BuildShellScenes(UISkin skin)
        {
            Directory.CreateDirectory(SceneDir);
            UIFactory.Skin = skin;
            BuildMainMenu(skin);
            BuildHowToPlay();
            BuildSettings();
            BuildCredits();
            BuildEnd(false, skin);
            BuildEnd(true, skin);
        }

        public static void SetBuildOrder()
        {
            var list = new List<EditorBuildSettingsScene>();
            foreach (SceneId id in System.Enum.GetValues(typeof(SceneId)))
                list.Add(new EditorBuildSettingsScene(ScenePath(id), true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ------------------------------------------------------------------ shared
        public class Shell
        {
            public Scene scene;
            public Canvas canvas;
            public ShellScene shell;
            public RectTransform root;
        }

        public static Shell NewShell(SceneId id, string music, bool background = true)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Sea80;
            camGo.transform.position = new Vector3(0, 0, -10);

            var canvas = UIFactory.NewCanvas("Canvas", id == SceneId.HowToPlay ? 3000 : 0);
            if (background)
            {
                var bg = UIFactory.Stretch(canvas.transform, "Background");
                var img = UIFactory.Fill(bg, Color.white, PlaceholderUI.SeaGradient, false);
                img.name = "Background";
            }
            var es = UIFactory.NewEventSystem();
            var shellGo = new GameObject("Shell");
            var shell = shellGo.AddComponent<ShellScene>();
            shell.music = music;
            shell.sceneCamera = cam;
            shell.eventSystem = es;
            return new Shell { scene = scene, canvas = canvas, shell = shell, root = (RectTransform)canvas.transform };
        }

        public static void Save(Shell s, SceneId id)
        {
            EditorSceneManager.MarkSceneDirty(s.scene);
            EditorSceneManager.SaveScene(s.scene, ScenePath(id));
        }

        static TextMeshProUGUI Title(Transform parent, string text, float y, float size = 96f)
        {
            var t = UIFactory.Text(parent, "Title", text, size, Palette.UIText, TextAlignmentOptions.Center, true, FontStyles.Bold);
            var rt = (RectTransform)t.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0, y);
            rt.sizeDelta = new Vector2(1600, 130);
            t.characterSpacing = 8f;
            ArabicText.MarkTitle(t);
            return t;
        }

        static Button BackButton(Transform parent)
        {
            return UIFactory.Button(parent, "Button_Back", "common.back", new Vector2(0.5f, 0f), new Vector2(0, 110), new Vector2(320, 84));
        }

        /// <summary>A left-to-right scrim (#04182A from 62 % to 0) written once to Art/Generated/menu_scrim.png.</summary>
        static Sprite ScrimSprite()
        {
            const string path = "Assets/_Project/Art/Generated/menu_scrim.png";
            var tex = new Texture2D(256, 4, TextureFormat.RGBA32, false);
            var c = Palette.Hex("#04182A");
            for (int x = 0; x < 256; x++)
            {
                float k = x / 255f;
                float a = 0.62f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, k)));
                for (int y = 0; y < 4; y++) tex.SetPixel(x, y, new Color(c.r, c.g, c.b, a));
            }
            System.IO.Directory.CreateDirectory("Assets/_Project/Art/Generated");
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ------------------------------------------------------------------ MainMenu
        static void BuildMainMenu(UISkin skin)
        {
            var s = NewShell(SceneId.MainMenu, "mus_menu");
            var root = s.root;
            if (skin.keyArt != null)
            {
                var art = UIFactory.Stretch(root, "KeyArt");
                var img = UIFactory.Fill(art, Color.white, skin.keyArt, false);
                img.preserveAspect = false;
                // bug B010: the flat half-screen shade ended in a hard edge; a gradient that fades out to the right
                var shade = UIFactory.Rect(root, "LeftShade", new Vector2(0f, 0.5f), new Vector2(0, 0), new Vector2(1100, 1080), new Vector2(0f, 0.5f));
                UIFactory.Fill(shade, Color.white, ScrimSprite(), false);
            }

            var logoArea = UIFactory.Rect(root, "Logo", new Vector2(0f, 1f), new Vector2(110, -90), new Vector2(760, 300), new Vector2(0f, 1f));
            if (skin.logoLight != null)
            {
                // the P0 lockup is 700 x 567; keep it above the first button (top edge at y = -427)
                logoArea.anchoredPosition = new Vector2(120, -48);
                logoArea.sizeDelta = new Vector2(452, 366);
                var li = UIFactory.Fill(logoArea, Color.white, skin.logoLight, false);
                li.preserveAspect = true;
            }
            else
            {
                var t = UIFactory.Text(logoArea, "Wordmark", "menu.wordmark", 150, Palette.UIText, TextAlignmentOptions.Left, true, FontStyles.Bold);
                var trt = (RectTransform)t.transform;
                trt.anchorMin = new Vector2(0, 0.42f); trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
                t.characterSpacing = 10;
                t.textWrappingMode = TextWrappingModes.NoWrap; // bug B004: the wordmark wrapped onto two lines
                t.enableAutoSizing = true; t.fontSizeMin = 60; t.fontSizeMax = 150;
                var sub = UIFactory.Text(logoArea, "Subtitle", "menu.subtitle", 44, Palette.UIGold, TextAlignmentOptions.Left, true, FontStyles.Bold);
                var srt = (RectTransform)sub.transform;
                srt.anchorMin = Vector2.zero; srt.anchorMax = new Vector2(1, 0.42f); srt.offsetMin = srt.offsetMax = Vector2.zero;
                sub.characterSpacing = 14;
            }

            string[] names = { "Play", "HowToPlay", "Settings", "Credits", "Quit" };
            string[] labels = { "menu.play", "menu.how_to_play", "menu.settings", "menu.credits", "menu.quit" };
            var buttons = new Button[names.Length];
            for (int i = 0; i < names.Length; i++)
                buttons[i] = UIFactory.Button(root, "Button_" + names[i], labels[i], new Vector2(0f, 1f), new Vector2(110 + 230, -470 - i * 104), new Vector2(460, 86), i == 0, i == 0 ? 40 : 32);

            var best = UIFactory.Text(root, "BestScore", "BEST SCORE  0", 32, Palette.UIGold, TextAlignmentOptions.Left, true, FontStyles.Bold);
            var brt = (RectTransform)best.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0f, 0f);
            brt.pivot = new Vector2(0f, 0f);
            brt.anchoredPosition = new Vector2(112, 70);
            brt.sizeDelta = new Vector2(700, 50);

            var tag = UIFactory.Text(root, "Tagline", "menu.tagline", 30, Palette.UIText, TextAlignmentOptions.Right, false, FontStyles.Italic);
            var trt2 = (RectTransform)tag.transform;
            // bug B010: at the bottom right the tagline crossed the clam in the key art; the top right is open sky
            trt2.anchorMin = trt2.anchorMax = new Vector2(1f, 1f);
            trt2.pivot = new Vector2(1f, 1f);
            trt2.anchoredPosition = new Vector2(-80, -185); // below the sun, above the coast
            trt2.sizeDelta = new Vector2(1000, 50);

            var c = new GameObject("MainMenu").AddComponent<MainMenuController>();
            c.play = buttons[0]; c.howToPlay = buttons[1]; c.settings = buttons[2]; c.credits = buttons[3]; c.quit = buttons[4];
            c.bestScore = best;
            // the language switch, top right: shows the language it switches to (P7)
            var lang = UIFactory.Button(root, "Button_Language", "English", new Vector2(1f, 1f), new Vector2(-170, -70), new Vector2(240, 70), false, 30);
            lang.gameObject.AddComponent<LanguageButton>().showOther = true;
            // P7 Arabic main menu: logo, buttons and best score on the right, the switch top left, the key art mirrored
            var mm = root.gameObject.AddComponent<RtlMirror>();
            var moved = new List<RectTransform> { logoArea, brt, trt2, (RectTransform)lang.transform };
            foreach (var b in buttons) moved.Add((RectTransform)b.transform);
            mm.targets = moved.ToArray();
            var flips = new List<RectTransform>();
            foreach (var n in new[] { "KeyArt", "LeftShade" }) if (root.Find(n) is RectTransform f) flips.Add(f);
            mm.flip = flips.ToArray();
            s.shell.firstSelected = buttons[0].gameObject;
            Save(s, SceneId.MainMenu);
        }

        // ------------------------------------------------------------------ HowToPlay
        /// <summary>How to Play cards: heading and body string ids (the texts are in Tools/data/strings.json).</summary>
        public static readonly string[] HowToCards =
        {
            "howto.card1.title", "howto.card1.body",
            "howto.card2.title", "howto.card2.body",
            "howto.card3.title", "howto.card3.body",
        };

        /// <summary>What each How to Play card shows in its illustration slot: P4 glyphs (glyph_*) and icons (icon_*).</summary>
        static readonly string[][] HowToArt =
        {
            new[] { "glyph_key_w", "glyph_key_a", "glyph_key_s", "glyph_key_d", "glyph_key_space", "glyph_pad_lstick", "glyph_pad_south" },
            new[] { "icon_breath", "icon_heart_full", "icon_heart_full", "icon_heart_full" },
            new[] { "icon_pearl_small", "icon_pearl_large", "icon_pearl_rare", "icon_coin", "icon_al_dana" },
        };

        static void IllustrationRow(RectTransform slot, string[] ids)
        {
            var skin = UIFactory.Skin;
            if (skin == null) return;
            var sprites = new List<Sprite>();
            foreach (var id in ids)
            {
                var sp = id.StartsWith("glyph_") ? skin.Glyph(id) : skin.Icon(id);
                if (sp != null) sprites.Add(sp);
            }
            if (sprites.Count == 0) return;
            const float gap = 10f;
            float size = Mathf.Min(64f, (slot.sizeDelta.x - 20f - gap * (sprites.Count - 1)) / sprites.Count);
            float w = sprites.Count * size + (sprites.Count - 1) * gap;
            for (int k = 0; k < sprites.Count; k++)
            {
                var rt = UIFactory.Rect(slot, "Art_" + sprites[k].name, new Vector2(0.5f, 0.5f), new Vector2(-w * 0.5f + size * 0.5f + k * (size + gap), 0f), new Vector2(size, size));
                var img = UIFactory.Fill(rt, Color.white, sprites[k], false);
                img.preserveAspect = true;
            }
        }

        static void BuildHowToPlay()
        {
            var s = NewShell(SceneId.HowToPlay, "mus_menu");
            Title(s.root, "howto.title", -90);
            var cards = new List<RectTransform>();
            for (int i = 0; i < 3; i++)
            {
                var card = UIFactory.Panel(s.root, "Card_" + (i + 1), Center, new Vector2(-580 + i * 580, 10), new Vector2(540, 700));
                var head = UIFactory.Text(card, "Heading", HowToCards[i * 2], 38, Palette.UIGold, TextAlignmentOptions.Center, true, FontStyles.Bold);
                var hrt = (RectTransform)head.transform;
                hrt.anchorMin = new Vector2(0, 1); hrt.anchorMax = new Vector2(1, 1); hrt.pivot = new Vector2(0.5f, 1);
                hrt.anchoredPosition = new Vector2(0, -36); hrt.sizeDelta = new Vector2(-40, 60);
                var illus = UIFactory.Rect(card, "Illustration", new Vector2(0.5f, 1f), new Vector2(0, -190), new Vector2(460, 180));
                UIFactory.Fill(illus, Palette.Hex("#0B2E4A", 0.6f), UIFactory.Skin != null ? UIFactory.Skin.panel : null);
                IllustrationRow(illus, HowToArt[i]);
                var body = UIFactory.Text(card, "Body", HowToCards[i * 2 + 1], 25, Palette.UIText, TextAlignmentOptions.TopLeft);
                var brt = (RectTransform)body.transform;
                brt.anchorMin = new Vector2(0, 0); brt.anchorMax = new Vector2(1, 1);
                brt.offsetMin = new Vector2(34, 30); brt.offsetMax = new Vector2(-34, -300);
                body.lineSpacing = 4;
                LocText.Attach(body, HowToCards[i * 2 + 1], true);
                cards.Add((RectTransform)card.transform);
            }
            s.root.gameObject.AddComponent<RtlMirror>().targets = cards.ToArray(); // the first card on the right in Arabic
            var back = BackButton(s.root);
            var c = new GameObject("HowToPlay").AddComponent<BackButtonController>();
            c.shell = s.shell; c.back = back;
            s.shell.firstSelected = back.gameObject;
            Save(s, SceneId.HowToPlay);
        }

        // ------------------------------------------------------------------ Settings
        static void BuildSettings()
        {
            var s = NewShell(SceneId.Settings, "mus_menu");
            Title(s.root, "settings.title", -90);
            var panel = UIFactory.Panel(s.root, "Panel", Center, new Vector2(0, 20), new Vector2(1100, 740));
            string[] rows = { "settings.master", "settings.music", "settings.sfx", "settings.fullscreen", "settings.resolution", "settings.tips", "settings.language" };
            var mirror = new List<RectTransform>();
            var c = new GameObject("Settings").AddComponent<SettingsController>();
            c.shell = s.shell;
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 300 - i * 96;
                var label = UIFactory.Text(panel, "Label_" + i, rows[i], 32, Palette.UIText, TextAlignmentOptions.Left);
                var lrt = (RectTransform)label.transform;
                lrt.anchorMin = lrt.anchorMax = Center; lrt.pivot = new Vector2(0, 0.5f);
                lrt.anchoredPosition = new Vector2(-480, y); lrt.sizeDelta = new Vector2(420, 60);
                mirror.Add(lrt);
                switch (i)
                {
                    case 0: c.master = UIFactory.Slider(panel, "Slider_Master", Center, new Vector2(210, y), new Vector2(480, 26)); break;
                    case 1: c.music = UIFactory.Slider(panel, "Slider_Music", Center, new Vector2(210, y), new Vector2(480, 26)); break;
                    case 2: c.sfx = UIFactory.Slider(panel, "Slider_Sfx", Center, new Vector2(210, y), new Vector2(480, 26)); break;
                    case 3: c.fullscreen = UIFactory.Toggle(panel, "Toggle_Fullscreen", Center, new Vector2(-6, y), 52); break;
                    case 4: c.resolution = UIFactory.Dropdown(panel, "Dropdown_Resolution", Center, new Vector2(210, y), new Vector2(480, 60)); break;
                    case 5: c.tips = UIFactory.Toggle(panel, "Toggle_Tips", Center, new Vector2(-6, y), 52); break;
                    case 6:
                        // P7: a two-segment switch, العربية | English; the chosen one is gold. Arabic is the left segment
                        // here, so the mirrored Arabic layout shows it on the right.
                        c.language = Segment(panel, "Button_Lang_Arabic", Language.Arabic, new Vector2(90, y));
                        Segment(panel, "Button_Lang_English", Language.English, new Vector2(330, y));
                        break;
                }
            }
            foreach (Transform ch in panel.transform)
                if (ch.name.StartsWith("Slider_") || ch.name.StartsWith("Toggle_") || ch.name.StartsWith("Dropdown_") || ch.name.StartsWith("Button_"))
                    mirror.Add((RectTransform)ch);
            panel.gameObject.AddComponent<RtlMirror>().targets = mirror.ToArray(); // labels right, controls left in Arabic
            c.back = BackButton(s.root);
            s.shell.firstSelected = c.master.gameObject;
            Save(s, SceneId.Settings);
        }

        static Button Segment(Transform panel, string name, Language lang, Vector2 pos)
        {
            var b = UIFactory.Button(panel, name, lang == Language.Arabic ? "Arabic" : "English", Center, pos, new Vector2(236, 64), false, 30);
            var lb = b.gameObject.AddComponent<LanguageButton>();
            lb.segment = true;
            lb.language = lang;
            lb.chosenSprite = UIFactory.KitSprite("ui_button_primary_normal");
            lb.chosenHover = UIFactory.KitSprite("ui_button_primary_hover");
            lb.otherSprite = UIFactory.KitSprite("ui_button_secondary_normal");
            lb.otherHover = UIFactory.KitSprite("ui_button_secondary_hover");
            return b;
        }

        // ------------------------------------------------------------------ Credits
        const string CreditsTools = "Unity 6000.3.25f1 · Universal Render Pipeline (2D Renderer) · Input System · TextMeshPro\n" +
                                    "{@credits.tools.synth}";

        /// <summary>The credits in English, as the scene file holds them (the language is applied at run time).</summary>
        public static string CreditsText() =>
            LocText.EnglishIds(Loc.English("credits.body").Replace("{team}", CreditsData.TeamBlock()).Replace("{tools}", CreditsTools).Replace("{licences}", CreditsData.LicenceBlock()));

        static void BuildCredits()
        {
            var s = NewShell(SceneId.Credits, "mus_menu");
            Title(s.root, "credits.title", -90);
            var panel = UIFactory.Panel(s.root, "Panel", Center, new Vector2(0, 20), new Vector2(1400, 700));
            var t = UIFactory.Text(panel, "CreditsText", "", 28, Palette.UIText, TextAlignmentOptions.Top);
            var loc = t.gameObject.AddComponent<LocText>();
            loc.argNames = new[] { "team", "tools", "licences" };
            loc.argValues = new[] { CreditsData.TeamBlock(), CreditsTools, CreditsData.LicenceBlock() };
            LocText.Attach(t, "credits.body");
            var rt = (RectTransform)t.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(50, 40); rt.offsetMax = new Vector2(-50, -40);
            var back = BackButton(s.root);
            var c = new GameObject("Credits").AddComponent<BackButtonController>();
            c.shell = s.shell; c.back = back;
            s.shell.firstSelected = back.gameObject;
            Save(s, SceneId.Credits);
        }

        // ------------------------------------------------------------------ GameOver and Victory
        static void BuildEnd(bool victory, UISkin skin)
        {
            var id = victory ? SceneId.Victory : SceneId.GameOver;
            var s = NewShell(id, victory ? "mus_boat" : "mus_menu");
            var results = UIFactory.Stretch(s.root, "Results");
            var title = Title(results, victory ? "end.victory_title" : "end.gameover_title", -80, victory ? 120 : 96);
            title.color = victory ? Palette.DanaGlow : Palette.UIText;
            if (victory)
            {
                var glow = UIFactory.Rect(results, "PearlGlow", new Vector2(0.5f, 1f), new Vector2(0, -290), new Vector2(240, 240));
                UIFactory.Fill(glow, Palette.Hex("#FFE29A", 0.35f), skin.circle, false);
                var pearl = UIFactory.Rect(glow, "Pearl", Center, Vector2.zero, new Vector2(120, 120));
                UIFactory.Fill(pearl, Palette.DanaGlow, skin.circle, false);
            }
            float top = victory ? -430 : -230;
            var panel = UIFactory.Panel(results, "StatsPanel", new Vector2(0.5f, 1f), new Vector2(0, top), new Vector2(900, 360), null, new Vector2(0.5f, 1f));
            var stats = UIFactory.Text(panel, "Stats", "", 30, Palette.UIText, TextAlignmentOptions.Center);
            var srt = (RectTransform)stats.transform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = new Vector2(30, 20); srt.offsetMax = new Vector2(-30, -20);
            stats.lineSpacing = 8;
            var score = UIFactory.Text(results, "Score", "SCORE  0", 56, Palette.UIGold, TextAlignmentOptions.Center, true, FontStyles.Bold);
            var scrt = (RectTransform)score.transform;
            scrt.anchorMin = scrt.anchorMax = new Vector2(0.5f, 1f); scrt.anchoredPosition = new Vector2(0, top - 410); scrt.sizeDelta = new Vector2(900, 70);
            var best = UIFactory.Text(results, "Best", "BEST  0", 32, Palette.UIText, TextAlignmentOptions.Center, true);
            var bsrt = (RectTransform)best.transform;
            bsrt.anchorMin = bsrt.anchorMax = new Vector2(0.5f, 1f); bsrt.anchoredPosition = new Vector2(0, top - 470); bsrt.sizeDelta = new Vector2(900, 50);

            var again = UIFactory.Button(results, victory ? "Button_PlayAgain" : "Button_Retry", victory ? "end.play_again" : "end.retry", new Vector2(0.5f, 0f), new Vector2(-200, 100), new Vector2(360, 88), true);
            var menu = UIFactory.Button(results, "Button_MainMenu", "common.main_menu", new Vector2(0.5f, 0f), new Vector2(200, 100), new Vector2(360, 88));

            results.gameObject.AddComponent<RtlMirror>().targets = new[] { (RectTransform)again.transform, (RectTransform)menu.transform }; // primary at the right
            var c = new GameObject(victory ? "Victory" : "GameOver").AddComponent<EndScreenController>();
            c.victory = victory; c.again = again; c.mainMenu = menu; c.stats = stats; c.score = score; c.best = best;
            c.resultsRoot = results.gameObject;
            if (victory)
            {
                c.story = StoryUI.Build(s.root, skin, "VictoryStory");
                c.story.storyJson = BalanceImporter.Database().storyVictory;
            }
            s.shell.firstSelected = again.gameObject;
            s.shell.music = null; // EndScreenController starts the music and stings
            Save(s, id);
        }
    }
}
