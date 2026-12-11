using System;
using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// Breath in seconds (D4). Drains underwater by drainPerSecond × the zone multiplier, refills at the surface
    /// by a fraction of max per second, warns below the warning fraction, and raises Emptied once at 0.
    /// Plain C# so EditMode tests can drive it directly.
    /// </summary>
    public sealed class BreathModel
    {
        readonly BreathSettings s;

        public float Max { get; private set; }
        public float Current { get; private set; }
        public float Fraction => Max > 0f ? Current / Max : 0f;
        public bool Warning { get; private set; }
        public bool IsEmpty => Current <= 0f;

        public event Action Emptied;
        public event Action<bool> WarningChanged;

        public BreathModel(BreathSettings settings, float max)
        {
            s = settings;
            Max = max;
            Current = max;
        }

        /// <summary>Changes the max breath (Lungs upgrade). Refill sets the current value to the new max.</summary>
        public void SetMax(float max, bool refill)
        {
            Max = Mathf.Max(0.01f, max);
            Current = refill ? Max : Mathf.Min(Current, Max);
            UpdateWarning();
        }

        public float DrainRate(Zone z) => s.drainPerSecond * s.Multiplier(z);

        /// <summary>Advances breath by dt seconds: refill at the surface, drain underwater.</summary>
        public void Tick(float dt, Zone zone, bool atSurface)
        {
            if (dt <= 0f) return;
            if (atSurface) Add(s.surfaceRefillFraction * Max * dt);
            else Remove(DrainRate(zone) * dt);
        }

        /// <summary>Air vent: restores a fraction of max breath (D11).</summary>
        public void Restore(float fraction) => Add(fraction * Max);

        /// <summary>Jellyfish sting: removes a fraction of max breath (D10).</summary>
        public void Sting(float fraction) => Remove(fraction * Max);

        /// <summary>Kick: spends seconds of breath only when enough is left (D9). Returns false when ignored.</summary>
        public bool TrySpend(float seconds)
        {
            if (Current < seconds) return false;
            Remove(seconds);
            return true;
        }

        public void Refill()
        {
            Current = Max;
            UpdateWarning();
        }

        void Add(float v)
        {
            Current = Mathf.Min(Max, Current + v);
            UpdateWarning();
        }

        void Remove(float v)
        {
            if (Current <= 0f) return;
            Current = Mathf.Max(0f, Current - v);
            UpdateWarning();
            if (Current <= 0f) Emptied?.Invoke();
        }

        void UpdateWarning()
        {
            bool w = Current < Max * s.warningFraction;
            if (w == Warning) return;
            Warning = w;
            WarningChanged?.Invoke(w);
        }
    }
}
