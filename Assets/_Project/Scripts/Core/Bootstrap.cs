using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlDana
{
    /// <summary>
    /// Creates the persistent services once per launch (7.2): scene flow, audio, input glyphs and the QA hooks.
    /// There is no Boot scene: this runs before the first scene loads.
    /// </summary>
    public static class Bootstrap
    {
        public static GameObject Root { get; private set; }
        public static GameDatabase Db { get; private set; }

        public const int LayerSeabed = 6, LayerDiver = 7, LayerHazard = 8, LayerWorldTrigger = 9;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Root = null;
            Db = null;
            Loc.Reset();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void EnsureServices()
        {
            if (Root != null) return;
            Db = GameDatabase.Load();
            QACommandLine.Parse();

            Root = new GameObject("[AlDana Services]");
            Object.DontDestroyOnLoad(Root);
            Root.AddComponent<SceneFlow>().Init(Db != null && Db.Balance != null ? Db.Balance.sceneFade : 0.4f);
            Root.AddComponent<InputGlyphs>();
            Root.AddComponent<AudioManager>().Init(Db != null ? Db.audio : null);

            Physics2D.IgnoreLayerCollision(LayerHazard, LayerSeabed, true);
            Physics2D.IgnoreLayerCollision(LayerWorldTrigger, LayerSeabed, true);
            Physics2D.IgnoreLayerCollision(LayerHazard, LayerWorldTrigger, true);
            Physics2D.IgnoreLayerCollision(LayerHazard, LayerHazard, true);
            Physics2D.IgnoreLayerCollision(LayerWorldTrigger, LayerWorldTrigger, true);

            if (QACommandLine.Active) Root.AddComponent<QADirector>();
            if (QACommandLine.Active || Debug.isDebugBuild) Root.AddComponent<FrameLogger>();
            if (Debug.isDebugBuild) Root.AddComponent<DevScreenshot>();
            SaveService.ApplyDisplay();
            SceneManager.sceneLoaded += (scene, mode) => ShapeAllTexts();
        }

        /// <summary>Every TMP text in the loaded scenes gets the Arabic shaper, even one not made by UIFactory.</summary>
        public static void ShapeAllTexts()
        {
            foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)) ArabicText.AddTo(t);
        }
    }
}
