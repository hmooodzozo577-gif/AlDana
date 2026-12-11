using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// The dayyin (D6, D12): capacity from the Dayyin level and pearls by type.
    /// Al-Dana is carried apart: it takes no space and is never sold.
    /// </summary>
    public sealed class Basket
    {
        readonly int[] counts = new int[4];

        public int Capacity { get; private set; }
        public int Count => counts[1] + counts[2] + counts[3];
        public bool IsFull => Count >= Capacity;
        public bool HasDana { get; set; }

        public Basket(int capacity) { Capacity = capacity; }

        public void SetCapacity(int capacity) => Capacity = Mathf.Max(0, capacity);
        public int CountOf(PearlType t) => t == PearlType.None ? 0 : counts[(int)t];

        public bool TryAdd(PearlType t)
        {
            if (t == PearlType.None || IsFull) return false;
            counts[(int)t]++;
            return true;
        }

        /// <summary>Removes one pearl for sale, best value first. Returns None when empty.</summary>
        public PearlType TakeOne()
        {
            for (int i = 3; i >= 1; i--)
                if (counts[i] > 0) { counts[i]--; return (PearlType)i; }
            return PearlType.None;
        }

        /// <summary>A faint: every pearl is lost and Al-Dana goes back to its clam (D5). Returns the pearls lost.</summary>
        public int LoseAll()
        {
            int lost = Count;
            counts[1] = counts[2] = counts[3] = 0;
            HasDana = false;
            return lost;
        }
    }

    /// <summary>Rupees held and rupees earned this run (the score uses earned, D12).</summary>
    public sealed class Wallet
    {
        public int Rupees { get; private set; }
        public int EarnedThisRun { get; private set; }

        public void Earn(int amount)
        {
            if (amount <= 0) return;
            Rupees += amount;
            EarnedThisRun += amount;
        }

        public bool TrySpend(int amount)
        {
            if (amount < 0 || amount > Rupees) return false;
            Rupees -= amount;
            return true;
        }
    }

    public enum PurchaseResult { Bought, MaxLevel, CannotAfford }

    /// <summary>Upgrade levels, prices and effects (Balance v1 upgrades table).</summary>
    public sealed class UpgradeService
    {
        readonly Dictionary<UpgradeId, UpgradeDef> defs = new Dictionary<UpgradeId, UpgradeDef>();
        readonly Dictionary<UpgradeId, int> levels = new Dictionary<UpgradeId, int>();

        public event Action<UpgradeId, int> Upgraded;

        public UpgradeService(IEnumerable<UpgradeDef> definitions)
        {
            foreach (var d in definitions) { defs[d.id] = d; levels[d.id] = 0; }
        }

        public UpgradeDef Def(UpgradeId id) => defs[id];
        public int Level(UpgradeId id) => levels.TryGetValue(id, out int l) ? l : 0;
        public bool IsMax(UpgradeId id) => Level(id) >= defs[id].MaxLevel;
        public float Value(UpgradeId id) => defs[id].ValueAt(Level(id));
        public float NextValue(UpgradeId id) => IsMax(id) ? Value(id) : defs[id].ValueAt(Level(id) + 1);

        /// <summary>Price of the next level, or -1 when maxed.</summary>
        public int NextPrice(UpgradeId id) => IsMax(id) ? -1 : defs[id].prices[Level(id)];

        public bool CanBuy(UpgradeId id, Wallet w) => !IsMax(id) && w.Rupees >= NextPrice(id);

        public PurchaseResult TryBuy(UpgradeId id, Wallet w)
        {
            if (IsMax(id)) return PurchaseResult.MaxLevel;
            int price = NextPrice(id);
            if (!w.TrySpend(price)) return PurchaseResult.CannotAfford;
            levels[id] = Level(id) + 1;
            Upgraded?.Invoke(id, levels[id]);
            return PurchaseResult.Bought;
        }

        /// <summary>Sets a level directly (QA -qa-upgrades and tests).</summary>
        public void SetLevel(UpgradeId id, int level)
        {
            levels[id] = Mathf.Clamp(level, 0, defs[id].MaxLevel);
            Upgraded?.Invoke(id, levels[id]);
        }

        public int TotalPrice()
        {
            int t = 0;
            foreach (var d in defs.Values) foreach (var p in d.prices) t += p;
            return t;
        }
    }

    /// <summary>Rolls oyster loot from the zone tables with one seeded System.Random per run (7.3).</summary>
    public sealed class LootService
    {
        readonly Dictionary<Zone, LootRow> rows = new Dictionary<Zone, LootRow>();
        readonly System.Random rng;

        public int Seed { get; }

        public LootService(IEnumerable<LootRow> table, int seed)
        {
            foreach (var r in table) rows[r.zone] = r;
            Seed = seed;
            rng = new System.Random(seed);
        }

        public PearlType Roll(Zone z) => Pick(rows[z], rng.NextDouble() * rows[z].Total);

        public static PearlType Pick(LootRow r, double roll)
        {
            if (roll < r.empty) return PearlType.None;
            roll -= r.empty;
            if (roll < r.small) return PearlType.Small;
            roll -= r.small;
            if (roll < r.large) return PearlType.Large;
            return r.rare > 0 ? PearlType.Rare : PearlType.Large;
        }
    }

    /// <summary>Run statistics for the end screens (D12).</summary>
    public sealed class RunStats
    {
        public float TimeSeconds;
        public float DeepestMetres;
        public int Faints;
        public readonly int[] Found = new int[4]; // index by PearlType; [0] = empty oysters

        public void OysterOpened(PearlType t) => Found[(int)t]++;
        public void Depth(float metres) { if (metres > DeepestMetres) DeepestMetres = metres; }
    }

    /// <summary>Score = rupees earned + perLifeLeft × lives left + alDana bonus (D12). Best score in PlayerPrefs.</summary>
    public static class ScoreService
    {
        public static int Score(ScoreSettings s, int rupeesEarned, int livesLeft, bool alDana)
            => rupeesEarned + s.perLifeLeft * Mathf.Max(0, livesLeft) + (alDana ? s.alDana : 0);
    }
}
