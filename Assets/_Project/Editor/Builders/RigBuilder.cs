using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AlDana.EditorTools
{
    /// <summary>
    /// Builds B3 rigs and their clips. Tools/art/split_rigs.py writes Art/Characters|Creatures/&lt;rig&gt;/rig.json and one sprite per part;
    /// this turns them into a GameObject hierarchy (one transform per part, placed at its pivot) and turns
    /// specs/anim/&lt;rig&gt;.anim.json into AnimationClips and an AnimatorController.
    /// </summary>
    public static class RigBuilder
    {
        /// <summary>Tools/design/import_p2.py puts the diver rig in Art/Characters and the creature rigs in Art/Creatures.</summary>
        static readonly string[] RigDirs = { "Assets/_Project/Art/Characters", "Assets/_Project/Art/Creatures" };

        static string Dir(string rig)
        {
            foreach (var d in RigDirs)
                if (File.Exists($"{d}/{rig}/rig.json")) return $"{d}/{rig}";
            return $"{RigDirs[0]}/{rig}";
        }
        public const string AnimDir = "Assets/_Project/Animation";

        [Serializable] class Part { public string name; public string parent; public float[] pivot; public int z; public string sprite; }
        [Serializable] class Loc { public string name; public string part; public float[] pos; }
        [Serializable] class Rig { public string rig; public int ppu; public Part[] parts; public Loc[] locators; }

        public static bool HasRig(string rig) => File.Exists($"{Dir(rig)}/rig.json");

        /// <summary>Creates the rig under parent. Returns the root, with each part a child transform named after the part.</summary>
        public static Transform Build(string rig, Transform parent, string sortingLayer, int baseOrder, Material material)
        {
            var data = JsonUtility.FromJson<Rig>(File.ReadAllText($"{Dir(rig)}/rig.json"));
            var root = new GameObject("Rig_" + rig).transform;
            root.SetParent(parent, false);
            var made = new Dictionary<string, Transform>();
            var pivots = new Dictionary<string, Vector2>();
            foreach (var p in data.parts) pivots[p.name] = new Vector2(p.pivot[0], p.pivot[1]);
            // parents first
            var pending = new List<Part>(data.parts);
            int guard = 0;
            while (pending.Count > 0 && guard++ < 100)
            {
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    var p = pending[i];
                    bool top = string.IsNullOrEmpty(p.parent);
                    if (!top && !made.ContainsKey(p.parent)) continue;
                    var t = new GameObject(p.name).transform;
                    t.SetParent(top ? root : made[p.parent], false);
                    Vector2 parentPivot = top ? Vector2.zero : pivots[p.parent];
                    t.localPosition = (Vector3)(pivots[p.name] - parentPivot);
                    var sr = t.gameObject.AddComponent<SpriteRenderer>();
                    sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Dir(rig)}/{p.sprite}.png");
                    if (sr.sprite == null) Debug.LogWarning($"[Rig] missing sprite {rig}/{p.sprite}");
                    sr.sortingLayerName = sortingLayer;
                    sr.sortingOrder = baseOrder + p.z;
                    if (material != null) sr.sharedMaterial = material;
                    made[p.name] = t;
                    pending.RemoveAt(i);
                }
            }
            if (pending.Count > 0) Debug.LogError($"[Rig] {rig}: parts with unknown parents: {pending.Count}");
            foreach (var l in data.locators ?? new Loc[0])
            {
                Transform owner = !string.IsNullOrEmpty(l.part) && made.ContainsKey(l.part) ? made[l.part] : root;
                Vector2 ownerPivot = owner == root ? Vector2.zero : pivots[owner.name];
                var t = new GameObject("loc_" + l.name).transform;
                t.SetParent(owner, false);
                t.localPosition = (Vector3)(new Vector2(l.pos[0], l.pos[1]) - ownerPivot);
            }
            return root;
        }

        // ------------------------------------------------------------------ clips

        /// <summary>Writes one AnimationClip per clip of anim.json and an AnimatorController with a state per clip.
        /// Curve paths are relative to the rig root (the Animator sits on the rig root).</summary>
        public static AnimatorController BuildClips(string rig, string animJsonPath)
        {
            var rigData = JsonUtility.FromJson<Rig>(File.ReadAllText($"{Dir(rig)}/rig.json"));
            var paths = new Dictionary<string, string>();
            var bind = new Dictionary<string, Vector2>();
            var pv = new Dictionary<string, Vector2>();
            var parentOf = new Dictionary<string, string>();
            foreach (var p in rigData.parts) { pv[p.name] = new Vector2(p.pivot[0], p.pivot[1]); parentOf[p.name] = p.parent ?? ""; }
            foreach (var p in rigData.parts)
            {
                string path = p.name;
                string up = parentOf[p.name];
                while (!string.IsNullOrEmpty(up)) { path = up + "/" + path; up = parentOf[up]; }
                paths[p.name] = path;
                bind[p.name] = pv[p.name] - (string.IsNullOrEmpty(p.parent) ? Vector2.zero : pv[p.parent]);
            }

            var doc = MiniJson.Parse(File.ReadAllText(animJsonPath)) as Dictionary<string, object>;
            var clipsObj = doc["clips"] as Dictionary<string, object>;
            Directory.CreateDirectory($"{AnimDir}/{rig}");
            string ctrlPath = $"{AnimDir}/{rig}/{rig}.controller";
            AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var kv in clipsObj)
            {
                var c = kv.Value as Dictionary<string, object>;
                var clip = BuildClip(kv.Key, c, paths, bind);
                string clipPath = $"{AnimDir}/{rig}/{rig}_{kv.Key}.anim";
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if (existing != null) { EditorUtility.CopySerialized(clip, existing); clip = existing; }
                else AssetDatabase.CreateAsset(clip, clipPath);
                var state = sm.AddState(kv.Key);
                state.motion = clip;
                if (kv.Key == "idle_float") sm.defaultState = state;
            }
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        static float F(object o) => Convert.ToSingle(o, System.Globalization.CultureInfo.InvariantCulture);

        static AnimationClip BuildClip(string name, Dictionary<string, object> c, Dictionary<string, string> paths, Dictionary<string, Vector2> bind)
        {
            var clip = new AnimationClip { name = name, frameRate = 60f };
            bool loop = c.TryGetValue("loop", out var lo) && (bool)lo;
            float length = F(c["length"]);
            var keys = c["keys"] as List<object>;
            // channel -> list of (t, value, ease); a key that leaves a channel out keeps its previous value
            var tracks = new Dictionary<string, List<(float t, float v, string ease)>>();
            foreach (var ko in keys)
            {
                var k = ko as Dictionary<string, object>;
                float t = F(k["t"]);
                string ease = k.TryGetValue("ease", out var e) ? (string)e : "linear";
                if (!k.TryGetValue("pose", out var poseObj)) continue;
                foreach (var pe in (Dictionary<string, object>)poseObj)
                {
                    if (!paths.ContainsKey(pe.Key)) { Debug.LogWarning($"[Rig] clip {name}: unknown part {pe.Key}"); continue; }
                    var ch = (Dictionary<string, object>)pe.Value;
                    if (ch.TryGetValue("rot", out var r)) Add(tracks, pe.Key + "|rot", t, F(r), ease);
                    if (ch.TryGetValue("pos", out var po)) { var l = (List<object>)po; Add(tracks, pe.Key + "|px", t, F(l[0]), ease); Add(tracks, pe.Key + "|py", t, F(l[1]), ease); }
                    if (ch.TryGetValue("scale", out var so)) { var l = (List<object>)so; Add(tracks, pe.Key + "|sx", t, F(l[0]), ease); Add(tracks, pe.Key + "|sy", t, F(l[1]), ease); }
                }
            }
            foreach (var tr in tracks)
            {
                var list = tr.Value;
                list.Sort((a, b) => a.t.CompareTo(b.t));
                if (loop && list[list.Count - 1].t < length - 1e-4f) list.Add((length, list[0].v, list[0].ease));
                else if (!loop && list[list.Count - 1].t < length - 1e-4f) list.Add((length, list[list.Count - 1].v, "linear"));
                string part = tr.Key.Split('|')[0], chn = tr.Key.Split('|')[1];
                var b = bind[part];
                float offset = chn == "px" ? b.x : chn == "py" ? b.y : 0f;
                string prop = chn == "rot" ? "localEulerAnglesRaw.z" : chn == "px" ? "m_LocalPosition.x" : chn == "py" ? "m_LocalPosition.y" : chn == "sx" ? "m_LocalScale.x" : "m_LocalScale.y";
                var curve = MakeCurve(list, offset);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(paths[part], typeof(Transform), prop), curve);
                if (chn == "rot")
                {
                    // the Euler binding needs all three axes; the rig only turns in the 2D plane
                    var flat = AnimationCurve.Constant(0f, length, 0f);
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(paths[part], typeof(Transform), "localEulerAnglesRaw.x"), flat);
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(paths[part], typeof(Transform), "localEulerAnglesRaw.y"), flat);
                }
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.stopTime = length;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (c.TryGetValue("events", out var evo) && evo is List<object> evs)
            {
                var events = new List<AnimationEvent>();
                foreach (var eo in evs)
                {
                    var ev = (Dictionary<string, object>)eo;
                    string type = (string)ev["type"];
                    string payload = type == "sfx" ? "sfx:" + ev["cue"]
                        : type == "vfx" ? "vfx:" + ev["effect"] + (ev.TryGetValue("at", out var at) ? "@" + at : "")
                        : type == "bubbles" ? "bubbles:" + (ev.TryGetValue("count", out var n) ? Convert.ToString(n) : "1") : type;
                    events.Add(new AnimationEvent { time = Mathf.Min(F(ev["t"]), length - 1e-3f), functionName = "OnRigEvent", stringParameter = payload });
                }
                AnimationUtility.SetAnimationEvents(clip, events.ToArray());
            }
            return clip;
        }

        static void Add(Dictionary<string, List<(float, float, string)>> d, string key, float t, float v, string ease)
        {
            if (!d.TryGetValue(key, out var l)) d[key] = l = new List<(float, float, string)>();
            l.Add((t, v, ease));
        }

        /// <summary>The ease on a key shapes the segment that starts there: inOut = smoothstep, which is a Hermite
        /// segment with zero tangents at both ends; linear = straight; step = hold until the next key.</summary>
        static AnimationCurve MakeCurve(List<(float t, float v, string ease)> k, float offset)
        {
            int n = k.Count;
            var keys = new Keyframe[n];
            for (int i = 0; i < n; i++)
            {
                float outT = 0f, inT = 0f;
                if (i < n - 1)
                {
                    float slope = (k[i + 1].v - k[i].v) / Mathf.Max(1e-5f, k[i + 1].t - k[i].t);
                    outT = k[i].ease == "linear" ? slope : k[i].ease == "step" ? float.PositiveInfinity : 0f;
                }
                if (i > 0)
                {
                    float slope = (k[i].v - k[i - 1].v) / Mathf.Max(1e-5f, k[i].t - k[i - 1].t);
                    inT = k[i - 1].ease == "linear" ? slope : k[i - 1].ease == "step" ? float.PositiveInfinity : 0f;
                }
                keys[i] = new Keyframe(k[i].t, k[i].v + offset, inT, outT);
            }
            return new AnimationCurve(keys);
        }
    }
}
