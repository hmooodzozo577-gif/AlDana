using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AlDana.EditorTools
{
    /// <summary>
    /// Builds the AudioLibrary from Assets/_Project/Audio/audio_cues.json, which Tools/audio/render_audio.py writes
    /// next to the WAV files (B9). Sound effects import as decompress-on-load, music and ambience as streaming.
    /// </summary>
    public class AudioCueImporter : AssetPostprocessor
    {
        public const string AudioDir = "Assets/_Project/Audio";
        public const string CueList = AudioDir + "/audio_cues.json";
        public const string LibraryPath = "Assets/_Project/Data/AudioLibrary.asset";

        [Serializable] class CueRow { public string id; public string group; public bool loop; public float volume = 1f; public int priority = 128; public float pitchJitter; public string[] files; public string mixerGroup; public bool underwaterFiltered; }
        [Serializable] class CueFile { public CueRow[] cues; }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioDir + "/")) return;
            var ai = (AudioImporter)assetImporter;
            bool streamed = assetPath.Contains("/Music/") || assetPath.Contains("/Ambience/");
            var s = ai.defaultSampleSettings;
            s.loadType = streamed ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = streamed ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            s.quality = streamed ? 0.7f : 1f;
            s.preloadAudioData = !streamed;
            ai.defaultSampleSettings = s;
            ai.forceToMono = false;
            ai.loadInBackground = streamed;
        }

        /// <summary>Reads the cue list and writes the AudioLibrary asset. Returns null when no audio has been rendered.</summary>
        public static AudioLibrary Import()
        {
            if (!File.Exists(CueList))
            {
                Debug.LogWarning("[Audio] no " + CueList + "; run python Tools/audio/render_audio.py");
                return null;
            }
            AssetDatabase.ImportAsset(AudioDir, ImportAssetOptions.ImportRecursive);
            var data = JsonUtility.FromJson<CueFile>(File.ReadAllText(CueList));
            var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryPath);
            if (lib == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LibraryPath));
                lib = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            var cues = new List<AudioCue>();
            int missing = 0;
            foreach (var row in data.cues)
            {
                var clips = new List<AudioClip>();
                foreach (var f in row.files ?? new string[0])
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(f);
                    if (clip != null) clips.Add(clip); else { missing++; Debug.LogWarning("[Audio] missing clip " + f); }
                }
                cues.Add(new AudioCue
                {
                    id = row.id,
                    clips = clips.ToArray(),
                    group = Enum.TryParse(row.group, out AudioGroup g) ? g : AudioGroup.SFX,
                    loop = row.loop,
                    volume = row.volume <= 0f ? 1f : row.volume,
                    priority = row.priority,
                    pitchJitter = row.pitchJitter,
                    mixerGroup = string.IsNullOrEmpty(row.mixerGroup) ? row.group : row.mixerGroup,
                    underwaterFiltered = row.underwaterFiltered,
                });
            }
            lib.cues = cues.ToArray();
            lib.ClearCache();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Audio] {cues.Count} cues imported, {missing} missing clips");
            return lib;
        }
    }
}
