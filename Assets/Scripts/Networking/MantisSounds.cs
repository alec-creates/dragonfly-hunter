using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The mantis's give-away sounds, made in code once so they need no asset, like <see cref="HitSounds"/>: a dry rising
    /// rasp as the forelegs cock, a sharp click as they snap shut, and a leafy rush for a pounce.
    /// </summary>
    public static class MantisSounds
    {
        private const int SampleRate = 44100;

        private static AudioClip rasp;
        private static AudioClip snap;
        private static AudioClip leap;

        public static AudioClip Rasp => rasp != null ? rasp : rasp = Make("MantisRasp", 0.22f, 503, RaspSample);
        public static AudioClip Snap => snap != null ? snap : snap = Make("MantisSnap", 0.07f, 607, SnapSample);
        public static AudioClip Leap => leap != null ? leap : leap = Make("MantisLeap", 0.24f, 709, LeapSample);

        private delegate float Sample(float t, float noise, ref float low);

        private static AudioClip Make(string name, float seconds, int seed, Sample sample)
        {
            var rng = new System.Random(seed);
            var data = new float[Mathf.RoundToInt(SampleRate * seconds)];
            float low = 0f;
            float peak = 0.0001f;
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = sample(i / (float)SampleRate, (float)rng.NextDouble() * 2f - 1f, ref low);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            // A few samples of fade at each end so no clip clicks on its own.
            for (int i = 0; i < data.Length; i++)
                data[i] = data[i] / peak * 0.9f * Mathf.Clamp01(i / 24f) * Mathf.Clamp01((data.Length - 1 - i) / 200f);
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Bright noise scraped into ridges that come faster and faster.</summary>
        private static float RaspSample(float t, float noise, ref float low)
        {
            low += 0.3f * (noise - low);
            float ridges = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (60f * t + 180f * t * t));
            return (noise - low) * ridges * ridges * Mathf.Lerp(0.35f, 1f, t / 0.18f);
        }

        /// <summary>One hard, dry click with a short woody knock under it.</summary>
        private static float SnapSample(float t, float noise, ref float low)
        {
            low += 0.4f * (noise - low);
            return (noise - low) * Mathf.Exp(-t / 0.004f) + Mathf.Sin(2f * Mathf.PI * 900f * t) * Mathf.Exp(-t / 0.009f) * 0.7f;
        }

        /// <summary>A quick push through leaves: soft noise that peaks early and falls away.</summary>
        private static float LeapSample(float t, float noise, ref float low)
        {
            low += 0.18f * (noise - low);
            return low * Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t / 0.08f);
        }
    }
}
