using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlDana
{
    /// <summary>
    /// The dive HUD (B7, concept image 1): breath, lives, Kick cooldown and zone at the top left; rupees, basket and the
    /// boat arrow at the top right; the depth gauge on the right edge; the low-breath vignette. Built by Build() in the
    /// editor and updated here on unscaled time.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] Image breathFill, breathIcon, kickRadial, vignette, boatArrow, basketIcon, gaugeMarker, gaugeDana;
        [SerializeField] TextMeshProUGUI breathPct, breathLabel, zoneText, kickText, rupeesText, basketText, boatText;
        [SerializeField] Image[] hearts = new Image[0];
        [SerializeField] RectTransform gauge;
        [SerializeField] Sprite heartFull, heartEmpty, breathFillNormal, breathFillDanger;

        GameModeController gm;
        int lastPct = -1, lastRupees = -1, lastBasket = -1, lastCap = -1, lastLives = -1, lastDepth = -1;
        Zone lastZone = (Zone)(-1);
        float basketPulse;
        const float GaugeMetres = 80f;

        public void Bind(GameModeController c)
        {
            gm = c;
            if (vignette != null) vignette.sprite = UIKit.VignetteSprite();
            if (gaugeDana != null && c.clam != null)
            {
                float m = Bootstrap.Db.Balance.zones.DepthAt(c.clam.transform.position.y);
                SetGauge(gaugeDana.rectTransform, m);
            }
        }

        public void SetVisible(bool v)
        {
            if (group != null) group.alpha = v ? 1f : 0f;
        }

        public void PulseBasket(PearlType t) => basketPulse = 1f;

        void LateUpdate()
        {
            if (gm == null || gm.Run == null) return;
            var run = gm.Run;
            var b = run.B;
            bool diving = gm.Mode == GameMode.Dive || gm.Mode == GameMode.Fainting || gm.Mode == GameMode.Boarding;
            if (group != null) group.alpha = gm.Mode == GameMode.Intro ? 0f : 1f;

            // breath
            float f = run.Breath.Fraction;
            int pct = Mathf.CeilToInt(f * 100f - 0.001f);
            UIKit.SetBar(breathFill, f);
            if (pct != lastPct) { lastPct = pct; breathPct.text = pct + "%"; }
            bool warn = run.Breath.Warning && diving;
            float flash = warn ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI * 4f) : 0f; // P4: 4 Hz with the heartbeat
            if (breathFillNormal != null && breathFillDanger != null)
            {
                breathFill.sprite = warn ? breathFillDanger : breathFillNormal;
                breathFill.color = warn ? Color.Lerp(Color.white, new Color(1f, 1f, 1f, 0.55f), flash) : Color.white;
            }
            else breathFill.color = warn ? Color.Lerp(Palette.Danger, Color.white, flash * 0.35f) : Palette.Breath;
            breathPct.color = warn ? Palette.Danger : Palette.UIText;
            if (vignette != null)
            {
                var vc = vignette.color;
                vc.a = Mathf.MoveTowards(vc.a, warn ? 0.55f + 0.25f * flash : 0f, Time.unscaledDeltaTime * 2f);
                vignette.color = vc;
            }

            // lives
            if (run.Lives != lastLives)
            {
                lastLives = run.Lives;
                for (int i = 0; i < hearts.Length; i++)
                {
                    bool full = i < run.Lives;
                    if (heartFull != null && heartEmpty != null) hearts[i].sprite = full ? heartFull : heartEmpty;
                    hearts[i].color = full ? (heartFull != null ? Color.white : Palette.Heart) : new Color(1f, 1f, 1f, 0.35f);
                }
            }

            // kick
            var d = gm.Diver;
            float cd = d != null ? d.KickCooldown01 : 0f;
            if (kickRadial != null) kickRadial.fillAmount = 1f - cd;
            bool canKick = cd <= 0f && run.Breath.Current >= b.kick.breathCost;
            kickText.text = Loc.F("hud.kick", InputGlyphs.KickName);
            kickText.color = canKick ? Palette.UIText : new Color(1f, 1f, 1f, 0.45f);

            // zone and depth
            float y = d != null ? d.transform.position.y : 0f;
            float metres = b.zones.DepthAt(y);
            var zone = b.zones.ZoneAtDepth(metres);
            int depth = Mathf.RoundToInt(metres);
            if (zone != lastZone || depth != lastDepth)
            {
                lastZone = zone;
                lastDepth = depth;
                zoneText.text = Loc.F("hud.zone_depth", ZoneNames.Upper(zone), depth);
            }
            if (gaugeMarker != null) SetGauge(gaugeMarker.rectTransform, metres);

            // rupees and basket
            if (run.Wallet.Rupees != lastRupees) { lastRupees = run.Wallet.Rupees; rupeesText.text = lastRupees.ToString(); }
            if (run.Basket.Count != lastBasket || run.Basket.Capacity != lastCap)
            {
                lastBasket = run.Basket.Count;
                lastCap = run.Basket.Capacity;
                basketText.text = Loc.F("hud.basket_count", lastBasket, lastCap);
                basketText.color = run.Basket.IsFull ? Palette.Danger : Palette.UIText;
            }
            basketPulse = Mathf.MoveTowards(basketPulse, 0f, Time.unscaledDeltaTime * 3f);
            if (basketIcon != null) basketIcon.rectTransform.localScale = Vector3.one * (1f + 0.3f * basketPulse);
            if (run.CarryingDana && basketText != null) basketText.text = Loc.F("hud.basket_count", lastBasket, lastCap) + $"  <color=#FFE29A>{Loc.T("hud.carrying_dana")}</color>";

            // boat arrow: points to the ladder when it is off-screen
            var cam = Camera.main;
            if (cam != null && boatArrow != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(gm.LadderPoint);
                bool off = vp.x < 0.02f || vp.x > 0.98f || vp.y < 0.02f || vp.y > 0.98f;
                Vector2 dir = gm.LadderPoint - (Vector2)cam.transform.position;
                boatArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                var ac = boatArrow.color;
                ac.a = off && diving ? 1f : 0.3f;
                boatArrow.color = ac;
                boatText.color = new Color(1f, 1f, 1f, off && diving ? 1f : 0.45f);
            }
        }

        void SetGauge(RectTransform marker, float metres)
        {
            if (gauge == null) return;
            float k = Mathf.Clamp01(metres / GaugeMetres);
            marker.anchorMin = marker.anchorMax = new Vector2(0.5f, 1f - k);
            marker.anchoredPosition = Vector2.zero;
        }

        // ------------------------------------------------------------------ builder (editor)
        /// <summary>Creates the HUD under a canvas and wires the fields. Called by the Game scene builder.</summary>
        public static Hud Build(Transform canvas, UISkin skin, BalanceData b)
        {
            var root = UIFactory.Stretch(canvas, "HUD");
            var hud = root.gameObject.AddComponent<Hud>();
            hud.group = root.gameObject.AddComponent<CanvasGroup>();
            hud.group.blocksRaycasts = false;
            hud.group.interactable = false;

            var vig = UIFactory.Image(root, "LowBreathVignette", new Color(0.02f, 0.05f, 0.12f, 0f));
            var vrt = vig.rectTransform;
            vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.offsetMin = vrt.offsetMax = Vector2.zero;
            hud.vignette = vig;

            Vector2 TL = new Vector2(0f, 1f), TR = new Vector2(1f, 1f);
            // top left panel
            var left = UIFactory.Panel(root, "Panel_TopLeft", TL, new Vector2(24f, -24f), new Vector2(600f, 230f), null, TL, "ui_panel_hud");
            hud.breathIcon = UIKit.Icon(left, "Icon_Breath", "breath", TL, new Vector2(56f, -52f), 64f, Palette.Breath);
            hud.breathLabel = UIKit.Label(left, "Label_Breath", "hud.breath", 26f, Palette.UIText, TL, new Vector2(190f, -36f), new Vector2(180f, 34f), TextAlignmentOptions.Left, true, FontStyles.Bold);
            hud.breathPct = UIKit.Label(left, "Text_BreathPct", "100%", 40f, Palette.UIText, TL, new Vector2(500f, -40f), new Vector2(160f, 50f), TextAlignmentOptions.Right, true, FontStyles.Bold);
            UIKit.Bar(left, "Bar_Breath", TL, new Vector2(335f, -84f), new Vector2(470f, 34f), new Color(0f, 0f, 0f, 0.45f), Palette.Breath, out hud.breathFill,
                "ui_bar_breath_track", "ui_bar_breath_fill");
            hud.breathFillNormal = UIFactory.KitSprite("ui_bar_breath_fill");
            hud.breathFillDanger = UIFactory.KitSprite("ui_bar_breath_fill_danger");
            hud.hearts = new Image[b.lives.perRun];
            hud.heartFull = skin != null ? skin.Icon("heart_full") : null;
            hud.heartEmpty = skin != null ? skin.Icon("heart_empty") : null;
            for (int i = 0; i < hud.hearts.Length; i++)
                hud.hearts[i] = UIKit.Icon(left, "Heart_" + (i + 1), "heart_full", TL, new Vector2(52f + i * 56f, -140f), 48f, Palette.Heart);
            var kick = UIKit.Icon(left, "Icon_Kick", "kick", TL, new Vector2(260f, -140f), 46f, Palette.Breath);
            var radial = UIFactory.Image(kick.transform, "Cooldown", new Color(1f, 1f, 1f, 0.35f), skin != null ? skin.circle : null);
            radial.type = Image.Type.Filled;
            radial.fillMethod = Image.FillMethod.Radial360;
            radial.fillOrigin = (int)Image.Origin360.Top;
            var rrt = radial.rectTransform;
            rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = new Vector2(-8f, -8f); rrt.offsetMax = new Vector2(8f, 8f);
            hud.kickRadial = radial;
            hud.kickText = UIKit.Label(left, "Text_Kick", "KICK  Space", 24f, Palette.UIText, TL, new Vector2(400f, -140f), new Vector2(220f, 34f), TextAlignmentOptions.Left, false, FontStyles.Bold);
            hud.zoneText = UIKit.Label(left, "Text_Zone", "SHALLOWS  0 m", 34f, Palette.UIGold, TL, new Vector2(300f, -198f), new Vector2(560f, 44f), TextAlignmentOptions.Left, true, FontStyles.Bold);

            // top right panel
            var right = UIFactory.Panel(root, "Panel_TopRight", TR, new Vector2(-24f, -24f), new Vector2(430f, 230f), null, TR, "ui_panel_hud");
            UIKit.Icon(right, "Icon_Coin", "coin", TL, new Vector2(56f, -52f), 56f, Palette.Coin);
            hud.rupeesText = UIKit.Label(right, "Text_Rupees", "0", 44f, Palette.UIText, TL, new Vector2(240f, -52f), new Vector2(300f, 56f), TextAlignmentOptions.Left, true, FontStyles.Bold);
            hud.basketIcon = UIKit.Icon(right, "Icon_Basket", "basket", TL, new Vector2(56f, -120f), 56f, Palette.Wood);
            hud.basketText = UIKit.Label(right, "Text_Basket", "0 / 4", 38f, Palette.UIText, TL, new Vector2(240f, -120f), new Vector2(300f, 50f), TextAlignmentOptions.Left, true, FontStyles.Bold);
            // "10 / 10  + AL-DANA" must stay on one line inside the panel: no wrap, shrink to fit
            hud.basketText.textWrappingMode = TextWrappingModes.NoWrap;
            hud.basketText.enableAutoSizing = true;
            hud.basketText.fontSizeMin = 22f;
            hud.basketText.fontSizeMax = 38f;
            hud.boatArrow = UIKit.Icon(right, "Icon_BoatArrow", "boat_arrow", TL, new Vector2(56f, -190f), 50f, Palette.UIGold);
            hud.boatText = UIKit.Label(right, "Text_Boat", "hud.boat", 26f, Palette.UIText, TL, new Vector2(170f, -190f), new Vector2(160f, 40f), TextAlignmentOptions.Left, true, FontStyles.Bold);

            // P7: in Arabic the two panels swap sides and the order inside each panel mirrors; the gauge stays
            root.gameObject.AddComponent<RtlMirror>().targets = new[] { left, right };
            RtlMirror.Children(left);
            RtlMirror.Children(right);

            // depth gauge on the right edge, 0–80 m with the three zone bands
            var g = UIFactory.Rect(root, "DepthGauge", new Vector2(1f, 0.5f), new Vector2(-46f, -60f), new Vector2(30f, 620f));
            hud.gauge = g;
            var z = b.zones;
            Band(g, "Band_Shallows", 0f, z.shallowsMaxDepth, Palette.Sea13);
            Band(g, "Band_Middle", z.shallowsMaxDepth, z.middleMaxDepth, Palette.Sea36);
            Band(g, "Band_Deep", z.middleMaxDepth, GaugeMetres, Palette.Sea58);
            UIKit.Label(g, "Label_0m", "hud.gauge_top", 20f, Palette.UIText, new Vector2(0.5f, 1f), new Vector2(-50f, 0f), new Vector2(70f, 26f), TextAlignmentOptions.Right);
            UIKit.Label(g, "Label_80m", "hud.gauge_bottom", 20f, Palette.UIText, new Vector2(0.5f, 0f), new Vector2(-54f, 0f), new Vector2(80f, 26f), TextAlignmentOptions.Right);
            hud.gaugeDana = UIKit.Icon(g, "Mark_AlDana", "al_dana", new Vector2(0.5f, 0f), Vector2.zero, 30f, Palette.DanaGlow);
            hud.gaugeMarker = UIKit.Icon(g, "Mark_Diver", "breath", new Vector2(0.5f, 1f), Vector2.zero, 40f, Color.white);
            return hud;
        }

        static void Band(RectTransform gauge, string name, float fromM, float toM, Color c)
        {
            var img = UIFactory.Image(gauge, name, c);
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f - toM / GaugeMetres);
            rt.anchorMax = new Vector2(1f, 1f - fromM / GaugeMetres);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
