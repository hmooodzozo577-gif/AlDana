using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace AlDana
{
    /// <summary>
    /// Runs the Game scene (D2–D12, 7.3): the run, Dive and Boat modes, boarding and re-arming at the ladder,
    /// the market sale, faints and lives, pause, Al-Dana and the end of the run.
    /// </summary>
    public class GameModeController : MonoBehaviour
    {
        public static GameModeController Instance { get; private set; }

        [Header("Scene objects")]
        public DiverController diver;
        public CameraFollow cameraFollow;
        public GameFeedback feedback;
        public TipService tips;
        public Hud hud;
        public BoatPanel boat;
        public PauseMenu pause;
        public FaintOverlay faintOverlay;
        public StoryPlayer intro;
        public Transform dhow;

        [Header("Level")]
        public float boatX = 24.5f, ladderX = 26f;
        public float diveStartDepth = 1.0f;
        public string musicDive = "mus_dive", musicBoat = "mus_boat", ambSurface = "amb_surface", ambUnderwater = "amb_underwater";
        public TextAsset levelMap, levelMeta;
        public List<Oyster> oysters = new List<Oyster>();
        public GiantClam clam;
        public List<AirVent> vents = new List<AirVent>();
        public List<Jellyfish> jellyfish = new List<Jellyfish>();
        public List<Shark> sharks = new List<Shark>();

        public GameMode Mode { get; private set; } = GameMode.Intro;
        public RunState Run { get; private set; }
        public DiverController Diver => diver;
        public GameFeedback Feedback => feedback;
        public TipService Tips => tips;
        public bool BoatArmed { get; private set; }
        public bool Selling { get; private set; }
        public bool Paused => pause != null && pause.IsOpen;
        public Zone CurrentZone { get; private set; }
        public int SoldThisTrip { get; private set; }
        public int EarnedThisTrip { get; private set; }
        public readonly int[] SoldByType = new int[4];

        /// <summary>Raised on mode changes (HUD, QA, tests).</summary>
        public event Action<GameMode> ModeChanged;

        BalanceData B => Run.B;
        bool pendingInvulnerability, sharkChasing, ending;
        int diveCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
            GameHooks.ForceEnd = ForceEnd;
            NewRun();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (GameHooks.ForceEnd == ForceEnd) GameHooks.ForceEnd = null;
            if (Time.timeScale == 0f && SceneFlow.Instance != null && !SceneFlow.Instance.Busy) Time.timeScale = 1f;
        }

        void NewRun()
        {
            var db = Bootstrap.Db;
            int seed = QACommandLine.Active && QACommandLine.Seed >= 0 ? QACommandLine.Seed : Environment.TickCount & 0x7fffffff;
            Run = new RunState(db.Balance, db.loot.rows, db.upgrades.upgrades, seed);
            foreach (var kv in QACommandLine.Upgrades) Run.Upgrades.SetLevel(kv.Key, kv.Value);
            Run.ApplyUpgrades(true);
            Run.Breath.Emptied += () => Faint("breath");
            Run.Breath.WarningChanged += OnBreathWarning;
            diver.Run = Run;
            Debug.Log($"[AlDana] run seed {seed}");
            Log("run_start", $"seed={seed}");
        }

        IEnumerator Start()
        {
            if (hud != null) hud.Bind(this);
            if (diver != null) diver.Kicked += OnDiverKicked;
            if (boat != null) boat.Bind(this);
            diver.ControlEnabled = false;
            diver.Teleport(new Vector2(ladderX, 0f));
            if (cameraFollow != null) { cameraFollow.target = diver.transform; cameraFollow.SnapToTarget(); }
            yield return PlayIntroIfNeeded();
            StartDive(true);
        }

        IEnumerator PlayIntroIfNeeded()
        {
            bool skip = SceneFlow.SkipIntroNextGame || SceneFlow.IntroPlayedThisLaunch || intro == null || !intro.HasStory;
            SceneFlow.SkipIntroNextGame = false;
            if (skip) yield break;
            SceneFlow.IntroPlayedThisLaunch = true;
            Mode = GameMode.Intro;
            if (hud != null) hud.SetVisible(false);
            yield return intro.Play();
            if (hud != null) hud.SetVisible(true);
        }

        // ------------------------------------------------------------------ dive
        void StartDive(bool first)
        {
            diver.Teleport(first ? new Vector2(ladderX, 0f) : new Vector2(ladderX, -diveStartDepth));
            diver.visual.gameObject.SetActive(true);
            BoatArmed = false;
            if (pendingInvulnerability)
            {
                diver.SetInvulnerable(B.lives.invulnerabilityAfterFaint);
                pendingInvulnerability = false;
            }
            if (cameraFollow != null) cameraFollow.framingBoat = false;
            SetMode(GameMode.Dive);
            diveCount++;
            StartCoroutine(EnableControlNextFrame());
            var am = AudioManager.Instance;
            if (am != null)
            {
                am.PlayDiveStems(musicDive + "_calm", musicDive + "_danger");
                am.SetDanger(Run.Breath.Warning || sharkChasing);
            }
            if (diver.animator != null) diver.animator.Release();
            Crew?.Set(DhowCrew.Pose.Idle);
            if (!first)
            {
                feedback.Sfx("sfx_diver_splash_in");
                VfxService.Spawn("vfx_splash_in", new Vector3(diver.transform.position.x, 0f, 0f));
                VfxService.Spawn("vfx_kick_bubbles", new Vector3(diver.transform.position.x, -0.6f, 0f));
            }
            Log("dive", $"n={diveCount} lungs={Run.Upgrades.Level(UpgradeId.Lungs)} dayyin={Run.Upgrades.Level(UpgradeId.Dayyin)} swim={Run.Upgrades.Level(UpgradeId.Swimming)} breath_max={Run.Breath.Max:F1}");
        }

        IEnumerator EnableControlNextFrame()
        {
            yield return null; // the Space that pressed Dive must not also Kick
            if (Mode == GameMode.Dive)
            {
                diver.ResetKick();
                diver.ControlEnabled = true;
            }
        }

        void Update()
        {
            if (Mode == GameMode.Dive || Mode == GameMode.Boat)
            {
                if (!Paused && !ending && (pause == null || pause.ClosedFrame != Time.frameCount) && (GameInput.Pause.WasPressedThisFrame() || GameInput.BoatPause.WasPressedThisFrame()))
                {
                    if (pause != null) pause.Open(this);
                    return;
                }
            }
            if (Paused) return;
            if (Mode == GameMode.Dive || Mode == GameMode.Boat) Run.Stats.TimeSeconds += Time.unscaledDeltaTime;
            if (Mode == GameMode.Dive) DiveUpdate();
            else if (Mode == GameMode.Boat && !ending && GameInput.BoatDive.WasPressedThisFrame())
            {
                var sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                if (sel == null || (boat != null && sel == boat.diveButton.gameObject)) Dive();
            }
        }

        void DiveUpdate()
        {
            float dt = Time.deltaTime;
            Vector2 p = diver.transform.position;
            var zone = B.zones.ZoneAtY(p.y);
            if (zone != CurrentZone)
            {
                CurrentZone = zone;
                if (zone == Zone.Deep) tips.Fire("enterDeep");
                Log("zone", ZoneNames.Upper(zone));
            }
            Run.Stats.Depth(B.zones.DepthAt(p.y));
            if (p.y < -1.0f && tips.Fire("firstDive")) firstDiveTime = Time.time;
            AudioManager.Instance?.SetUnderwater(p.y < -0.35f);
            Run.Breath.Tick(dt, zone, diver.AtSurface);
            if (Mode != GameMode.Dive) return; // fainted during the tick

            float dx = Mathf.Abs(p.x - ladderX);
            if (!BoatArmed && (p.y < -B.boat.rearmDepth || dx > B.boat.rearmDistance)) BoatArmed = true;
            if (BoatArmed && diver.AtSurface && dx <= B.boat.ladderRadius) StartCoroutine(EnterBoat(true));

            UpdateTipTriggers(p);
        }

        // ------------------------------------------------------------------ first-time tips (P1 specs/tips.json triggers)
        float firstDiveTime = -1f;
        bool kickedThisRun;
        Camera tipCamera;

        void OnDiverKicked() => kickedThisRun = true;

        bool OnScreen(Vector3 world)
        {
            if (tipCamera == null) tipCamera = Camera.main;
            if (tipCamera == null) return false;
            var v = tipCamera.WorldToViewportPoint(world);
            return v.x > 0.02f && v.x < 0.98f && v.y > 0.02f && v.y < 0.98f;
        }

        void UpdateTipTriggers(Vector2 p)
        {
            if (firstDiveTime >= 0f && !kickedThisRun && Time.time - firstDiveTime >= 8f) tips.Fire("firstDive+8s");
            if (!tips.HasFired("firstOysterNear"))
                foreach (var o in oysters)
                    if (o != null && o.State == OysterState.Closed && Vector2.Distance(o.transform.position, p) < 3f) { tips.Fire("firstOysterNear"); break; }
            if (!tips.HasFired("firstJellyfishOnScreen"))
                foreach (var j in jellyfish)
                    if (j != null && OnScreen(j.transform.position)) { tips.Fire("firstJellyfishOnScreen"); break; }
            if (!tips.HasFired("firstVentOnScreen"))
                foreach (var v in vents)
                    if (v != null && v.Active && OnScreen(v.transform.position)) { tips.Fire("firstVentOnScreen"); break; }
        }

        void OnBreathWarning(bool on)
        {
            var am = AudioManager.Instance;
            if (on)
            {
                if (Mode == GameMode.Dive) tips.Fire("lowBreath");
                am?.StartLoop(this, "sfx_diver_heartbeat");
            }
            else am?.StopLoop(this, "sfx_diver_heartbeat");
            am?.SetDanger(on || sharkChasing);
        }

        public void SetSharkChasing(bool on)
        {
            sharkChasing = on;
            AudioManager.Instance?.SetDanger(on || Run.Breath.Warning);
        }

        public void OnOysterOpened(Oyster o, PearlType t)
        {
            var pos = o.transform.position + Vector3.up * 0.8f;
            if (t == PearlType.None)
            {
                feedback.Popup(pos, Loc.T("popup.empty"), Palette.UIText);
                feedback.Sfx("sfx_world_empty");
            }
            else
            {
                feedback.Popup(pos, Loc.F("popup.pearl", PearlNames.Display(t)), t == PearlType.Rare ? Palette.PearlRare : Palette.UIGold);
                VfxService.Spawn(t == PearlType.Small ? "vfx_pearl_sparkle_small" : t == PearlType.Large ? "vfx_pearl_sparkle_large" : "vfx_pearl_sparkle_rare",
                    o.transform.position + Vector3.up * 0.35f);
                if (diver.animator != null) diver.animator.PlayOnce("collect", 0.3f);
                feedback.Sfx(t == PearlType.Small ? "sfx_world_pearl_small" : t == PearlType.Large ? "sfx_world_pearl_large" : "sfx_world_pearl_rare");
                if (hud != null) hud.PulseBasket(t);
            }
            Log("oyster", $"{ZoneNames.Key(o.Zone)},{(t == PearlType.None ? "empty" : t.ToString().ToLowerInvariant())},basket={Run.Basket.Count}/{Run.Basket.Capacity}");
            if (Run.Basket.IsFull) tips.Fire("basketFull");
        }

        public void OnDanaTaken() => Log("dana_taken");

        // ------------------------------------------------------------------ boat
        IEnumerator EnterBoat(bool board)
        {
            SetMode(GameMode.Boarding);
            if (tips != null) tips.Hide();
            diver.ControlEnabled = false;
            diver.Body.linearVelocity = Vector2.zero;
            AudioManager.Instance?.StopLoop(this, "sfx_diver_heartbeat");
            if (board)
            {
                feedback.Sfx("sfx_diver_splash_out");
                feedback.Sfx("sfx_diver_gasp");
                VfxService.Spawn("vfx_splash_out", new Vector3(diver.transform.position.x, 0f, 0f));
                if (diver.animator != null) diver.animator.Hold("board");
                Crew?.Set(DhowCrew.Pose.Pull);
                yield return new WaitForSecondsRealtime(0.35f);
            }
            diver.visual.gameObject.SetActive(false);
            diver.Teleport(new Vector2(ladderX, 0f));
            if (cameraFollow != null)
            {
                cameraFollow.boatFocus = new Vector2(boatX, 1.5f);
                cameraFollow.framingBoat = true;
            }
            Time.timeScale = 0f;
            Run.Breath.Refill();
            SetMode(GameMode.Boat);
            var am = AudioManager.Instance;
            if (am != null)
            {
                am.SetUnderwater(false);
                am.PlayMusic(musicBoat);
                am.PlayAmbience(ambSurface);
            }
            SoldThisTrip = EarnedThisTrip = 0;
            Array.Clear(SoldByType, 0, SoldByType.Length);
            if (boat != null) boat.Open();
            Log("boat", $"basket={Run.Basket.Count} rupees={Run.Wallet.Rupees} lives={Run.Lives} dana={Run.CarryingDana}");
            yield return SellRoutine();
            if (Run.CarryingDana) StartCoroutine(VictoryRoutine());
        }

        IEnumerator SellRoutine()
        {
            Selling = true;
            while (Run.Basket.Count > 0)
            {
                var t = Run.SellOne(out int value);
                SoldThisTrip++;
                EarnedThisTrip += value;
                SoldByType[(int)t]++;
                feedback.Sfx("sfx_boat_coin_tick");
                if (boat != null) boat.Refresh();
                if (fastSale) continue;
                float end = Time.unscaledTime + B.boat.saleTickSeconds;
                while (Time.unscaledTime < end && !fastSale) yield return null;
            }
            fastSale = false;
            Selling = false;
            if (boat != null) boat.Refresh();
            if (SoldThisTrip > 0) Log("sold", $"pearls={SoldThisTrip} rupees={EarnedThisTrip} total={Run.Wallet.Rupees}");
        }

        bool fastSale;

        /// <summary>Buys the next level of an upgrade (the market's Buy buttons).</summary>
        public PurchaseResult Buy(UpgradeId id)
        {
            var r = Run.Upgrades.TryBuy(id, Run.Wallet);
            if (r == PurchaseResult.Bought)
            {
                feedback.Sfx("sfx_boat_purchase");
                AudioManager.Instance?.Play("mus_sting_upgrade");
                Log("buy", $"{id.ToString().ToLowerInvariant()}={Run.Upgrades.Level(id)} rupees={Run.Wallet.Rupees}");
            }
            else feedback.Sfx("sfx_boat_cannot_afford");
            if (boat != null) boat.Refresh();
            return r;
        }

        /// <summary>Leaves the boat: the panel closes and the diver is in the water under the ladder (D8).</summary>
        public void Dive()
        {
            if (Mode != GameMode.Boat || ending || Paused) return;
            if (Selling) { fastSale = true; return; }
            if (boat != null) boat.Close();
            Time.timeScale = 1f;
            AudioManager.Instance?.PlayAmbience(ambUnderwater);
            StartDive(false);
        }

        // ------------------------------------------------------------------ faint, win, lose
        /// <summary>A faint (D5) from empty breath or a shark bite.</summary>
        public void Faint(string reason)
        {
            if (Mode != GameMode.Dive || ending) return;
            StartCoroutine(FaintRoutine(reason));
        }

        IEnumerator FaintRoutine(string reason)
        {
            SetMode(GameMode.Fainting);
            diver.ControlEnabled = false;
            diver.Body.linearVelocity = Vector2.zero;
            feedback.Sfx("sfx_diver_faint");
            if (diver.animator != null) diver.animator.Hold("faint");
            AudioManager.Instance?.StopLoop(this, "sfx_diver_heartbeat");
            if (faintOverlay != null) yield return faintOverlay.FadeIn(B.lives.faintFade, Loc.T("faint.line"));
            bool over = Run.Faint(out int lost);
            if (clam != null && !clam.HasDana) clam.ReturnDana();
            Log("faint", $"reason={reason} lost={lost} lives={Run.Lives}");
            if (over)
            {
                EndRun(false);
                yield break;
            }
            pendingInvulnerability = true;
            feedback.Sfx("sfx_boat_rope_pull");
            Crew?.Set(DhowCrew.Pose.Pull);
            yield return EnterBoatAfterFaint();
        }

        IEnumerator EnterBoatAfterFaint()
        {
            var co = StartCoroutine(EnterBoat(false));
            yield return null;
            if (faintOverlay != null) yield return faintOverlay.FadeOut(0.5f);
            yield return co;
        }

        DhowCrew crew;
        DhowCrew Crew => crew != null ? crew : crew = dhow != null ? dhow.GetComponent<DhowCrew>() : null;

        IEnumerator VictoryRoutine()
        {
            ending = true;
            Run.DanaDelivered = true;
            Run.CarryingDana = false;
            SetMode(GameMode.Victory);
            if (boat != null) boat.ShowVictory();
            Crew?.Set(DhowCrew.Pose.Cheer);
            AudioManager.Instance?.StopMusic();
            AudioManager.Instance?.Play("mus_sting_victory");
            Log("victory", $"score={Run.Score}");
            yield return new WaitForSecondsRealtime(2.5f);
            EndRun(true);
        }

        void EndRun(bool won)
        {
            ending = true;
            var r = Run.ToResult(won);
            SceneFlow.LastResult = r;
            Log(won ? "end_victory" : "end_gameover", $"score={r.score} best={r.bestScore} earned={r.rupeesEarned} lives={r.livesLeft} time={r.timeSeconds:F1} deepest={r.deepestMetres:F1}");
            SetMode(won ? GameMode.Victory : GameMode.GameOver);
            AudioManager.Instance?.StopAllLoops();
            if (SceneFlow.Instance != null) SceneFlow.Instance.Load(won ? SceneId.Victory : SceneId.GameOver);
        }

        /// <summary>QA shortcut to the end screens.</summary>
        void ForceEnd(bool won)
        {
            if (ending) return;
            if (won) Run.DanaDelivered = true;
            EndRun(won);
        }

        // ------------------------------------------------------------------ pause
        public void Restart()
        {
            ending = true;
            SceneFlow.SkipIntroNextGame = true;
            SceneFlow.Instance.Load(SceneId.Game);
        }

        public void QuitToMenu()
        {
            ending = true;
            SceneFlow.Instance.Load(SceneId.MainMenu);
        }

        void SetMode(GameMode m)
        {
            if (Mode == m) return;
            Mode = m;
            ModeChanged?.Invoke(m);
        }

        public void Log(string ev, string detail = "") => QADirector.Instance?.Log(ev, detail);

        public Vector2 LadderPoint => new Vector2(ladderX, 0f);
    }
}
