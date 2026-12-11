using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AlDana.EditorTools
{
    /// <summary>
    /// Turns the gameplay JSON (Tools/data: balance, loot, upgrades, tips, creatures) into ScriptableObjects
    /// in Assets/_Project/Data and links them into the GameDatabase (7.3 Data).
    /// </summary>
    public static class BalanceImporter
    {
        public const string DataDir = "Assets/_Project/Data";
        public const string DatabasePath = DataDir + "/Resources/GameDatabase.asset";

        public static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        public static string SpecDir => Path.Combine(ProjectRoot, "Tools", "data");

        [MenuItem("Al-Dana/Import/Balance and Specs")]
        public static void ImportAll()
        {
            Directory.CreateDirectory(DataDir + "/Resources");
            var db = Database();
            db.balance = Import<BalanceConfig>("balance.json", (a, j) => a.balance = SpecParser.ParseBalance(j));
            db.loot = Import<LootConfig>("loot.json", (a, j) => a.rows = SpecParser.ParseLoot(j));
            db.upgrades = Import<UpgradesConfig>("upgrades.json", (a, j) => a.upgrades = SpecParser.ParseUpgrades(j));
            db.tips = Import<TipsConfig>("tips.json", (a, j) => a.tips = SpecParser.ParseTips(j));
            db.shark = Import<SharkConfig>("creatures/shark.json", (a, j) => a.spec = SpecParser.ParseShark(j));
            db.jellyfish = Import<JellyfishConfig>("creatures/jellyfish.json", (a, j) => a.spec = SpecParser.ParseJellyfish(j));
            ImportLevel(db);
            ImportStory(db);
            ImportStrings(db);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            Debug.Log("[Import] balance and specs imported from " + SpecDir);
        }

        public const string LevelDir = "Assets/_Project/Data/Levels";

        /// <summary>Copies the sea map and its meta (B5) into the project as TextAssets for the runtime and the autopilot.</summary>
        static void ImportLevel(GameDatabase db)
        {
            Directory.CreateDirectory(LevelDir);
            foreach (var name in new[] { "sea.txt", "sea.meta.json" })
            {
                string src = Path.Combine(SpecDir, "levels", name);
                string dst = Path.Combine(ProjectRoot, LevelDir, name);
                string text = File.ReadAllText(src).Replace("\r\n", "\n");
                if (!File.Exists(dst) || File.ReadAllText(dst) != text) File.WriteAllText(dst, text);
            }
            AssetDatabase.ImportAsset(LevelDir + "/sea.txt", ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(LevelDir + "/sea.meta.json", ImportAssetOptions.ForceUpdate);
            db.levelMap = AssetDatabase.LoadAssetAtPath<TextAsset>(LevelDir + "/sea.txt");
            db.levelMeta = AssetDatabase.LoadAssetAtPath<TextAsset>(LevelDir + "/sea.meta.json");
        }

        public const string StoryDir = "Assets/_Project/Data/Story";

        /// <summary>Copies the story sequences (P4 story/*.json, adopted into Tools/data/story) into the project.
        /// Panels without rasterised art play as text cards (M2); the art is added in M3.</summary>
        static void ImportStory(GameDatabase db)
        {
            Directory.CreateDirectory(StoryDir);
            foreach (var name in new[] { "intro.json", "victory.json" })
            {
                string src = Path.Combine(SpecDir, "story", name);
                if (!File.Exists(src)) { Debug.LogWarning("[Import] no story file " + src); continue; }
                string dst = Path.Combine(ProjectRoot, StoryDir, name);
                string text = File.ReadAllText(src).Replace("\r\n", "\n");
                if (!File.Exists(dst) || File.ReadAllText(dst) != text) File.WriteAllText(dst, text);
                AssetDatabase.ImportAsset(StoryDir + "/" + name, ImportAssetOptions.ForceUpdate);
            }
            db.storyIntro = AssetDatabase.LoadAssetAtPath<TextAsset>(StoryDir + "/intro.json");
            db.storyVictory = AssetDatabase.LoadAssetAtPath<TextAsset>(StoryDir + "/victory.json");
        }

        public const string StringsPath = "Assets/_Project/Data/Localization/strings.json";

        /// <summary>Copies the strings table (Tools/data/strings.json; P7 fills the Arabic) into the project and
        /// checks it: every entry has an English text, and an Arabic text keeps the {n} values and {tokens}.</summary>
        static void ImportStrings(GameDatabase db)
        {
            string src = Path.Combine(SpecDir, "strings.json");
            if (!File.Exists(src)) { Debug.LogWarning("[Import] no strings table " + src); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(ProjectRoot, StringsPath)));
            string text = File.ReadAllText(src).Replace("\r\n", "\n");
            string dst = Path.Combine(ProjectRoot, StringsPath);
            if (!File.Exists(dst) || File.ReadAllText(dst) != text) File.WriteAllText(dst, text);
            AssetDatabase.ImportAsset(StringsPath, ImportAssetOptions.ForceUpdate);
            db.strings = AssetDatabase.LoadAssetAtPath<TextAsset>(StringsPath);
            Loc.Reset();
            int total = 0, arabic = 0;
            foreach (var problem in StringsCheck.Problems(text, ref total, ref arabic)) Debug.LogWarning("[Import] strings: " + problem);
            Debug.Log($"[Import] strings: {total} entries, {arabic} with Arabic");
        }

        public static GameDatabase Database()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath));
                db = ScriptableObject.CreateInstance<GameDatabase>();
                AssetDatabase.CreateAsset(db, DatabasePath);
            }
            return db;
        }

        static T Import<T>(string relative, Action<T, System.Collections.Generic.Dictionary<string, object>> fill) where T : ScriptableObject
        {
            string file = Path.Combine(SpecDir, relative);
            string text = File.ReadAllText(file);
            var json = MiniJson.ParseObject(text);
            string assetPath = $"{DataDir}/{typeof(T).Name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            fill(asset, json);
            var so = new SerializedObject(asset);
            so.FindProperty("sourcePath").stringValue = "Tools/data/" + relative;
            so.FindProperty("sourceHash").stringValue = Hash(text);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        public static string Hash(string text)
        {
            using (var sha = SHA1.Create())
            {
                var b = sha.ComputeHash(Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n")));
                var sb = new StringBuilder();
                for (int i = 0; i < 6; i++) sb.Append(b[i].ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
