using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// QA command-line flags (7.3): -qa-scenario &lt;name&gt;, -qa-seed &lt;n&gt;, -qa-upgrades lungs=2,dayyin=1,swim=0,
    /// -qa-capture [dir] (screenshots, logs and the frame-time CSV go there), -qa-timeout &lt;seconds&gt;,
    /// -qa-lang en|ar (the language for this run only; the saved setting is not changed).
    /// </summary>
    public static class QACommandLine
    {
        public static bool Active { get; private set; }
        public static string Scenario { get; private set; }
        public static int Seed { get; private set; } = -1;
        public static bool Capture { get; private set; }
        public static string OutDir { get; private set; }
        public static float TimeoutSeconds { get; private set; } = 1200f;
        public static string Lang { get; private set; }
        public static readonly Dictionary<UpgradeId, int> Upgrades = new Dictionary<UpgradeId, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Active = false; Scenario = null; Seed = -1; Capture = false; OutDir = null; TimeoutSeconds = 1200f; Lang = null;
            Upgrades.Clear();
        }

        public static void Parse() => Parse(Environment.GetCommandLineArgs());

        public static void Parse(string[] args)
        {
            Scenario = Value(args, "-qa-scenario");
            string seed = Value(args, "-qa-seed");
            if (seed != null && int.TryParse(seed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int s)) Seed = s;
            string t = Value(args, "-qa-timeout");
            if (t != null && float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out float to)) TimeoutSeconds = to;
            ParseUpgrades(Value(args, "-qa-upgrades"));
            Lang = Value(args, "-qa-lang");
            if (Lang == "en") Loc.UseForThisRun(Language.English);
            else if (Lang == "ar") Loc.UseForThisRun(Language.Arabic);
            int ci = Array.IndexOf(args, "-qa-capture");
            Capture = ci >= 0;
            if (Capture)
            {
                OutDir = ci + 1 < args.Length && !args[ci + 1].StartsWith("-") ? args[ci + 1] : null;
            }
            if (string.IsNullOrEmpty(OutDir)) OutDir = Path.Combine(Application.persistentDataPath, "QA", Scenario ?? "manual");
            Active = !string.IsNullOrEmpty(Scenario);
        }

        /// <summary>Used by PlayMode tests to run the game with QA settings without a command line.</summary>
        public static void SetForTests(string scenario, int seed)
        {
            Scenario = scenario;
            Seed = seed;
            Active = false;
        }

        public static void ParseUpgrades(string spec)
        {
            Upgrades.Clear();
            if (string.IsNullOrEmpty(spec)) return;
            foreach (var part in spec.Split(','))
            {
                var kv = part.Split('=');
                if (kv.Length != 2 || !int.TryParse(kv[1], out int lvl)) continue;
                switch (kv[0].Trim().ToLowerInvariant())
                {
                    case "lungs": Upgrades[UpgradeId.Lungs] = lvl; break;
                    case "dayyin": Upgrades[UpgradeId.Dayyin] = lvl; break;
                    case "swim": case "swimming": Upgrades[UpgradeId.Swimming] = lvl; break;
                }
            }
        }

        static string Value(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
