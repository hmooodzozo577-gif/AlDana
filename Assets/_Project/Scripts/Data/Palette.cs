using UnityEngine;

namespace AlDana
{
    /// <summary>The fixed B2 colour tokens from the approved concept images.</summary>
    public static class Palette
    {
        public static readonly Color SkyTop = Hex("#FBE6B8");
        public static readonly Color SkyHorizon = Hex("#F2B47C");
        public static readonly Color Sun = Hex("#FFF7E0");
        public static readonly Color Sea0 = Hex("#52D2D2");
        public static readonly Color Sea13 = Hex("#27A8BD");
        public static readonly Color Sea36 = Hex("#16709A");
        public static readonly Color Sea58 = Hex("#0D4572");
        public static readonly Color Sea80 = Hex("#061A35");
        public static readonly Color Sand = Hex("#E8D6A0");
        public static readonly Color Rock = Hex("#1D4A6B");
        public static readonly Color Wood = Hex("#9A6233");
        public static readonly Color Sail = Hex("#FFF9EC");
        public static readonly Color Skin = Hex("#8A5534");
        public static readonly Color SkinBack = Hex("#6A3E24");
        public static readonly Color Cloth = Hex("#F4F0E6");
        public static readonly Color Pearl = Hex("#F2EEF7");
        public static readonly Color PearlRare = Hex("#F7B6D2");
        public static readonly Color DanaGlow = Hex("#FFE29A");
        public static readonly Color Jelly = Hex("#FF9AD0");
        public static readonly Color Shark = Hex("#0E2C47");
        public static readonly Color SharkRim = Hex("#4A80A8");
        public static readonly Color UIPanel = Hex("#04182A", 0.68f);
        public static readonly Color UIPanelSolid = Hex("#04182A");
        public static readonly Color UIText = Hex("#FFFFFF");
        public static readonly Color UIGold = Hex("#FFD166");
        public static readonly Color Breath = Hex("#8FF3FF");
        public static readonly Color BreathDeep = Hex("#2EC4E6");
        public static readonly Color Danger = Hex("#FF5A5A");
        public static readonly Color Heart = Hex("#FF6B6B");
        public static readonly Color Coin = Hex("#F6C343");
        public static readonly Color Paper = Hex("#FBF6EA");
        public static readonly Color Ink = Hex("#10283A");

        /// <summary>The underwater gradient stops: depth in metres and colour.</summary>
        public static readonly float[] SeaStopDepths = { 0f, 13f, 36f, 58f, 80f };
        public static readonly Color[] SeaStopColors = { Sea0, Sea13, Sea36, Sea58, Sea80 };

        public static Color SeaAtDepth(float metres)
        {
            if (metres <= SeaStopDepths[0]) return SeaStopColors[0];
            for (int i = 1; i < SeaStopDepths.Length; i++)
            {
                if (metres <= SeaStopDepths[i])
                {
                    float t = (metres - SeaStopDepths[i - 1]) / (SeaStopDepths[i] - SeaStopDepths[i - 1]);
                    return Color.Lerp(SeaStopColors[i - 1], SeaStopColors[i], t);
                }
            }
            return SeaStopColors[SeaStopColors.Length - 1];
        }

        public static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            c.a = alpha;
            return c;
        }
    }
}
