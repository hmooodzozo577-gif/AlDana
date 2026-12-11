using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AlDana.EditorTools
{
    /// <summary>
    /// Builds the Game scene (7.2, 7.3): the level, the diver, the camera, the HUD, the market, Pause, the faint overlay,
    /// tips and the GameModeController that runs Dive and Boat modes.
    /// </summary>
    public static class GameSceneBuilder
    {
        public static void Build(GameDatabase db, UISkin skin)
        {
            UIFactory.Skin = skin;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefabs = LevelBuilder.BuildPrefabs();
            // the single-mode scene change and the prefab saves can reload the database asset, so read it again (bug B005)
            db = BalanceImporter.Database();
            if (db.balance == null || db.Balance == null) throw new System.Exception("GameDatabase has no balance; run Al-Dana/Import/Balance and Specs");
            var lvl = LevelBuilder.Build(db, prefabs);

            // camera
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Sea80;
            camGo.transform.position = new Vector3(lvl.data.ladderX, -2f, -10f);
            var follow = camGo.AddComponent<CameraFollow>();
            follow.boundsMin = lvl.data.boundsMin;
            follow.boundsMax = lvl.data.boundsMax;
            follow.target = lvl.diver.transform;
            camGo.AddComponent<AmbientVfx>();

            // UI: HUD, popups, tips, market, pause, faint (draw order = sibling order)
            var canvas = UIFactory.NewCanvas("GameUI", 10);
            var hud = Hud.Build(canvas.transform, skin, db.Balance);
            var popups = UIFactory.Stretch(canvas.transform, "Popups");
            var toastRt = UIFactory.Panel(canvas.transform, "TipToast", new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(1180f, 96f), null, null, "ui_panel_toast");
            var toastGroup = toastRt.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            var toastText = UIFactory.TextIn(toastRt, "", 34f, Palette.UIText, TextAlignmentOptions.Center, false, FontStyles.Bold);
            var boat = BoatPanel.Build(canvas.transform, skin, db.upgrades.upgrades);
            boat.group.alpha = 0f;
            boat.group.interactable = false;
            boat.group.blocksRaycasts = false;
            var pause = PauseMenu.Build(canvas.transform);
            pause.group.alpha = 0f;
            var faint = FaintOverlay.Build(canvas.transform);
            faint.group.alpha = 0f;
            var intro = StoryUI.Build(canvas.transform, skin, "IntroStory");
            intro.storyJson = db.storyIntro;
            UIFactory.NewEventSystem();

            // systems
            var sys = new GameObject("GameSystems");
            var feedback = sys.AddComponent<GameFeedback>();
            feedback.popupLayer = popups;
            feedback.worldCamera = cam;
            feedback.cameraFollow = follow;
            var tips = sys.AddComponent<TipService>();
            tips.toast = toastGroup;
            tips.toastText = toastText;
            var gm = sys.AddComponent<GameModeController>();
            gm.diver = lvl.diver.GetComponent<DiverController>();
            gm.cameraFollow = follow;
            gm.feedback = feedback;
            gm.tips = tips;
            gm.hud = hud;
            gm.boat = boat;
            gm.pause = pause;
            gm.faintOverlay = faint;
            gm.intro = intro;
            gm.dhow = lvl.dhow.transform;
            gm.boatX = lvl.data.boatX;
            gm.ladderX = lvl.data.ladderX;
            gm.musicDive = lvl.data.musicDive;
            gm.musicBoat = lvl.data.musicBoat;
            gm.ambSurface = lvl.data.ambSurface;
            gm.ambUnderwater = lvl.data.ambUnderwater;
            gm.levelMap = db.levelMap;
            gm.levelMeta = db.levelMeta;
            gm.oysters.AddRange(lvl.oysters);
            gm.clam = lvl.clam;
            gm.vents.AddRange(lvl.vents);
            gm.jellyfish.AddRange(lvl.jellyfish);
            gm.sharks.AddRange(lvl.sharks);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneBuilder.ScenePath(SceneId.Game));
            Debug.Log($"[GameSceneBuilder] Game scene built: {lvl.oysters.Count} oysters, {lvl.vents.Count} vents, {lvl.jellyfish.Count} jellyfish, {lvl.sharks.Count} shark(s)");
        }
    }
}
