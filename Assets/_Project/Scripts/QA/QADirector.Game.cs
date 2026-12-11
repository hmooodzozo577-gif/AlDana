using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlDana
{
    /// <summary>QA hooks into the Game scene. The Game scene registers ForceEnd so QA can reach the end screens quickly.</summary>
    public static class GameHooks
    {
        public static System.Action<bool> ForceEnd;
    }

    public partial class QADirector
    {
        IEnumerator ScenesFromGame()
        {
            GameHooks.ForceEnd?.Invoke(false);
            yield return WaitScene(SceneId.GameOver);
            yield return Shot("GameOver");
            yield return ClickAndWait("Button_Retry", SceneId.Game);
            yield return WaitRealtime(1.0f);
            GameHooks.ForceEnd?.Invoke(true);
            yield return WaitScene(SceneId.Victory, 40f);
            yield return Shot("Victory");
        }

        IEnumerator PickGameplay(string name)
        {
            switch (name)
            {
                case "shapes": return ShapesScenario();
                case "full":
                case "video": return FullScenario(); // the gameplay video records the same unstaged full run
                case "faint": return FaintScenario();
            }
            return null;
        }

        static GameModeController GM => GameModeController.Instance;

        IEnumerator WaitMode(GameMode m, float timeout = 15f)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (Time.realtimeSinceStartup < end && (GM == null || GM.Mode != m)) yield return null;
            if (GM == null || GM.Mode != m) Log("WARN", "mode not reached: " + m);
        }

        IEnumerator StartGame()
        {
            yield return WaitScene(SceneId.MainMenu);
            yield return ClickAndWait("Button_Play", SceneId.Game);
            yield return WaitMode(GameMode.Dive, 60f);
            yield return WaitRealtime(0.5f);
        }

        IEnumerator LeaveBoat()
        {
            float end = Time.realtimeSinceStartup + 10f;
            while (GM != null && GM.Selling && Time.realtimeSinceStartup < end) yield return null;
            // bug B011: after delivering Al-Dana the market closes for Victory, so there is no Dive button to press
            if (GM == null || GM.Run.DanaDelivered || GM.Mode == GameMode.Victory) yield break;
            Click("Button_Dive");
            yield return WaitMode(GameMode.Dive, 5f);
            yield return WaitRealtime(0.3f);
        }

        /// <summary>Buys what it can afford, Lungs first, through the market's real Buy buttons.</summary>
        IEnumerator Shop()
        {
            bool bought = true;
            while (bought && GM != null)
            {
                bought = false;
                foreach (var id in new[] { UpgradeId.Lungs, UpgradeId.Swimming, UpgradeId.Dayyin })
                {
                    if (!GM.Run.Upgrades.CanBuy(id, GM.Run.Wallet)) continue;
                    if (Click("Button_Buy_" + id)) { bought = true; yield return WaitRealtime(0.4f); break; }
                }
            }
        }

        // ------------------------------------------------------------------ shapes stage captures (M1)
        IEnumerator ShapesScenario()
        {
            yield return StartGame();
            var ap = new Autopilot(GM);
            yield return Shot("DIVE_B_greybox_start_at_dhow");
            // dive 1: shallow oysters
            var o = ap.NextOyster(out var path);
            if (o != null)
            {
                yield return ap.Follow(path, () => o.State != OysterState.Closed, (Vector2)o.transform.position + new Vector2(0f, 0.45f));
                yield return WaitRealtime(0.25f);
                yield return Shot("DIVE_C_oyster_opened_popup");
            }
            yield return ap.OysterTrip();
            yield return WaitMode(GameMode.Boat, 20f);
            yield return WaitRealtime(0.6f);
            yield return Shot("BOAT_C_market_sale_tally");
            yield return WaitRealtime(2.0f);
            yield return Shot("BOAT_A_dhow_crew_and_market");
            yield return Shop();
            yield return Shot("BOAT_C_upgrade_bought");
            yield return LeaveBoat();
            yield return Shot("BOAT_B_leaving_the_dhow");
            // dive 2: toward the first jellyfish and the Middle vent
            if (GM.jellyfish.Count > 0)
            {
                var j = GM.jellyfish[0];
                yield return ap.GoTo((Vector2)j.home + new Vector2(-4.5f, 0f));
                yield return Shot("DIVE_A_jellyfish_shapes_middle");
            }
            foreach (var v in GM.vents)
                if (v != null && Bootstrap.Db.Balance.zones.ZoneAtY(v.transform.position.y) == Zone.Middle)
                {
                    yield return ap.GoTo((Vector2)v.transform.position + new Vector2(0.5f, 1.2f), () => !v.Active);
                    yield return WaitRealtime(0.1f);
                    yield return Shot("DIVE_C_vent_breath_restored");
                }
            yield return ap.GoHome();
            yield return WaitMode(GameMode.Boat, 20f);
            yield return LeaveBoat();
            // dive 3: down to the trench to see the shark, then hold until breath runs low and the diver faints
            if (GM.sharks.Count > 0)
            {
                var s = GM.sharks[0];
                yield return ap.GoTo(new Vector2(s.waypoints.Count > 0 ? s.waypoints[0].x : s.transform.position.x, -23.5f));
                yield return Shot("DIVE_A_shark_shapes_deep");
                yield return ap.GoTo((Vector2)s.transform.position + new Vector2(0f, 2.5f), () => s.State != SharkState.Patrol);
                yield return WaitRealtime(0.3f);
                yield return Shot("DIVE_C_shark_warning");
            }
            float end = Time.realtimeSinceStartup + 40f;
            bool warned = false;
            while (GM != null && GM.Mode == GameMode.Dive && Time.realtimeSinceStartup < end)
            {
                ap.Input.move = Vector2.zero;
                if (!warned && GM.Run.Breath.Warning) { warned = true; yield return Shot("DIVE_C_low_breath_warning"); }
                yield return null;
            }
            yield return WaitRealtime(0.7f);
            yield return Shot("DIVE_C_faint_saib_pulls_you_up");
            yield return WaitMode(GameMode.Boat, 10f);
            yield return WaitRealtime(1.0f);
            yield return Shot("BOAT_B_back_on_dhow_after_faint");
            Log("RESULT", $"rupees={GM.Run.Wallet.Rupees} lives={GM.Run.Lives}");
            Finish(0);
        }

        // ------------------------------------------------------------------ a full run that earns, upgrades and wins
        IEnumerator FullScenario()
        {
            yield return StartGame();
            var ap = new Autopilot(GM);
            yield return Shot("full_start");
            int trips = 0;
            float limit = Time.realtimeSinceStartup + QACommandLine.TimeoutSeconds - 60f;
            while (Time.realtimeSinceStartup < limit && SceneManager.GetActiveScene().name == "Game" && GM != null)
            {
                if (GM.Mode == GameMode.Victory || GM.Run.DanaDelivered) { yield return null; continue; }
                if (GM.Mode == GameMode.Boat)
                {
                    yield return Shop();
                    yield return LeaveBoat();
                    continue;
                }
                if (GM.Mode != GameMode.Dive) { yield return null; continue; }
                trips++;
                float need = ap.DanaRoundTrip();
                // margin: 6 s, plus one hold at the top of the shaft lane (Middle, 1.5x)
                bool goDana = need + 6f + ap.MaxLaneWait * 1.5f <= GM.Run.Breath.Max && GM.clam != null && GM.clam.HasDana;
                Log("PLAN", $"trip={trips} dana_round_trip={need:F1} breath_max={GM.Run.Breath.Max:F1} rupees={GM.Run.Wallet.Rupees} go_dana={goDana}");
                if (goDana)
                {
                    yield return ap.DanaTrip();
                    if (GM != null && GM.Run.CarryingDana) yield return Shot("full_carrying_al_dana");
                }
                else yield return ap.OysterTrip();
                float wait = Time.realtimeSinceStartup + 8f;
                while (GM != null && GM.Mode == GameMode.Dive && Time.realtimeSinceStartup < wait) yield return null;
                if (GM != null && GM.Mode == GameMode.Dive)
                {
                    Log("WARN", "trip did not end at the boat: " + ap.LastAbort);
                    yield return ap.GoHome();
                }
            }
            float sceneWait = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < sceneWait && SceneManager.GetActiveScene().name == "Game") yield return null;
            yield return WaitRealtime(1.0f);
            string scene = SceneManager.GetActiveScene().name;
            var r = SceneFlow.LastResult;
            yield return WaitRealtime(4.0f);
            yield return Shot("full_end_" + scene);
            if (r != null)
                Log("RESULT", $"scene={scene} won={r.won} score={r.score} earned={r.rupeesEarned} lives={r.livesLeft} faints={r.faints} time={r.timeSeconds:F1} deepest={r.deepestMetres:F1} small={r.small} large={r.large} rare={r.rare} empty={r.empty} trips={trips}");
            Finish(scene == "Victory" ? 0 : 1);
        }

        // ------------------------------------------------------------------ three faints → GameOver
        IEnumerator FaintScenario()
        {
            yield return StartGame();
            var ap = new Autopilot(GM);
            for (int i = 1; i <= 3 && GM != null; i++)
            {
                if (GM.Mode == GameMode.Boat) yield return LeaveBoat();
                yield return ap.GoTo(new Vector2(40.5f, -15f));
                ap.Input.move = Vector2.zero;
                while (GM != null && GM.Mode == GameMode.Dive) yield return null;
                yield return WaitRealtime(0.8f);
                yield return Shot($"faint_{i}");
                if (i < 3) yield return WaitMode(GameMode.Boat, 10f);
            }
            yield return WaitScene(SceneId.GameOver, 20f);
            yield return WaitRealtime(3.0f);
            yield return Shot("faint_gameover");
            var r = SceneFlow.LastResult;
            if (r != null) Log("RESULT", $"won={r.won} faints={r.faints} lives={r.livesLeft} score={r.score}");
            Finish(SceneManager.GetActiveScene().name == "GameOver" ? 0 : 1);
        }
    }
}
