using System.IO;
using NUnit.Framework;
using UnityEngine;
using AlDana.EditorTools;

namespace AlDana.Tests
{
    /// <summary>EditMode tests of the plain C# models and the sea map (brief 9).</summary>
    public class MechanicsTests
    {
        static GameDatabase Db => BalanceImporter.Database();
        static BalanceData B => Db.Balance;

        static RunState NewRun(int seed = 3371) => new RunState(B, Db.loot.rows, Db.upgrades.upgrades, seed);

        // ------------------------------------------------------------------ sea map (B5)
        [Test]
        public void SeaMap_PassesEveryRule_AndBreathEstimateIn30To45()
        {
            string dir = Path.Combine(BalanceImporter.SpecDir, "levels");
            var L = LevelData.Parse(File.ReadAllText(Path.Combine(dir, "sea.txt")), File.ReadAllText(Path.Combine(dir, "sea.meta.json")));
            var rep = LevelValidator.Validate(L, B.movement.swimSpeed, B.breath);
            TestContext.WriteLine(rep.ToString());
            Assert.IsTrue(rep.ok, rep.ToString());
            Assert.That(rep.roundTrip, Is.InRange(30f, 45f));
        }

        [Test]
        public void SeaMap_ProjectCopyMatchesWorkingCopy()
        {
            Assert.IsNotNull(Db.levelMap, "levelMap missing in GameDatabase");
            string src = File.ReadAllText(Path.Combine(BalanceImporter.SpecDir, "levels", "sea.txt")).Replace("\r\n", "\n");
            Assert.AreEqual(src, Db.levelMap.text.Replace("\r\n", "\n"));
        }

        [Test]
        public void Validator_RejectsBrokenMaps()
        {
            string dir = Path.Combine(BalanceImporter.SpecDir, "levels");
            string map = File.ReadAllText(Path.Combine(dir, "sea.txt")).Replace("\r\n", "\n");
            string meta = File.ReadAllText(Path.Combine(dir, "sea.meta.json"));
            var noClam = LevelData.Parse(map.Replace('D', '.'), meta);
            Assert.IsFalse(LevelValidator.Validate(noClam, B.movement.swimSpeed, B.breath).ok, "a map without D must fail");
            var oneVent = LevelData.Parse(ReplaceFirst(map, 'v', '.'), meta);
            Assert.IsFalse(LevelValidator.Validate(oneVent, B.movement.swimSpeed, B.breath).ok, "a map with one vent must fail");
        }

        static string ReplaceFirst(string s, char a, char b)
        {
            int i = s.IndexOf(a);
            return i < 0 ? s : s.Substring(0, i) + b + s.Substring(i + 1);
        }

        // ------------------------------------------------------------------ breath (D4)
        [Test]
        public void Breath_DrainsByZone()
        {
            foreach (Zone z in System.Enum.GetValues(typeof(Zone)))
            {
                var m = new BreathModel(B.breath, 25f);
                m.Tick(2f, z, false);
                Assert.AreEqual(25f - 2f * B.breath.drainPerSecond * B.breath.Multiplier(z), m.Current, 1e-4f, z.ToString());
            }
            Assert.AreEqual(1f, B.breath.multShallows);
            Assert.AreEqual(1.5f, B.breath.multMiddle);
            Assert.AreEqual(2f, B.breath.multDeep);
        }

        [Test]
        public void Breath_SurfaceRefill_Restore_Sting()
        {
            var m = new BreathModel(B.breath, 25f);
            m.Tick(10f, Zone.Shallows, false);
            Assert.AreEqual(15f, m.Current, 1e-4f);
            m.Tick(0.5f, Zone.Deep, true); // at the surface: +40 % of max per second
            Assert.AreEqual(15f + 0.4f * 25f * 0.5f, m.Current, 1e-4f);
            m.Tick(10f, Zone.Shallows, true);
            Assert.AreEqual(25f, m.Current, 1e-4f, "refill stops at max");
            m.Sting(0.2f);
            Assert.AreEqual(20f, m.Current, 1e-4f, "sting removes 20 % of max");
            m.Restore(0.2f);
            Assert.AreEqual(25f, m.Current, 1e-4f, "vent restores 20 % of max");
        }

        [Test]
        public void Breath_WarningBelow25Percent_EmptyEventOnce()
        {
            var m = new BreathModel(B.breath, 20f);
            int warnings = 0, empties = 0;
            m.WarningChanged += w => { if (w) warnings++; };
            m.Emptied += () => empties++;
            m.Tick(14.9f, Zone.Shallows, false); // 5.1 left = 25.5 %
            Assert.IsFalse(m.Warning);
            m.Tick(0.2f, Zone.Shallows, false); // 4.9 left = 24.5 %
            Assert.IsTrue(m.Warning);
            Assert.AreEqual(1, warnings);
            m.Tick(10f, Zone.Deep, false);
            m.Tick(1f, Zone.Deep, false);
            m.Sting(0.2f);
            Assert.AreEqual(0f, m.Current);
            Assert.AreEqual(1, empties, "Emptied fires once");
        }

        [Test]
        public void Breath_KickCostIgnoredWhenTooLow()
        {
            var m = new BreathModel(B.breath, 25f);
            Assert.IsTrue(m.TrySpend(B.kick.breathCost));
            Assert.AreEqual(25f - B.kick.breathCost, m.Current, 1e-4f);
            m.Tick(23f, Zone.Shallows, false); // 0.5 left
            Assert.IsFalse(m.TrySpend(B.kick.breathCost));
            Assert.AreEqual(0.5f, m.Current, 1e-4f);
        }

        // ------------------------------------------------------------------ loot (D6, 7.3)
        [Test]
        public void Loot_10000RollsMatchTablesWithin2Points()
        {
            foreach (var row in Db.loot.rows)
            {
                var loot = new LootService(Db.loot.rows, 3371);
                var counts = new int[4];
                const int n = 10000;
                for (int i = 0; i < n; i++) counts[(int)loot.Roll(row.zone)]++;
                for (int t = 0; t < 4; t++)
                {
                    float expected = row.Chance((PearlType)t) / row.Total * 100f;
                    float actual = counts[t] * 100f / n;
                    TestContext.WriteLine($"{row.zone} {(PearlType)t}: expected {expected:F1} %, rolled {actual:F2} %");
                    Assert.That(actual, Is.EqualTo(expected).Within(2f), $"{row.zone} {(PearlType)t}");
                }
            }
        }

        [Test]
        public void Loot_SameSeedSameRolls()
        {
            var a = new LootService(Db.loot.rows, 42);
            var b = new LootService(Db.loot.rows, 42);
            for (int i = 0; i < 200; i++) Assert.AreEqual(a.Roll(Zone.Deep), b.Roll(Zone.Deep));
        }

        // ------------------------------------------------------------------ basket (D6, D12, D5)
        [Test]
        public void Basket_FullKeepsPearlsOut_DanaTakesNoSpace_FaintEmpties()
        {
            var run = NewRun();
            Assert.AreEqual(4, run.Basket.Capacity);
            for (int i = 0; i < 4; i++) Assert.IsTrue(run.Basket.TryAdd(PearlType.Small));
            Assert.IsTrue(run.Basket.IsFull);
            Assert.IsFalse(run.Basket.TryAdd(PearlType.Rare), "a full basket takes no pearl");
            run.CarryingDana = true;
            Assert.AreEqual(4, run.Basket.Count, "Al-Dana takes no basket space");
            bool over = run.Faint(out int lost);
            Assert.IsFalse(over);
            Assert.AreEqual(4, lost);
            Assert.AreEqual(0, run.Basket.Count);
            Assert.IsFalse(run.CarryingDana, "Al-Dana goes back to its clam");
            Assert.AreEqual(B.lives.perRun - 1, run.Lives);
            Assert.AreEqual(1, run.Stats.Faints);
        }

        [Test]
        public void Faint_ThirdFaintEndsTheRun()
        {
            var run = NewRun();
            Assert.IsFalse(run.Faint(out _));
            Assert.IsFalse(run.Faint(out _));
            Assert.IsTrue(run.Faint(out _));
            Assert.AreEqual(0, run.Lives);
        }

        // ------------------------------------------------------------------ market (D8)
        [Test]
        public void Market_SaleValues_BestPearlFirst()
        {
            var run = NewRun();
            run.Basket.TryAdd(PearlType.Small);
            run.Basket.TryAdd(PearlType.Rare);
            run.Basket.TryAdd(PearlType.Large);
            Assert.AreEqual(PearlType.Rare, run.SellOne(out int v1)); Assert.AreEqual(60, v1);
            Assert.AreEqual(PearlType.Large, run.SellOne(out int v2)); Assert.AreEqual(25, v2);
            Assert.AreEqual(PearlType.Small, run.SellOne(out int v3)); Assert.AreEqual(10, v3);
            Assert.AreEqual(PearlType.None, run.SellOne(out int v4)); Assert.AreEqual(0, v4);
            Assert.AreEqual(95, run.Wallet.Rupees);
            Assert.AreEqual(95, run.Wallet.EarnedThisRun);
        }

        [Test]
        public void Market_Purchases_MaxLevel_CannotAfford()
        {
            var run = NewRun();
            Assert.AreEqual(PurchaseResult.CannotAfford, run.Upgrades.TryBuy(UpgradeId.Lungs, run.Wallet));
            run.Wallet.Earn(1000);
            Assert.AreEqual(PurchaseResult.Bought, run.Upgrades.TryBuy(UpgradeId.Lungs, run.Wallet));
            var lungs = System.Array.Find(Db.upgrades.upgrades, u => u.id == UpgradeId.Lungs);
            Assert.AreEqual(lungs.ValueAt(1), run.Breath.Max, 1e-4f, "Lungs level 1 raises max breath");
            Assert.Greater(lungs.ValueAt(1), lungs.ValueAt(0));
            Assert.AreEqual(PurchaseResult.Bought, run.Upgrades.TryBuy(UpgradeId.Dayyin, run.Wallet));
            Assert.AreEqual(6, run.Basket.Capacity);
            Assert.AreEqual(PurchaseResult.Bought, run.Upgrades.TryBuy(UpgradeId.Swimming, run.Wallet));
            Assert.AreEqual(B.movement.swimSpeed * 1.15f, run.SwimSpeed, 1e-4f);
            Assert.AreEqual(PurchaseResult.Bought, run.Upgrades.TryBuy(UpgradeId.Lungs, run.Wallet));
            Assert.AreEqual(PurchaseResult.Bought, run.Upgrades.TryBuy(UpgradeId.Lungs, run.Wallet));
            Assert.AreEqual(lungs.ValueAt(3), run.Breath.Max, 1e-4f);
            Assert.AreEqual(PurchaseResult.MaxLevel, run.Upgrades.TryBuy(UpgradeId.Lungs, run.Wallet));
            Assert.AreEqual(1000 - 40 - 90 - 160 - 30 - 35, run.Wallet.Rupees);
            Assert.AreEqual(1000, run.Wallet.EarnedThisRun, "spending does not reduce rupees earned");
        }

        // ------------------------------------------------------------------ score (D12)
        [Test]
        public void Score_Formula()
        {
            var s = B.score;
            Assert.AreEqual(100, s.perLifeLeft);
            Assert.AreEqual(500, s.alDana);
            Assert.AreEqual(345 + 200 + 500, ScoreService.Score(s, 345, 2, true));
            Assert.AreEqual(120, ScoreService.Score(s, 120, 0, false));
        }

        [Test]
        public void Score_BestScoreSaved()
        {
            int before = SaveService.BestScore;
            try
            {
                SaveService.ResetBestScoreForTests();
                Assert.IsTrue(SaveService.SubmitScore(500));
                Assert.IsFalse(SaveService.SubmitScore(300));
                Assert.AreEqual(500, SaveService.BestScore);
                Assert.IsTrue(SaveService.SubmitScore(800));
                Assert.AreEqual(800, SaveService.BestScore);
            }
            finally
            {
                SaveService.ResetBestScoreForTests();
                if (before > 0) SaveService.SubmitScore(before);
            }
        }
    }
}
