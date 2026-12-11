using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// The one asset the runtime loads from Resources. It points at every generated config,
    /// the UI skin, the audio library and the prefabs, so scenes and services never search for assets.
    /// Written by the editor builders (Al-Dana menu); do not edit by hand.
    /// </summary>
    public class GameDatabase : ScriptableObject
    {
        public BalanceConfig balance;
        public LootConfig loot;
        public UpgradesConfig upgrades;
        public TipsConfig tips;
        public SharkConfig shark;
        public JellyfishConfig jellyfish;
        public UISkin ui;
        public AudioLibrary audio;
        public VfxLibrary vfx;
        [Tooltip("levels/sea.txt and levels/sea.meta.json (B5), copied into Data/Levels by the importer")]
        public TextAsset levelMap;
        public TextAsset levelMeta;
        public TextAsset storyIntro;
        public TextAsset storyVictory;
        [Tooltip("strings.json (Tools/data): every player-facing text in English and Arabic")]
        public TextAsset strings;
        public string buildVersion = "dev";

        static GameDatabase cached;

        public static GameDatabase Load()
        {
            if (cached == null) cached = Resources.Load<GameDatabase>("GameDatabase");
            return cached;
        }

        public BalanceData Balance => balance != null ? balance.balance : null;
    }
}
