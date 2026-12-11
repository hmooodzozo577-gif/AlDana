using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AlDana.Tests
{
    /// <summary>PlayMode tests in the real Game scene (brief 9): movement, Kick, surface, boat, oysters, faints, hazards, vents, win, pause.</summary>
    public class GameplayTests
    {
        GameModeController gm;
        DiverController diver;
        ScriptedDiverInput input;
        BalanceData B => gm.Run.B;

        static IEnumerator Until(Func<bool> cond, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!cond())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("timed out waiting for " + what);
                yield return null;
            }
        }

        static IEnumerator Seconds(float s)
        {
            float end = Time.time + s;
            while (Time.time < end) yield return null;
        }

        [UnitySetUp]
        public IEnumerator LoadGame()
        {
            Time.timeScale = 1f;
            SceneFlow.SkipIntroNextGame = true;
            var previous = GameModeController.Instance;
            // LoadScene only takes effect at the end of the frame, so wait for the load and for a new controller
            // (otherwise the previous test's controller, about to be destroyed, is picked up; bug B007)
            yield return SceneManager.LoadSceneAsync("Game");
            yield return Until(() => GameModeController.Instance != null && GameModeController.Instance != previous
                                     && GameModeController.Instance.Mode == GameMode.Dive, 15f, "Dive mode");
            gm = GameModeController.Instance;
            diver = gm.Diver;
            input = new ScriptedDiverInput();
            diver.Input = input;
            yield return null;
            yield return null;
            Assert.IsTrue(diver.ControlEnabled);
        }

        [UnityTearDown]
        public IEnumerator Reset()
        {
            Time.timeScale = 1f;
            yield return null;
        }

        /// <summary>Turns off the hazards and vents a test does not exercise. On the P1 map jellyfish drift past vent 0
        /// and the shark lane, so a sting (or a vent) could land during a test depending on the drift phase (bug B014).</summary>
        void Isolate(Jellyfish keepJelly = null, bool keepVents = false)
        {
            foreach (var j in gm.jellyfish) if (j != keepJelly) j.gameObject.SetActive(false);
            if (!keepVents) foreach (var v in gm.vents) v.gameObject.SetActive(false);
        }

        IEnumerator TeleportAndSettle(Vector2 p)
        {
            diver.Teleport(p);
            yield return new WaitForFixedUpdate();
            yield return null;
        }

        [UnityTest]
        public IEnumerator SwimSpeed_MatchesBalance()
        {
            yield return TeleportAndSettle(new Vector2(14f, -3f));
            input.move = Vector2.right;
            yield return Seconds(0.8f);
            Assert.AreEqual(B.movement.swimSpeed, diver.Body.linearVelocity.x, 0.05f);
            input.move = new Vector2(0.5f, 0f);
            yield return Seconds(0.6f);
            Assert.AreEqual(B.movement.swimSpeed * 0.5f, diver.Body.linearVelocity.x, 0.05f, "analog input keeps its magnitude");
            input.move = Vector2.zero;
            yield return Seconds(1.5f);
            Assert.Less(diver.Body.linearVelocity.magnitude, 0.2f, "damping stops the diver");
        }

        [UnityTest]
        public IEnumerator Kick_SpeedCostAndCooldown()
        {
            yield return TeleportAndSettle(new Vector2(8f, -3f));
            int kicks = 0;
            diver.Kicked += () => kicks++;
            input.move = Vector2.right;
            yield return Seconds(0.5f);
            float before = gm.Run.Breath.Current;
            input.Kick();
            yield return null;
            yield return new WaitForFixedUpdate();
            float cost = before - gm.Run.Breath.Current;
            Assert.AreEqual(1, kicks);
            Assert.That(cost, Is.InRange(B.kick.breathCost, B.kick.breathCost + 0.1f), "Kick costs 1.5 s of breath");
            yield return Seconds(0.1f);
            Assert.AreEqual(B.movement.swimSpeed * B.kick.speedMultiplier, diver.Body.linearVelocity.x, 0.1f, "Kick speed ×1.8");
            input.Kick();
            yield return Seconds(0.2f);
            Assert.AreEqual(1, kicks, "a second Kick inside the cooldown is ignored");
            yield return Seconds(B.kick.cooldown);
            input.Kick();
            yield return Seconds(0.1f);
            Assert.AreEqual(2, kicks, "Kick works again after the cooldown");
            yield return Seconds(B.kick.duration + 0.4f);
            Assert.AreEqual(B.movement.swimSpeed, diver.Body.linearVelocity.x, 0.15f, "back to swim speed after the Kick");
        }

        [UnityTest]
        public IEnumerator Surface_RefillsBreath_AndIsACeiling()
        {
            gm.Run.Breath.Sting(0.6f);
            yield return TeleportAndSettle(new Vector2(40f, 0f));
            float before = gm.Run.Breath.Current;
            input.move = Vector2.up;
            yield return Seconds(0.5f);
            float gained = gm.Run.Breath.Current - before;
            Assert.AreEqual(B.breath.surfaceRefillFraction * gm.Run.Breath.Max * 0.5f, gained, 0.6f);
            Assert.LessOrEqual(diver.transform.position.y, 0.001f, "the diver cannot leave the water");
        }

        [UnityTest]
        public IEnumerator Boat_StartsAtLadder_StopsTime_ReArms_DiveReturns()
        {
            float lx = gm.ladderX;
            yield return TeleportAndSettle(new Vector2(lx, -2.5f));
            Assert.IsTrue(gm.BoatArmed, "diving below the re-arm depth arms the boat");
            yield return TeleportAndSettle(new Vector2(lx + B.boat.ladderRadius - 0.2f, 0f));
            yield return Until(() => gm.Mode == GameMode.Boat, 3f, "Boat mode");
            Assert.AreEqual(0f, Time.timeScale, "Boat mode stops gameplay time");
            Assert.AreEqual(gm.Run.Breath.Max, gm.Run.Breath.Current, 1e-3f, "breath refills on the dhow");
            yield return Until(() => !gm.Selling, 3f, "sale");
            gm.Dive();
            yield return Until(() => gm.Mode == GameMode.Dive, 2f, "Dive mode");
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(lx, diver.transform.position.x, 0.05f, "back in the water under the ladder");
            Assert.Less(diver.transform.position.y, -0.5f);
            Assert.IsFalse(gm.BoatArmed);
            yield return TeleportAndSettle(new Vector2(lx + 1f, 0f));
            yield return Seconds(0.3f);
            Assert.AreEqual(GameMode.Dive, gm.Mode, "leaving the boat does not trigger it again");
            yield return TeleportAndSettle(new Vector2(lx + B.boat.rearmDistance + 0.5f, -0.1f));
            Assert.IsTrue(gm.BoatArmed, "moving away re-arms the boat");
            yield return TeleportAndSettle(new Vector2(lx + 1f, 0f));
            yield return Until(() => gm.Mode == GameMode.Boat, 3f, "Boat mode again");
        }

        [UnityTest]
        public IEnumerator Market_SellsPearls_AndBuysUpgrade()
        {
            gm.Run.Basket.TryAdd(PearlType.Large);
            gm.Run.Basket.TryAdd(PearlType.Large);
            gm.Run.Basket.TryAdd(PearlType.Small);
            yield return TeleportAndSettle(new Vector2(gm.ladderX, -2.5f));
            yield return TeleportAndSettle(new Vector2(gm.ladderX, 0f));
            yield return Until(() => gm.Mode == GameMode.Boat && !gm.Selling, 5f, "sale finished");
            Assert.AreEqual(60, gm.Run.Wallet.Rupees);
            Assert.AreEqual(0, gm.Run.Basket.Count);
            Assert.AreEqual(PurchaseResult.Bought, gm.Buy(UpgradeId.Lungs));
            Assert.AreEqual(20, gm.Run.Wallet.Rupees);
            Assert.AreEqual(PurchaseResult.CannotAfford, gm.Buy(UpgradeId.Lungs));
            Assert.IsFalse(gm.boat.cards[0].buy.interactable, "Buy is disabled when unaffordable");
        }

        Oyster ShallowOyster()
        {
            Oyster best = null;
            foreach (var o in gm.oysters)
                if (o.Zone == Zone.Shallows && o.State == OysterState.Closed && (best == null || o.transform.position.y > best.transform.position.y)) best = o;
            return best;
        }

        [UnityTest]
        public IEnumerator Oyster_OpensRollsAndRegrowsAfter60s()
        {
            var o = ShallowOyster();
            Assert.IsNotNull(o);
            int opened = gm.Run.Stats.Found[0] + gm.Run.Stats.Found[1] + gm.Run.Stats.Found[2] + gm.Run.Stats.Found[3];
            yield return TeleportAndSettle((Vector2)o.transform.position + new Vector2(0f, 0.45f));
            yield return Until(() => o.State != OysterState.Closed, 2f, "oyster opening");
            int after = gm.Run.Stats.Found[0] + gm.Run.Stats.Found[1] + gm.Run.Stats.Found[2] + gm.Run.Stats.Found[3];
            Assert.AreEqual(opened + 1, after, "one loot roll");
            Assert.AreEqual(o.LastRoll == PearlType.None ? 0 : 1, gm.Run.Basket.Count);
            float openedAt = o.OpenedAt;
            yield return Seconds(B.oysters.openTime + 0.05f);
            Assert.AreEqual(OysterState.Open, o.State);
            yield return TeleportAndSettle(new Vector2(40f, 0f)); // wait at the surface, away from the ladder
            Time.timeScale = 20f;
            yield return Until(() => o.State == OysterState.Closed, 10f, "oyster regrow");
            Time.timeScale = 1f;
            Assert.GreaterOrEqual(Time.time - openedAt, B.oysters.regrowTime - 0.2f);
        }

        [UnityTest]
        public IEnumerator Oyster_FullBasketStaysClosed()
        {
            while (!gm.Run.Basket.IsFull) gm.Run.Basket.TryAdd(PearlType.Small);
            var o = ShallowOyster();
            yield return TeleportAndSettle((Vector2)o.transform.position + new Vector2(0f, 0.45f));
            yield return Seconds(0.5f);
            Assert.AreEqual(OysterState.Closed, o.State);
            Assert.Contains(Loc.T("popup.basket_full"), gm.Feedback.History); // in the current language
        }

        [UnityTest]
        public IEnumerator Faint_FullFlow_ThirdFaintLoadsGameOver()
        {
            int lives = gm.Run.Lives;
            gm.Run.Basket.TryAdd(PearlType.Rare);
            gm.clam.Take(gm, diver);
            Assert.IsTrue(gm.Run.CarryingDana);
            gm.Run.Breath.Sting(1f);
            yield return Until(() => gm.Mode == GameMode.Boat, 6f, "faint → boat");
            Assert.AreEqual(lives - 1, gm.Run.Lives, "a life is lost");
            Assert.AreEqual(0, gm.Run.Basket.Count, "the basket is lost");
            Assert.IsFalse(gm.Run.CarryingDana);
            Assert.IsTrue(gm.clam.HasDana, "Al-Dana is back in its clam");
            yield return Until(() => gm.faintOverlay.group.alpha < 0.01f, 3f, "the fade clears");
            yield return Until(() => !gm.Selling, 3f, "sale");
            gm.Dive();
            yield return Until(() => gm.Mode == GameMode.Dive, 2f, "dive after faint");
            Assert.IsTrue(diver.Invulnerable);
            Assert.That(diver.InvulnerableRemaining, Is.InRange(B.lives.invulnerabilityAfterFaint - 0.2f, B.lives.invulnerabilityAfterFaint + 0.01f));
            while (gm.Run.Lives > 1)
            {
                gm.Run.Breath.Sting(1f);
                yield return Until(() => gm.Mode == GameMode.Boat, 6f, "faint → boat");
                yield return Until(() => !gm.Selling, 3f, "sale");
                gm.Dive();
                yield return Until(() => gm.Mode == GameMode.Dive, 2f, "dive");
            }
            gm.Run.Breath.Sting(1f);
            yield return Until(() => SceneManager.GetActiveScene().name == "GameOver", 10f, "GameOver scene");
            Assert.IsNotNull(SceneFlow.LastResult);
            Assert.IsFalse(SceneFlow.LastResult.won);
            Assert.AreEqual(3, SceneFlow.LastResult.faints);
        }

        [UnityTest]
        public IEnumerator Jellyfish_StingKnockbackInvulnerability()
        {
            var j = gm.jellyfish[0];
            Isolate(keepJelly: j);
            Vector2 start = (Vector2)j.transform.position + new Vector2(0.4f, 0f); // knocked to the right, into open water
            // breath is read every frame up to the sting, so only the sting frame's own drain is in the loss: a slow
            // editor frame (up to maximumDeltaTime) before the sting no longer counts as sting damage (bug B020)
            float before = gm.Run.Breath.Current, frameDrain = 0f;
            diver.Teleport(start);
            float end = Time.realtimeSinceStartup + 3f;
            while (!diver.Invulnerable)
            {
                before = gm.Run.Breath.Current;
                yield return null;
                frameDrain = gm.Run.Breath.DrainRate(Zone.Deep) * Time.deltaTime;
                if (Time.realtimeSinceStartup > end) Assert.Fail("timed out waiting for sting");
            }
            float lost = before - gm.Run.Breath.Current;
            float sting = j.Spec.stingFraction * gm.Run.Breath.Max;
            Assert.That(lost, Is.InRange(sting, sting + frameDrain + 0.05f), "sting removes 20 % of max");
            Assert.That(diver.InvulnerableRemaining, Is.InRange(j.Spec.invulnerability - 0.1f, j.Spec.invulnerability));
            yield return Seconds(0.35f);
            Assert.That(Vector2.Distance(diver.transform.position, start), Is.InRange(j.Spec.knockback - 0.3f, j.Spec.knockback + 0.3f), "knockback 2 u");
            float mid = gm.Run.Breath.Current;
            yield return TeleportAndSettle(j.transform.position);
            yield return Seconds(0.1f);
            Assert.Greater(gm.Run.Breath.Current, mid - j.Spec.stingFraction * gm.Run.Breath.Max * 0.5f, "no second sting while invulnerable");
        }

        [UnityTest]
        public IEnumerator Shark_WarningChaseCooldown_NeverLeavesDeep()
        {
            var s = gm.sharks[0];
            Isolate();
            Vector2 sp = s.transform.position;
            yield return TeleportAndSettle(sp + new Vector2(0f, 2.2f));
            yield return Until(() => s.State == SharkState.Warning, 1f, "warning");
            diver.Teleport(new Vector2(46.5f, -21.5f)); // in the Middle, out of reach
            float warnStart = Time.time;
            yield return Until(() => s.State == SharkState.Chase, 2f, "chase");
            Assert.AreEqual(s.Spec.warning, Time.time - warnStart, 0.15f, "warning lasts 0.6 s");
            float chaseStart = Time.time;
            float topY = s.DeepTopY;
            while (s.State == SharkState.Chase)
            {
                Assert.LessOrEqual(s.transform.position.y, topY - s.HalfHeight + 0.01f, "the shark never leaves the Deep");
                diver.Teleport(new Vector2(46.5f, -21.5f));
                if (Time.time - chaseStart > s.Spec.chaseMax + 1f) Assert.Fail("chase did not end");
                yield return null;
            }
            Assert.AreEqual(s.Spec.chaseMax, Time.time - chaseStart, 0.2f, "chase lasts at most 3 s");
            Assert.IsFalse(s.CanNotice, "cooldown after a chase");
            Assert.AreEqual(s.Spec.cooldown, s.CooldownRemaining, 0.2f);
        }

        [UnityTest]
        public IEnumerator Shark_BiteFaints()
        {
            var s = gm.sharks[0];
            Isolate();
            int lives = gm.Run.Lives;
            yield return TeleportAndSettle(s.transform.position);
            yield return Until(() => gm.Mode == GameMode.Fainting || gm.Mode == GameMode.Boat, 2f, "bite → faint");
            yield return Until(() => gm.Mode == GameMode.Boat, 6f, "boat");
            Assert.AreEqual(lives - 1, gm.Run.Lives);
        }

        [UnityTest]
        public IEnumerator Vent_Restores20Percent_ThenRests30s()
        {
            AirVent v = gm.vents[0];
            Isolate(keepVents: true);
            gm.Run.Breath.Sting(0.6f);
            float before = gm.Run.Breath.Current;
            yield return TeleportAndSettle((Vector2)v.transform.position + new Vector2(0.5f, 1.3f));
            yield return Until(() => !v.Active, 1f, "vent used");
            float gained = gm.Run.Breath.Current - before;
            Assert.That(gained, Is.InRange(B.vent.restoreFraction * gm.Run.Breath.Max - 0.3f, B.vent.restoreFraction * gm.Run.Breath.Max));
            Assert.AreEqual(B.vent.rest, v.RestRemaining, 0.2f);
            yield return TeleportAndSettle(new Vector2(40f, 0f));
            Time.timeScale = 20f;
            yield return Until(() => v.Active, 5f, "vent active again");
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Win_AlDanaToTheDhow_LoadsVictoryWithScore()
        {
            gm.Run.Wallet.Earn(70);
            gm.clam.Take(gm, diver);
            yield return TeleportAndSettle(new Vector2(gm.ladderX, -2.5f));
            yield return TeleportAndSettle(new Vector2(gm.ladderX, 0f));
            yield return Until(() => SceneManager.GetActiveScene().name == "Victory", 15f, "Victory scene");
            var r = SceneFlow.LastResult;
            Assert.IsTrue(r.won);
            Assert.IsTrue(r.alDana);
            Assert.AreEqual(70 + 100 * r.livesLeft + 500, r.score);
            Assert.AreEqual(3, r.livesLeft);
        }

        [UnityTest]
        public IEnumerator Pause_StopsGameplay()
        {
            gm.pause.Open(gm);
            Assert.AreEqual(0f, Time.timeScale);
            float b = gm.Run.Breath.Current;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(b, gm.Run.Breath.Current, 1e-4f, "no breath drain while paused");
            gm.pause.Resume();
            Assert.AreEqual(1f, Time.timeScale);
        }
    }
}
