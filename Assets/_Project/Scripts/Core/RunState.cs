using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// Everything one run owns (D3–D12): breath, basket, wallet, upgrades, loot, lives and stats.
    /// Plain C#, so EditMode tests and the Game scene share the same rules.
    /// </summary>
    public sealed class RunState
    {
        public readonly BalanceData B;
        public readonly BreathModel Breath;
        public readonly Basket Basket;
        public readonly Wallet Wallet = new Wallet();
        public readonly UpgradeService Upgrades;
        public readonly LootService Loot;
        public readonly RunStats Stats = new RunStats();

        public int Lives { get; private set; }
        public bool DanaDelivered { get; set; }
        public int Seed => Loot.Seed;

        /// <summary>Al-Dana is carried apart from the basket (D12).</summary>
        public bool CarryingDana { get => Basket.HasDana; set => Basket.HasDana = value; }

        public RunState(BalanceData balance, IEnumerable<LootRow> loot, IEnumerable<UpgradeDef> upgrades, int seed)
        {
            B = balance;
            Upgrades = new UpgradeService(upgrades);
            Loot = new LootService(loot, seed);
            Breath = new BreathModel(balance.breath, Upgrades.Value(UpgradeId.Lungs));
            Basket = new Basket(Mathf.RoundToInt(Upgrades.Value(UpgradeId.Dayyin)));
            Lives = balance.lives.perRun;
            Upgrades.Upgraded += (id, lvl) => ApplyUpgrades(true);
        }

        /// <summary>Speed multiplier from the Swimming upgrade.</summary>
        public float SwimMultiplier => Upgrades.Value(UpgradeId.Swimming);

        public float SwimSpeed => B.movement.swimSpeed * SwimMultiplier;

        public void ApplyUpgrades(bool refillBreath)
        {
            Breath.SetMax(Upgrades.Value(UpgradeId.Lungs), refillBreath);
            Basket.SetCapacity(Mathf.RoundToInt(Upgrades.Value(UpgradeId.Dayyin)));
        }

        /// <summary>Opens an oyster in a zone: rolls loot and adds the pearl. Returns the roll; None means empty.</summary>
        public PearlType OpenOyster(Zone zone)
        {
            var t = Loot.Roll(zone);
            Stats.OysterOpened(t);
            if (t != PearlType.None) Basket.TryAdd(t);
            return t;
        }

        /// <summary>Sells one pearl (best first). Returns its type, or None when the basket is empty.</summary>
        public PearlType SellOne(out int value)
        {
            var t = Basket.TakeOne();
            value = B.pearls.Value(t);
            Wallet.Earn(value);
            return t;
        }

        /// <summary>A faint (D5): the basket is lost, Al-Dana returns to its clam and one life is lost. True when no lives are left.</summary>
        public bool Faint(out int pearlsLost)
        {
            pearlsLost = Basket.LoseAll();
            Lives = Mathf.Max(0, Lives - 1);
            Stats.Faints++;
            Breath.Refill();
            return Lives <= 0;
        }

        public int Score => ScoreService.Score(B.score, Wallet.EarnedThisRun, Lives, DanaDelivered);

        public RunResult ToResult(bool won)
        {
            int score = Score;
            bool newBest = SaveService.SubmitScore(score);
            return new RunResult
            {
                won = won,
                score = score,
                bestScore = SaveService.BestScore,
                newBest = newBest,
                rupeesEarned = Wallet.EarnedThisRun,
                livesLeft = Lives,
                faints = Stats.Faints,
                alDana = DanaDelivered,
                timeSeconds = Stats.TimeSeconds,
                deepestMetres = Stats.DeepestMetres,
                empty = Stats.Found[0],
                small = Stats.Found[1],
                large = Stats.Found[2],
                rare = Stats.Found[3],
                seed = Seed,
            };
        }
    }
}
