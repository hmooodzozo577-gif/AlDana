using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// Spawns the particle prefabs of the VfxLibrary (B8) from a small pool per effect. One-shot effects return
    /// to the pool when their particles have finished; looping effects stay until Stop is called.
    /// </summary>
    public static class VfxService
    {
        static readonly Dictionary<string, Stack<ParticleSystem>> pool = new Dictionary<string, Stack<ParticleSystem>>();
        static Transform poolRoot;

        static VfxLibrary Lib => Bootstrap.Db != null ? Bootstrap.Db.vfx : null;

        static Transform Root
        {
            get
            {
                if (poolRoot == null)
                {
                    var go = new GameObject("VfxPool");
                    poolRoot = go.transform;
                }
                return poolRoot;
            }
        }

        public static bool Has(string id) => Lib != null && Lib.Get(id) != null && Lib.Get(id).prefab != null;

        /// <summary>Plays an effect at a position. With follow set, the effect is parented to it (for looping effects
        /// and effects at locators). Returns the system, or null when the effect is not in the library.</summary>
        public static ParticleSystem Spawn(string id, Vector3 position, Transform follow = null)
        {
            var entry = Lib != null ? Lib.Get(id) : null;
            if (entry == null || entry.prefab == null) return null;
            ParticleSystem ps = null;
            if (pool.TryGetValue(id, out var stack))
                while (stack.Count > 0 && ps == null) ps = stack.Pop();
            if (ps == null)
            {
                var go = Object.Instantiate(entry.prefab);
                go.name = id;
                ps = go.GetComponent<ParticleSystem>();
                if (ps == null) { Object.Destroy(go); return null; }
                var back = go.AddComponent<VfxReturn>();
                back.id = id;
                back.loop = entry.loop;
            }
            var t = ps.transform;
            t.SetParent(follow != null && entry.loop ? follow : Root, false);
            t.position = position;
            ps.gameObject.SetActive(true);
            ps.Clear(true);
            ps.Play(true);
            return ps;
        }

        static ParticleSystem burstEmitter;

        /// <summary>Breath bubbles rising from a point: 'count' particles with the vfx_breath_bubbles settings,
        /// from one shared emitter that never emits on its own.</summary>
        public static void Bubbles(Vector3 position, int count)
        {
            if (burstEmitter == null)
            {
                var entry = Lib != null ? Lib.Get("vfx_breath_bubbles") : null;
                if (entry == null || entry.prefab == null) return;
                var go = Object.Instantiate(entry.prefab, Root);
                go.name = "vfx_breath_bubbles_burst";
                burstEmitter = go.GetComponent<ParticleSystem>();
                if (burstEmitter == null) { Object.Destroy(go); return; }
                var em = burstEmitter.emission;
                em.rateOverTime = 0f;
                em.SetBursts(new ParticleSystem.Burst[0]);
                var main = burstEmitter.main;
                main.loop = true;
                burstEmitter.Play(true);
            }
            burstEmitter.transform.position = position;
            burstEmitter.Emit(count);
        }

        public static void Stop(ParticleSystem ps, bool clear = false)
        {
            if (ps == null) return;
            ps.Stop(true, clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
            var back = ps.GetComponent<VfxReturn>();
            if (back != null) back.ReturnWhenDone();
        }

        internal static void Return(VfxReturn r)
        {
            if (r == null) return;
            r.transform.SetParent(Root, false);
            r.gameObject.SetActive(false);
            if (!pool.TryGetValue(r.id, out var stack)) pool[r.id] = stack = new Stack<ParticleSystem>();
            stack.Push(r.GetComponent<ParticleSystem>());
        }

        /// <summary>Called on scene changes so pooled objects do not point at destroyed parents.</summary>
        public static void Clear()
        {
            pool.Clear();
            burstEmitter = null;
            if (poolRoot != null) Object.Destroy(poolRoot.gameObject);
            poolRoot = null;
        }
    }

    /// <summary>Returns a finished effect to the VfxService pool.</summary>
    public class VfxReturn : MonoBehaviour
    {
        public string id;
        public bool loop;
        bool returning;
        ParticleSystem ps;

        void OnEnable()
        {
            ps = GetComponent<ParticleSystem>();
            returning = !loop;
        }

        public void ReturnWhenDone() => returning = true;

        void LateUpdate()
        {
            if (returning && ps != null && !ps.IsAlive(true)) VfxService.Return(this);
        }
    }
}
