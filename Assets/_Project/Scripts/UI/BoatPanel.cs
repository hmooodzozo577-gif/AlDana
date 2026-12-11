using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlDana
{
    /// <summary>
    /// The market on the dhow (D8, B7): the sale tally, three upgrade cards with Buy buttons, lives, the best score
    /// and the DIVE button. Runs on unscaled time while the game is paused at time scale 0.
    /// </summary>
    public class BoatPanel : MonoBehaviour
    {
        [System.Serializable]
        public class Card
        {
            public UpgradeId id;
            public TextMeshProUGUI name, effect, price;
            public Image[] dots = new Image[0];
            public Button buy;
        }

        public CanvasGroup group;
        public Button diveButton;
        public TextMeshProUGUI title, saleSmall, saleLarge, saleRare, saleTrip, rupees, livesText, bestText, victoryText;
        public Card[] cards = new Card[0];

        GameModeController gm;
        public bool IsOpen { get; private set; }

        public void Bind(GameModeController c)
        {
            gm = c;
            foreach (var card in cards)
            {
                var id = card.id;
                card.buy.onClick.RemoveAllListeners();
                card.buy.onClick.AddListener(() => gm.Buy(id));
            }
            diveButton.onClick.RemoveAllListeners();
            diveButton.onClick.AddListener(() => { ShellScene.UiSound("sfx_ui_confirm"); gm.Dive(); });
            Close();
        }

        public void Open()
        {
            IsOpen = true;
            gameObject.SetActive(true);
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            if (victoryText != null) victoryText.gameObject.SetActive(false);
            title.text = Loc.T("boat.title");
            Refresh();
            ShellScene.Select(diveButton.gameObject);
        }

        public void Close()
        {
            IsOpen = false;
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null) es.SetSelectedGameObject(null);
        }

        public void ShowVictory()
        {
            if (victoryText != null)
            {
                victoryText.gameObject.SetActive(true);
                victoryText.text = Loc.T("boat.victory");
            }
            diveButton.interactable = false;
            foreach (var c in cards) c.buy.interactable = false;
        }

        public void Refresh()
        {
            if (gm == null || gm.Run == null) return;
            var run = gm.Run;
            saleSmall.text = Loc.F("boat.sold_count", gm.SoldByType[(int)PearlType.Small]);
            saleLarge.text = Loc.F("boat.sold_count", gm.SoldByType[(int)PearlType.Large]);
            saleRare.text = Loc.F("boat.sold_count", gm.SoldByType[(int)PearlType.Rare]);
            saleTrip.text = Loc.F(gm.Selling ? "boat.selling" : "boat.this_trip", gm.EarnedThisTrip);
            rupees.text = run.Wallet.Rupees.ToString();
            livesText.text = Loc.F("boat.lives", run.Lives, run.B.lives.perRun);
            bestText.text = Loc.F("boat.best", SaveService.BestScore);
            foreach (var c in cards) RefreshCard(run, c);
            diveButton.interactable = gm.Mode == GameMode.Boat;
        }

        static string Fmt(UpgradeDef d, float v) => d.unit == "x" ? Loc.F("unit.speed", v.ToString("0.00", CultureInfo.InvariantCulture)) : Loc.Has("unit." + d.unit) ? Loc.F("unit." + d.unit, v.ToString("0.##", CultureInfo.InvariantCulture)) : v.ToString("0.##", CultureInfo.InvariantCulture) + " " + d.unit;

        // the string ids use the lower-case upgrade name (upgrade.lungs.name); the enum prints "Lungs"
        static string Key(UpgradeDef d) => "upgrade." + d.id.ToString().ToLowerInvariant();
        static string Name(UpgradeDef d) => Loc.T(Key(d) + ".name", d.name);
        static string Effect(UpgradeDef d) => Loc.T(Key(d) + ".effect", d.effect);

        void RefreshCard(RunState run, Card c)
        {
            var d = run.Upgrades.Def(c.id);
            int lvl = run.Upgrades.Level(c.id);
            c.name.text = Name(d);
            for (int i = 0; i < c.dots.Length; i++) c.dots[i].color = i < lvl ? Palette.UIGold : new Color(1f, 1f, 1f, 0.25f);
            if (run.Upgrades.IsMax(c.id))
            {
                c.effect.text = $"{Effect(d)}\n{Fmt(d, run.Upgrades.Value(c.id))}";
                c.price.text = Loc.T("boat.max");
                c.buy.interactable = false;
                UIFactory.SetLabel(c.buy, "boat.maxed");
            }
            else
            {
                int price = run.Upgrades.NextPrice(c.id);
                c.effect.text = Effect(d) + "\n" + Loc.F("boat.value_change", Fmt(d, run.Upgrades.Value(c.id)), Fmt(d, run.Upgrades.NextValue(c.id))); // P7: ← in Arabic
                c.price.text = Loc.F("boat.price", price);
                bool afford = run.Wallet.Rupees >= price;
                c.price.color = afford ? Palette.UIGold : Palette.Danger;
                c.buy.interactable = afford && gm.Mode == GameMode.Boat;
                UIFactory.SetLabel(c.buy, "boat.buy");
            }
        }

        // ------------------------------------------------------------------ builder (editor)
        public static BoatPanel Build(Transform canvas, UISkin skin, UpgradeDef[] upgrades)
        {
            var root = UIFactory.Stretch(canvas, "BoatPanel");
            var p = root.gameObject.AddComponent<BoatPanel>();
            p.group = root.gameObject.AddComponent<CanvasGroup>();
            var dim = UIFactory.Image(root, "Dim", new Color(0.01f, 0.05f, 0.1f, 0.35f));
            dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
            Vector2 C = new Vector2(0.5f, 0.5f);
            var panel = UIFactory.Panel(root, "Panel_Market", C, new Vector2(0f, -40f), new Vector2(1560f, 840f), Palette.Hex("#04182A", 0.86f));
            p.title = UIKit.Label(panel, "Title", "boat.title", 60f, Palette.UIGold, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(1200f, 80f), TextAlignmentOptions.Center, true, FontStyles.Bold);
            ArabicText.MarkTitle(p.title);

            // sale tally
            var sale = UIFactory.Panel(panel, "Box_Sale", C, new Vector2(-560f, 40f), new Vector2(380f, 460f), new Color(1f, 1f, 1f, 0.06f));
            UIKit.Label(sale, "Label_Sale", "boat.sold_to", 24f, Palette.UIText, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(360f, 40f), TextAlignmentOptions.Center, true, FontStyles.Bold);
            p.saleSmall = SaleRow(sale, "small", "pearl_small", -100f);
            p.saleLarge = SaleRow(sale, "large", "pearl_large", -170f);
            p.saleRare = SaleRow(sale, "rare", "pearl_rare", -240f);
            p.saleTrip = UIKit.Label(sale, "Text_Trip", "This trip: +0 rupees", 26f, Palette.UIGold, new Vector2(0.5f, 1f), new Vector2(0f, -310f), new Vector2(360f, 40f), TextAlignmentOptions.Center);
            UIKit.Icon(sale, "Icon_Coin", "coin", new Vector2(0.5f, 1f), new Vector2(-110f, -390f), 56f, Palette.Coin);
            p.rupees = UIKit.Label(sale, "Text_Rupees", "0", 52f, Palette.UIText, new Vector2(0.5f, 1f), new Vector2(40f, -390f), new Vector2(240f, 64f), TextAlignmentOptions.Left, true, FontStyles.Bold);

            // upgrade cards
            p.cards = new Card[upgrades.Length];
            for (int i = 0; i < upgrades.Length; i++)
                p.cards[i] = BuildCard(panel, upgrades[i], new Vector2(-180f + i * 365f, 40f));

            p.livesText = UIKit.Label(panel, "Text_Lives", "Lives 3 / 3", 30f, Palette.UIText, C, new Vector2(-560f, -320f), new Vector2(380f, 40f), TextAlignmentOptions.Center, true);
            p.bestText = UIKit.Label(panel, "Text_Best", "Best score 0", 26f, Palette.UIText, C, new Vector2(-560f, -360f), new Vector2(380f, 36f), TextAlignmentOptions.Center);
            p.diveButton = UIFactory.Button(panel, "Button_Dive", "boat.dive", C, new Vector2(370f, -320f), new Vector2(520f, 110f), true, 52f);
            UIKit.Label(panel, "Hint_Dive", "boat.dive_hint", 22f, new Color(1f, 1f, 1f, 0.7f), C, new Vector2(370f, -395f), new Vector2(400f, 30f), TextAlignmentOptions.Center);
            p.victoryText = UIKit.Label(root, "Text_Victory", "AL-DANA!", 110f, Palette.DanaGlow, C, new Vector2(0f, 0f), new Vector2(1600f, 400f), TextAlignmentOptions.Center, true, FontStyles.Bold);
            p.victoryText.gameObject.SetActive(false);
            // P7: title and tally on the right, the cards on the left with Lungs at the right, DIVE at the bottom left
            RtlMirror.Children(panel);
            RtlMirror.Children(sale);
            return p;
        }

        static TextMeshProUGUI SaleRow(RectTransform box, string name, string icon, float y)
        {
            UIKit.Icon(box, "Icon_" + name, icon, new Vector2(0.5f, 1f), new Vector2(-90f, y), 48f, Palette.Pearl);
            return UIKit.Label(box, "Text_Sold_" + name, "× 0", 36f, Palette.UIText, new Vector2(0.5f, 1f), new Vector2(40f, y), new Vector2(200f, 48f), TextAlignmentOptions.Left, true, FontStyles.Bold);
        }

        static Card BuildCard(RectTransform panel, UpgradeDef d, Vector2 pos)
        {
            string key = d.id.ToString();
            var card = UIFactory.Panel(panel, "Card_" + key, new Vector2(0.5f, 0.5f), pos, new Vector2(340f, 460f), new Color(1f, 1f, 1f, 0.08f));
            var c = new Card { id = d.id };
            UIKit.Icon(card, "Icon", key.ToLowerInvariant(), new Vector2(0.5f, 1f), new Vector2(0f, -70f), 96f, Palette.Breath);
            c.name = UIKit.Label(card, "Name", d.name, 38f, Palette.UIText, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(320f, 50f), TextAlignmentOptions.Center, true, FontStyles.Bold);
            ArabicText.MarkTitle(c.name); // P7: upgrade names use the title font
            c.dots = new Image[d.MaxLevel];
            for (int i = 0; i < c.dots.Length; i++)
                c.dots[i] = UIKit.Icon(card, "Dot_" + (i + 1), "dot", new Vector2(0.5f, 1f), new Vector2((i - (c.dots.Length - 1) * 0.5f) * 36f, -195f), 24f, Color.white);
            c.effect = UIKit.Label(card, "Effect", d.effect, 26f, Palette.UIText, new Vector2(0.5f, 1f), new Vector2(0f, -258f), new Vector2(320f, 76f), TextAlignmentOptions.Center);
            c.price = UIKit.Label(card, "Price", "", 30f, Palette.UIGold, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(320f, 40f), TextAlignmentOptions.Center, true, FontStyles.Bold);
            var dots = new RectTransform[c.dots.Length];
            for (int i = 0; i < dots.Length; i++) dots[i] = c.dots[i].rectTransform;
            card.gameObject.AddComponent<RtlMirror>().targets = dots; // level dots fill from the right in Arabic
            c.buy = UIFactory.Button(card, "Button_Buy_" + key, "boat.buy", new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(240f, 68f), false, 32f);
            return c;
        }
    }
}
