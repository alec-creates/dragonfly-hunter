using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The Gene Samples one bug carries this life: <see cref="Capacity"/> slots in its abdomen. A fuller abdomen is a
    /// little heavier (<see cref="SpeedScale"/>) and glows (<see cref="Glow"/>) so loaded bugs read as targets. Samples
    /// leave by banking at an extraction zone or by dropping on death (<see cref="TakeAll"/>). Plain C#.
    /// </summary>
    public sealed class AbdomenLoot
    {
        public const int Capacity = 2;

        // Speed kept at 0, 1 and 2 samples: a gentle slow-down, never a crawl.
        private static readonly float[] SpeedByFill = { 1f, 0.95f, 0.88f };
        private static readonly float[] GlowByFill = { 0f, 0.5f, 1f };

        private readonly List<GeneSample> samples = new List<GeneSample>(Capacity);

        public int Count => samples.Count;
        public bool IsEmpty => samples.Count == 0;
        public bool IsFull => samples.Count >= Capacity;
        public bool HasRoom => samples.Count < Capacity;
        public IReadOnlyList<GeneSample> Samples => samples;

        /// <summary>0 empty to 1 full.</summary>
        public float Fill => (float)samples.Count / Capacity;

        /// <summary>Flight speed multiplier for what is carried now.</summary>
        public float SpeedScale => SpeedFor(samples.Count);

        /// <summary>0, 0.5 or 1: how brightly the abdomen glows for what is carried now.</summary>
        public float Glow => GlowFor(samples.Count);

        /// <summary>Raised whenever the carried samples change.</summary>
        public event Action Changed;

        /// <summary>Raised when a sample could not fit, so the world can drop it as a pod.</summary>
        public event Action<GeneSample> Overflowed;

        public static float SpeedFor(int count) => SpeedByFill[Clamp(count)];

        public static float GlowFor(int count) => GlowByFill[Clamp(count)];

        /// <summary>Carries <paramref name="sample"/> if there is room; otherwise reports (and raises) an overflow.</summary>
        public LootCollectResult Collect(GeneSample sample)
        {
            if (!sample.IsValid) return LootCollectResult.Invalid;
            if (IsFull)
            {
                Overflowed?.Invoke(sample);
                return LootCollectResult.Overflow;
            }
            samples.Add(sample);
            Changed?.Invoke();
            return LootCollectResult.Carried;
        }

        /// <summary>Empties the abdomen into <paramref name="into"/> (added in pick-up order) and returns how many moved.</summary>
        public int TakeAll(List<GeneSample> into)
        {
            int moved = samples.Count;
            if (moved == 0) return 0;
            into?.AddRange(samples);
            samples.Clear();
            Changed?.Invoke();
            return moved;
        }

        /// <summary>Drops everything without handing it anywhere: a fresh life.</summary>
        public void Clear()
        {
            if (samples.Count == 0) return;
            samples.Clear();
            Changed?.Invoke();
        }

        private static int Clamp(int count) => count < 0 ? 0 : count > Capacity ? Capacity : count;
    }
}
