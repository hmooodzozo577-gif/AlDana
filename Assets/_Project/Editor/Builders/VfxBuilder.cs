using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AlDana.EditorTools
{
    /// <summary>
    /// Builds one ParticleSystem prefab per P4 VFX spec (Tools/data/vfx/*.json, copied from
    /// DesignHandoff/P4/handoff/specs/vfx by Tools/design/import_p4.py) and the VfxLibrary that lists them.
    /// Spec fields: texture, duration, loop, bursts [{t, count}], rate, lifetime, speed, angle (degrees, 0 = right,
    /// 90 = up), size (units), sizeOverLife and colorOverLife keys, gravity (units/s², negative rises), drag,
    /// rotation, spin, shape (circle radius | box width x height), blend (alpha | additive), sortingLayer.
    /// </summary>
    public static class VfxBuilder
    {
        public const string PrefabDir = "Assets/_Project/Prefabs/VFX";
        public const string MaterialDir = "Assets/_Project/Materials/VFX";
        public const string LibraryPath = "Assets/_Project/Data/VfxLibrary.asset";
        const string ParticleShader = "Universal Render Pipeline/Particles/Unlit";

        static string SpecDir => Path.Combine(BalanceImporter.SpecDir, "vfx");

        public static VfxLibrary Build()
        {
            if (!Directory.Exists(SpecDir)) { Debug.LogWarning("[VFX] no specs in " + SpecDir); return null; }
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(MaterialDir);
            var entries = new List<VfxEntry>();
            foreach (var file in Directory.GetFiles(SpecDir, "*.json"))
            {
                var j = MiniJson.ParseObject(File.ReadAllText(file));
                string id = j.Str("id");
                var go = new GameObject(id);
                var ps = go.AddComponent<ParticleSystem>();
                Configure(ps, j);
                var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{id}.prefab");
                Object.DestroyImmediate(go);
                entries.Add(new VfxEntry { id = id, prefab = prefab, loop = j.Bool("loop") });
            }
            var lib = AssetDatabase.LoadAssetAtPath<VfxLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<VfxLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            entries.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            lib.entries = entries.ToArray();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"[VFX] {entries.Count} effects built");
            return lib;
        }

        static void Configure(ParticleSystem ps, Dictionary<string, object> j)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = Mathf.Max(0.05f, j.F("duration", 1f));
            main.loop = j.Bool("loop");
            main.prewarm = main.loop && j.F("rate", 0f) > 0f; // ambient streams start full, not empty
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = Range(j, "lifetime", 1f);
            main.startSpeed = 0f; // direction comes from the velocity module so angles are exact
            main.startSize = Range(j, "size", 0.1f);
            var rot = Range(j, "rotation", 0f);
            main.startRotation = new ParticleSystem.MinMaxCurve(rot.constantMin * Mathf.Deg2Rad, rot.constantMax * Mathf.Deg2Rad);
            main.gravityModifier = j.F("gravity", 0f) / -Physics.gravity.y; // gravity in units/s² pulls down; negative rises
            main.maxParticles = 400;
            main.stopAction = ParticleSystemStopAction.None;

            var em = ps.emission;
            em.rateOverTime = j.F("rate", 0f);
            var bursts = new List<ParticleSystem.Burst>();
            foreach (var bo in L(j, "bursts"))
            {
                var b = (Dictionary<string, object>)bo;
                bursts.Add(new ParticleSystem.Burst(b.F("t", 0f), (short)b.F("count", 1f)));
            }
            em.SetBursts(bursts.ToArray());

            var shape = ps.shape;
            var sh = j.Obj("shape");
            string kind = sh != null ? sh.Str("type") : "circle";
            if (kind == "box")
            {
                shape.shapeType = ParticleSystemShapeType.Rectangle;
                shape.scale = new Vector3(sh.F("width", 0.1f), sh.F("height", 0.1f), 1f);
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = sh != null ? sh.F("radius", 0.05f) : 0.05f;
                shape.radiusThickness = 1f;
            }
            shape.rotation = new Vector3(0f, 0f, 0f);

            // velocity: a random direction inside the angle range at a random speed, as two curves (x, y)
            var ang = Range(j, "angle", 90f);
            var spd = Range(j, "speed", 1f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            float a0 = ang.constantMin * Mathf.Deg2Rad, a1 = ang.constantMax * Mathf.Deg2Rad;
            float s0 = spd.constantMin, s1 = spd.constantMax;
            // the min/max box of v = s (cos a, sin a) over the ranges: a close fit for the narrow cones the specs use
            float cx0 = float.MaxValue, cx1 = float.MinValue, cy0 = float.MaxValue, cy1 = float.MinValue;
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / 8f);
                foreach (float s in new[] { s0, s1 })
                {
                    cx0 = Mathf.Min(cx0, s * Mathf.Cos(a)); cx1 = Mathf.Max(cx1, s * Mathf.Cos(a));
                    cy0 = Mathf.Min(cy0, s * Mathf.Sin(a)); cy1 = Mathf.Max(cy1, s * Mathf.Sin(a));
                }
            }
            vel.x = new ParticleSystem.MinMaxCurve(cx0, cx1);
            vel.y = new ParticleSystem.MinMaxCurve(cy0, cy1);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            float drag = j.F("drag", 0f);
            if (drag > 0f)
            {
                var lim = ps.limitVelocityOverLifetime;
                lim.enabled = true;
                lim.drag = drag;
                lim.multiplyDragByParticleSize = false;
                lim.multiplyDragByParticleVelocity = false;
                lim.limit = 1000f;
            }

            var spin = Range(j, "spin", 0f);
            if (spin.constantMin != 0f || spin.constantMax != 0f)
            {
                var r = ps.rotationOverLifetime;
                r.enabled = true;
                r.z = new ParticleSystem.MinMaxCurve(spin.constantMin * Mathf.Deg2Rad, spin.constantMax * Mathf.Deg2Rad);
            }

            var sol = L(j, "sizeOverLife");
            if (sol.Count > 0)
            {
                var curve = new AnimationCurve();
                float max = 0.0001f;
                foreach (var k in sol) max = Mathf.Max(max, F(((List<object>)k)[1]));
                foreach (var k in sol) { var l = (List<object>)k; curve.AddKey(F(l[0]), F(l[1]) / max); }
                var s = ps.sizeOverLifetime;
                s.enabled = true;
                s.size = new ParticleSystem.MinMaxCurve(max, curve);
            }

            var col = L(j, "colorOverLife");
            if (col.Count > 0)
            {
                var ck = new List<GradientColorKey>();
                var ak = new List<GradientAlphaKey>();
                foreach (var k in col)
                {
                    var l = (List<object>)k;
                    var c = Palette.Hex((string)l[1]);
                    float t = F(l[0]);
                    ck.Add(new GradientColorKey(new Color(c.r, c.g, c.b), t));
                    ak.Add(new GradientAlphaKey(c.a, t));
                }
                var g = new Gradient();
                g.SetKeys(ck.ToArray(), ak.ToArray());
                var c2 = ps.colorOverLifetime;
                c2.enabled = true;
                c2.color = g;
            }

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sortingLayerName = string.IsNullOrEmpty(j.Str("sortingLayer")) ? "VFX" : j.Str("sortingLayer");
            rend.sharedMaterial = MaterialFor(j.Str("texture"), j.Str("blend"));
        }

        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        /// <summary>One material per texture and blend: URP Particles/Unlit, transparent, alpha or additive.</summary>
        static Material MaterialFor(string texture, string blend)
        {
            bool add = blend == "additive";
            string path = $"{MaterialDir}/{texture}_{(add ? "add" : "alpha")}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(ParticleShader));
                AssetDatabase.CreateAsset(mat, path);
            }
            var sprite = SpriteSidecarPostprocessor.Load("VFX/" + texture);
            var tex = sprite != null ? sprite.texture : null;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);                 // transparent
            mat.SetFloat("_Blend", add ? 2f : 0f);        // 0 alpha, 2 additive
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(add ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static List<object> L(Dictionary<string, object> j, string key) => j.Arr(key) ?? new List<object>();

        static float F(object o) => o is double d ? (float)d : o is long l ? l : o is int i ? i : 0f;

        static ParticleSystem.MinMaxCurve Range(Dictionary<string, object> j, string key, float dflt)
        {
            var l = L(j, key);
            if (l.Count >= 2) return new ParticleSystem.MinMaxCurve(F(l[0]), F(l[1]));
            if (j.ContainsKey(key) && !(j[key] is List<object>)) return new ParticleSystem.MinMaxCurve(j.F(key, dflt));
            return new ParticleSystem.MinMaxCurve(dflt);
        }
    }
}
