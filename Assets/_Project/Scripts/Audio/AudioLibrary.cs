using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    public enum AudioGroup { Music = 0, Ambience = 1, SFX = 2, UI = 3 }

    [Serializable]
    public class AudioCue
    {
        public string id;
        public AudioClip[] clips = new AudioClip[0];
        public AudioGroup group = AudioGroup.SFX;
        public bool loop;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Lower plays first when voices run out (0 = highest)")] public int priority = 128;
        [Tooltip("Pitch jitter applied at play time, in semitone fractions")] public float pitchJitter;
        [Tooltip("P5 mixer group (Music, Ambience, Warnings, Pickups, Diver, World, UI); its volume is already in 'volume'")] public string mixerGroup;
        [Tooltip("Gets the underwater low-pass while the diver is below the surface (P5: World and Ambience)")] public bool underwaterFiltered;
    }

    /// <summary>Every rendered cue (B9). Written by the AudioImporter from cues.json and the rendered WAV files.</summary>
    public class AudioLibrary : ScriptableObject
    {
        public AudioCue[] cues = new AudioCue[0];

        Dictionary<string, AudioCue> map;

        public AudioCue Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (map == null)
            {
                map = new Dictionary<string, AudioCue>();
                foreach (var c in cues)
                    if (c != null && !string.IsNullOrEmpty(c.id)) map[c.id] = c;
            }
            return map.TryGetValue(id, out var cue) ? cue : null;
        }

        public void ClearCache() => map = null;
    }
}
