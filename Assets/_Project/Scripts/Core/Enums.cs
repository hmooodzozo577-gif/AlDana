namespace AlDana
{
    /// <summary>The three depth zones (D7).</summary>
    public enum Zone { Shallows = 0, Middle = 1, Deep = 2 }

    /// <summary>Result of an oyster roll. None is an empty oyster.</summary>
    public enum PearlType { None = 0, Small = 1, Large = 2, Rare = 3 }

    public enum UpgradeId { Lungs = 0, Dayyin = 1, Swimming = 2 }

    /// <summary>The 7 scenes in build order (D13). The names match the scene files.</summary>
    public enum SceneId { MainMenu = 0, HowToPlay = 1, Settings = 2, Credits = 3, Game = 4, GameOver = 5, Victory = 6 }

    /// <summary>Gameplay modes inside the Game scene (D2) plus the short transitions between them.</summary>
    public enum GameMode { Intro, Dive, Boarding, Boat, Fainting, Victory, GameOver }

    public static class ZoneNames
    {
        public static string Upper(Zone z) => Loc.T("zone." + Key(z));
        public static string Key(Zone z) => z == Zone.Shallows ? "shallows" : z == Zone.Middle ? "middle" : "deep";

        public static bool TryParse(string s, out Zone z)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "shallows": case "shallow": z = Zone.Shallows; return true;
                case "middle": case "mid": z = Zone.Middle; return true;
                case "deep": z = Zone.Deep; return true;
            }
            z = Zone.Shallows;
            return false;
        }
    }

    public static class PearlNames
    {
        public static string Display(PearlType t) => Loc.T(t == PearlType.Small ? "pearl.small" : t == PearlType.Large ? "pearl.large" : t == PearlType.Rare ? "pearl.rare" : "popup.empty");
    }
}
