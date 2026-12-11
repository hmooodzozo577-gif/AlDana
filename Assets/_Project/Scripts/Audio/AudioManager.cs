using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// Plays every cue from the AudioLibrary (B9, P5 mixer spec). Pooled sources; each cue's volume already holds its
    /// P5 mixer group level. The Music slider scales Music, the SFX slider scales Warnings, Pickups, Diver and World;
    /// Ambience and UI follow Master only. The dive calm and danger stems run in sync and crossfade (to danger 1.0 s,
    /// to calm 2.5 s); Warnings, Pickups and the upgrade sting duck the music; the underwater low-pass (1,200 Hz,
    /// 0.3 s) applies only to cues marked underwaterFiltered (World and Ambience).
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        const int PoolSize = 20;
        const float UnderwaterCutoff = 1200f, OpenCutoff = 22000f;
        const float StemToDanger = 1.0f, StemToCalm = 2.5f; // P5 mus_dive crossfade

        AudioLibrary lib;
        readonly List<AudioSource> pool = new List<AudioSource>();
        readonly List<AudioLowPassFilter> poolFilters = new List<AudioLowPassFilter>();
        readonly Dictionary<object, AudioSource> loops = new Dictionary<object, AudioSource>();
        AudioSource musicA, musicB, stemCalm, stemDanger, ambience;
        AudioLowPassFilter ambienceFilter;
        AudioSource activeMusic;
        string currentMusic, currentAmbience;
        float musicFade = 1f;
        bool danger, underwater, diveStems;
        float duckFloorDb, duckAppliedDb, duckRecoverDbPerSec = 1f; // music ducking (P5 mixer.ducking)
        float cutoff = OpenCutoff;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        public void Init(AudioLibrary library)
        {
            Instance = this;
            lib = library;
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("sfx_" + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                var f = go.AddComponent<AudioLowPassFilter>();
                f.cutoffFrequency = OpenCutoff;
                pool.Add(src);
                poolFilters.Add(f);
            }
            musicA = MakeSource("musicA");
            musicB = MakeSource("musicB");
            stemCalm = MakeSource("stemCalm");
            stemDanger = MakeSource("stemDanger");
            ambience = MakeSource("ambience");
            ambienceFilter = ambience.gameObject.AddComponent<AudioLowPassFilter>();
            ambienceFilter.cutoffFrequency = OpenCutoff;
            ApplyVolumes();
        }

        AudioSource MakeSource(string n)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.ignoreListenerPause = true;
            return s;
        }

        public bool HasCue(string id) => lib != null && lib.Get(id) != null;

        /// <summary>The user slider over a cue: Music for the Music group, SFX for the SFX children, none for Ambience and UI.</summary>
        static float SliderVolume(AudioCue cue)
        {
            string g = string.IsNullOrEmpty(cue.mixerGroup) ? cue.group.ToString() : cue.mixerGroup;
            switch (g)
            {
                case "Music": return SaveService.MusicVolume;
                case "Ambience":
                case "UI": return 1f;
                default: return SaveService.SfxVolume;
            }
        }

        static bool Filtered(AudioCue cue) => string.IsNullOrEmpty(cue.mixerGroup) ? cue.group != AudioGroup.UI && cue.group != AudioGroup.Music : cue.underwaterFiltered;

        /// <summary>P5 ducking: Warnings -5 dB (release 0.8 s), Pickups -2 dB (0.4 s), the upgrade sting -6 dB (2.0 s).</summary>
        void DuckFor(AudioCue cue)
        {
            if (cue.id == "mus_sting_upgrade") DuckDb(-6f, 2.0f);
            else if (cue.mixerGroup == "Warnings") DuckDb(-5f, 0.8f);
            else if (cue.mixerGroup == "Pickups") DuckDb(-2f, 0.4f);
        }

        void DuckDb(float db, float release)
        {
            // the deepest duck running sets the floor and its own release
            if (db <= duckFloorDb) duckRecoverDbPerSec = Mathf.Max(0.1f, -db / Mathf.Max(0.05f, release));
            duckFloorDb = Mathf.Min(duckFloorDb, db);
        }

        public void ApplyVolumes()
        {
            AudioListener.volume = SaveService.MasterVolume;
        }

        // ------------------------------------------------------------------ one-shots and loops
        public AudioSource Play(string id, float volume = 1f, float pitch = 1f)
        {
            var cue = lib != null ? lib.Get(id) : null;
            if (cue == null || cue.clips == null || cue.clips.Length == 0) return null;
            int idx = FreeSource(cue.priority);
            if (idx < 0) return null;
            var src = pool[idx];
            src.clip = cue.clips[Random.Range(0, cue.clips.Length)];
            src.loop = cue.loop;
            src.volume = cue.volume * volume * SliderVolume(cue);
            src.pitch = pitch * (cue.pitchJitter > 0f ? Mathf.Pow(2f, Random.Range(-cue.pitchJitter, cue.pitchJitter)) : 1f);
            src.priority = Mathf.Clamp(cue.priority, 0, 256);
            src.ignoreListenerPause = cue.group == AudioGroup.UI;
            poolFilters[idx].enabled = Filtered(cue);
            poolFilters[idx].cutoffFrequency = cutoff;
            src.Play();
            DuckFor(cue);
            return src;
        }

        int FreeSource(int priority)
        {
            for (int i = 0; i < pool.Count; i++)
                if (!pool[i].isPlaying && !loops.ContainsValue(pool[i])) return i;
            // steal the lowest-priority one-shot
            int worst = -1, worstPriority = priority;
            for (int i = 0; i < pool.Count; i++)
            {
                if (loops.ContainsValue(pool[i])) continue;
                if (pool[i].priority > worstPriority) { worst = i; worstPriority = pool[i].priority; }
            }
            return worst;
        }

        /// <summary>Starts a looping cue owned by 'owner' (one loop per owner and id).</summary>
        public void StartLoop(object owner, string id, float volume = 1f)
        {
            var key = (owner, id);
            if (loops.ContainsKey(key)) return;
            var src = Play(id, volume);
            if (src == null) return;
            src.loop = true;
            loops[key] = src;
        }

        public void StopLoop(object owner, string id)
        {
            var key = (owner, id);
            if (loops.TryGetValue(key, out var src))
            {
                if (src != null) src.Stop();
                loops.Remove(key);
            }
        }

        public void StopAllLoops()
        {
            foreach (var s in loops.Values) if (s != null) s.Stop();
            loops.Clear();
        }

        // ------------------------------------------------------------------ music and ambience
        public void PlayMusic(string id, float fade = 1f)
        {
            if (diveStems) StopDiveStems(fade);
            if (currentMusic == id && activeMusic != null && activeMusic.isPlaying) return;
            var cue = lib != null ? lib.Get(id) : null;
            currentMusic = id;
            var next = activeMusic == musicA ? musicB : musicA;
            if (cue != null && cue.clips.Length > 0)
            {
                next.clip = cue.clips[0];
                next.loop = cue.loop;
                next.volume = 0f;
                next.Play();
            }
            else next.Stop();
            activeMusic = next;
            musicFade = Mathf.Max(0.05f, fade);
        }

        /// <summary>Starts the synced calm and danger stems of mus_dive (B9).</summary>
        public void PlayDiveStems(string calmId, string dangerId, float fade = 1f)
        {
            var calm = lib != null ? lib.Get(calmId) : null;
            var dng = lib != null ? lib.Get(dangerId) : null;
            if (calm == null || calm.clips.Length == 0) { PlayMusic(calmId, fade); return; }
            if (diveStems && stemCalm.isPlaying) return;
            currentMusic = calmId;
            activeMusic = null;
            diveStems = true;
            danger = false;
            double start = AudioSettings.dspTime + 0.1;
            stemCalm.clip = calm.clips[0];
            stemCalm.volume = 0f;
            stemCalm.PlayScheduled(start);
            if (dng != null && dng.clips.Length > 0)
            {
                stemDanger.clip = dng.clips[0];
                stemDanger.volume = 0f;
                stemDanger.PlayScheduled(start);
            }
            musicFade = Mathf.Max(0.05f, fade);
        }

        void StopDiveStems(float fade)
        {
            diveStems = false;
            stemCalm.Stop();
            stemDanger.Stop();
        }

        public void SetDanger(bool on) => danger = on;

        public void StopMusic()
        {
            currentMusic = null;
            activeMusic = null;
            diveStems = false;
        }

        public void PlayAmbience(string id)
        {
            if (currentAmbience == id && ambience.isPlaying) return;
            currentAmbience = id;
            var cue = lib != null ? lib.Get(id) : null;
            if (cue == null || cue.clips.Length == 0) { ambience.Stop(); return; }
            ambience.clip = cue.clips[0];
            ambience.loop = true; // P5 renders ambience loop-ready
            ambience.volume = cue.volume * SliderVolume(cue);
            ambienceFilter.enabled = Filtered(cue);
            ambience.Play();
        }

        public void StopAmbience()
        {
            currentAmbience = null;
            ambience.Stop();
        }

        public void SetUnderwater(bool on)
        {
            underwater = on;
        }

        /// <summary>Lowers the music for a moment (amount 0..1 of its level), recovering over 'seconds'.</summary>
        public void Duck(float amount, float seconds)
        {
            float db = 20f * Mathf.Log10(Mathf.Clamp(1f - amount, 0.05f, 1f));
            DuckDb(db, seconds);
        }

        /// <summary>The music level right now after ducking, as a factor (for tests and the QA log).</summary>
        public float MusicDuckFactor => Mathf.Pow(10f, duckAppliedDb / 20f);

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float target = underwater ? UnderwaterCutoff : OpenCutoff;
            cutoff = Mathf.Lerp(cutoff, target, 1f - Mathf.Exp(-dt * 10f)); // about 0.3 s (P5 Underwater snapshot)
            for (int i = 0; i < pool.Count; i++)
                if (poolFilters[i].enabled) poolFilters[i].cutoffFrequency = cutoff;
            ambienceFilter.cutoffFrequency = cutoff;

            duckFloorDb = Mathf.MoveTowards(duckFloorDb, 0f, duckRecoverDbPerSec * dt);
            duckAppliedDb = duckFloorDb < duckAppliedDb ? Mathf.MoveTowards(duckAppliedDb, duckFloorDb, 100f * dt) : duckFloorDb; // ~0.05 s attack
            float duck = Mathf.Pow(10f, duckAppliedDb / 20f);
            float musicVol = SaveService.MusicVolume * duck;
            float step = dt / musicFade;
            var cue = currentMusic != null && lib != null ? lib.Get(currentMusic) : null;
            float cueVol = cue != null ? cue.volume : 1f;

            if (diveStems)
            {
                // each stem is a full mix, so they crossfade: to danger in 1.0 s, back to calm in 2.5 s
                float full = musicVol * cueVol;
                float rate = full * dt / (danger ? StemToDanger : StemToCalm);
                if (stemCalm.volume <= 0.0001f && !danger && stemDanger.volume <= 0.0001f) rate = full * step; // first fade-in
                stemCalm.volume = Mathf.MoveTowards(stemCalm.volume, danger ? 0f : full, Mathf.Max(rate, 0.0001f));
                stemDanger.volume = Mathf.MoveTowards(stemDanger.volume, danger ? full : 0f, Mathf.Max(rate, 0.0001f));
                musicA.volume = Mathf.MoveTowards(musicA.volume, 0f, step);
                musicB.volume = Mathf.MoveTowards(musicB.volume, 0f, step);
            }
            else
            {
                foreach (var m in new[] { musicA, musicB })
                {
                    float goal = m == activeMusic ? musicVol * cueVol : 0f;
                    m.volume = Mathf.MoveTowards(m.volume, goal, step);
                    if (m != activeMusic && m.volume <= 0f && m.isPlaying) m.Stop();
                }
                stemCalm.volume = Mathf.MoveTowards(stemCalm.volume, 0f, step);
                stemDanger.volume = Mathf.MoveTowards(stemDanger.volume, 0f, step);
                if (stemCalm.volume <= 0f && stemCalm.isPlaying) { stemCalm.Stop(); stemDanger.Stop(); }
            }
        }
    }
}
