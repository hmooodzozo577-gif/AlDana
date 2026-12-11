using System.IO;
using NUnit.Framework;
using UnityEditor;
using AlDana.EditorTools;

namespace AlDana.Tests
{
    /// <summary>The imported ScriptableObjects match the JSON specs; loot tables sum to 100 %; upgrades total 765 rupees.</summary>
    public class BalanceImportTests
    {
        static System.Collections.Generic.Dictionary<string, object> Json(string rel)
            => MiniJson.ParseObject(File.ReadAllText(Path.Combine(BalanceImporter.SpecDir, rel)));

        [Test]
        public void BalanceAssetMatchesJson()
        {
            var asset = AssetDatabase.LoadAssetAtPath<BalanceConfig>(BalanceImporter.DataDir + "/BalanceConfig.asset");
            Assert.IsNotNull(asset, "BalanceConfig asset missing: run Al-Dana > Build Everything");
            var fromJson = SpecParser.ParseBalance(Json("balance.json"));
            Assert.AreEqual(UnityEngine.JsonUtility.ToJson(fromJson), UnityEngine.JsonUtility.ToJson(asset.balance));
            Assert.AreEqual(BalanceImporter.Hash(File.ReadAllText(Path.Combine(BalanceImporter.SpecDir, "balance.json"))), asset.sourceHash,
                "balance.json changed since the last import");
        }

        [Test]
        public void BalanceValuesAreTheApprovedV1()
        {
            var b = SpecParser.ParseBalance(Json("balance.json"));
            Assert.AreEqual(4.0f, b.movement.swimSpeed);
            Assert.AreEqual(12f, b.movement.acceleration);
            Assert.AreEqual(3f, b.movement.linearDamping);
            Assert.AreEqual(1.8f, b.kick.speedMultiplier, 1e-5);
            Assert.AreEqual(0.4f, b.kick.duration, 1e-5);
            Assert.AreEqual(1.5f, b.kick.breathCost, 1e-5);
            Assert.AreEqual(1.2f, b.kick.cooldown, 1e-5);
            Assert.AreEqual(32.5f, b.breath.baseSeconds); // 25 s + 30 % (user request, 2026-12-04)
            Assert.AreEqual(1.5f, b.breath.multMiddle, 1e-5);
            Assert.AreEqual(2f, b.breath.multDeep, 1e-5);
            Assert.AreEqual(0.4f, b.breath.surfaceRefillFraction, 1e-5);
            Assert.AreEqual(0.25f, b.breath.warningFraction, 1e-5);
            Assert.AreEqual(3, b.lives.perRun);
            Assert.AreEqual(2f, b.lives.invulnerabilityAfterFaint);
            Assert.AreEqual(60f, b.oysters.regrowTime);
            Assert.AreEqual(10, b.pearls.small);
            Assert.AreEqual(25, b.pearls.large);
            Assert.AreEqual(60, b.pearls.rare);
            Assert.AreEqual(0.2f, b.vent.restoreFraction, 1e-5);
            Assert.AreEqual(30f, b.vent.rest);
        }

        [Test]
        public void LootTablesSumTo100()
        {
            var rows = SpecParser.ParseLoot(Json("loot.json"));
            Assert.AreEqual(3, rows.Length);
            foreach (var r in rows) Assert.AreEqual(100f, r.Total, 1e-4, r.zone + " loot table");
            var asset = AssetDatabase.LoadAssetAtPath<LootConfig>(BalanceImporter.DataDir + "/LootConfig.asset");
            Assert.IsNotNull(asset);
            Assert.AreEqual(UnityEngine.JsonUtility.ToJson(new Wrap<LootRow> { a = rows }), UnityEngine.JsonUtility.ToJson(new Wrap<LootRow> { a = asset.rows }));
        }

        [Test]
        public void UpgradePricesTotal765()
        {
            var ups = SpecParser.ParseUpgrades(Json("upgrades.json"));
            Assert.AreEqual(3, ups.Length);
            int total = 0;
            foreach (var u in ups)
            {
                Assert.AreEqual(3, u.MaxLevel, u.id + " levels");
                foreach (var p in u.prices) total += p;
            }
            Assert.AreEqual(765, total);
            var asset = AssetDatabase.LoadAssetAtPath<UpgradesConfig>(BalanceImporter.DataDir + "/UpgradesConfig.asset");
            Assert.IsNotNull(asset);
            Assert.AreEqual(UnityEngine.JsonUtility.ToJson(new Wrap<UpgradeDef> { a = ups }), UnityEngine.JsonUtility.ToJson(new Wrap<UpgradeDef> { a = asset.upgrades }));
        }

        [Test]
        public void TipsAndCreatureSpecsParse()
        {
            var tips = SpecParser.ParseTips(Json("tips.json"));
            // the triggers the game fires (GameModeController, Oyster), as named in P1 specs/tips.json
            string[] triggers = { "firstDive", "firstDive+8s", "firstOysterNear", "basketFull", "lowBreath", "firstJellyfishOnScreen", "enterDeep", "firstVentOnScreen" };
            Assert.AreEqual(triggers.Length, tips.Length, "one tip per trigger");
            foreach (var t in triggers) Assert.IsTrue(System.Array.Exists(tips, x => x.trigger == t), "tip for " + t);
            foreach (var t in tips)
            {
                Assert.LessOrEqual(t.keyboard.Length, 60, t.id);
                Assert.LessOrEqual(t.gamepad.Length, 60, t.id);
            }
            var shark = SpecParser.ParseShark(Json("creatures/shark.json"));
            Assert.AreEqual(5.5f, shark.chaseSpeed, 1e-5);
            Assert.AreEqual(5f, shark.noticeRadius, 1e-5);
            var jelly = SpecParser.ParseJellyfish(Json("creatures/jellyfish.json"));
            Assert.AreEqual(0.2f, jelly.stingFraction, 1e-5);
            Assert.AreEqual(2f, jelly.knockback, 1e-5);
        }

        [System.Serializable]
        class Wrap<T> { public T[] a; }
    }
}
