using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Synthesises the marsh's ambient loops and the bird's call, so the scene ships with sound and no recordings.
    /// Every loop is seamless: noise is filtered round the loop twice so it joins up, slow swells repeat a whole
    /// number of times per loop, and events wrap past the end back to the start.
    /// Replace any WAV in Assets/Audio/Marsh with a real recording and the builder keeps it.
    /// </summary>
    internal static class MarshAudioSynth
    {
        public const int SampleRate = 22050;
        private const float LoopSeconds = 24f;

        public static float[] Wind(int rate)
        {
            var rng = new System.Random(11);
            int n = Length(rate);
            float[] noise = WhiteNoise(rng, n);
            // A soft breeze: mostly an airy 160-650 Hz band, with only a trace of low rumble (a heavy rumble read as engine noise).
            float[] air = LowPass(noise, rate, 650f);
            float[] floor = LowPass(noise, rate, 160f);
            float[] rumble = LowPass(noise, rate, 90f);
            var output = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                // Gusts: two slow swells that both repeat a whole number of times per loop.
                float gust = 0.7f + 0.2f * Mathf.Sin(t * Mathf.PI * 2f * 3f) + 0.1f * Mathf.Sin(t * Mathf.PI * 2f * 7f + 1.3f);
                output[i] = ((air[i] - floor[i]) * 0.9f + rumble[i] * 0.15f) * gust;
            }
            return Normalize(output, 0.5f);
        }

        public static float[] Water(int rate)
        {
            var rng = new System.Random(23);
            int n = Length(rate);
            float[] noise = WhiteNoise(rng, n);
            float[] bright = LowPass(noise, rate, 1400f);
            float[] dull = LowPass(noise, rate, 300f);
            var output = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                // Lapping: soft swells of band-limited noise.
                float lap = Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 2f * 11f)) * 0.6f + Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 2f * 17f + 2f)) * 0.4f;
                output[i] = (bright[i] - dull[i]) * (0.25f + lap * 0.75f);
            }
            // Droplets: tiny rising "plip"s here and there.
            int drops = 22;
            for (int d = 0; d < drops; d++)
            {
                int start = rng.Next(n);
                float freq = 600f + (float)rng.NextDouble() * 900f;
                float level = 0.15f + (float)rng.NextDouble() * 0.2f;
                int length = (int)(0.05f * rate);
                for (int k = 0; k < length; k++)
                {
                    float kt = (float)k / rate;
                    float env = Mathf.Exp(-kt * 70f);
                    float f = freq * (1f + kt * 12f);
                    output[(start + k) % n] += Mathf.Sin(2f * Mathf.PI * f * kt) * env * level;
                }
            }
            return Normalize(output, 0.5f);
        }

        /// <summary>A soft, distant daytime insect hum.</summary>
        public static float[] Insects(int rate)
        {
            var rng = new System.Random(37);
            int n = Length(rate);
            float[] noise = WhiteNoise(rng, n);
            float[] high = LowPass(noise, rate, 6200f);
            float[] mid = LowPass(noise, rate, 3600f);
            var output = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float seconds = (float)i / rate;
                float swell = 0.5f + 0.35f * Mathf.Sin(t * Mathf.PI * 2f * 2f) + 0.15f * Mathf.Sin(t * Mathf.PI * 2f * 5f + 0.7f);
                // A gentle flutter only: a deep 28 Hz beat on a constant bed read as a helicopter overhead.
                float pulse = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 28f * seconds);
                output[i] = (high[i] - mid[i]) * swell * pulse;
            }
            return Normalize(output, 0.45f);
        }

        /// <summary>The dusk chorus: a few crickets chirping and frogs calling now and then.</summary>
        public static float[] Chorus(int rate)
        {
            var rng = new System.Random(51);
            int n = Length(rate);
            var output = new float[n];

            float[] cricketPitch = { 4300f, 4650f, 4950f };
            float[] cricketLevel = { 0.35f, 0.25f, 0.18f };
            for (int c = 0; c < cricketPitch.Length; c++)
            {
                float time = (float)rng.NextDouble();
                while (time < LoopSeconds)
                {
                    for (int p = 0; p < 3; p++) AddTone(output, rate, time + p * 0.035f, 0.016f, cricketPitch[c], cricketLevel[c], 0f);
                    time += 0.85f + (float)rng.NextDouble() * 0.5f;
                }
            }

            float[] frogPitch = { 210f, 280f, 340f };
            for (int f = 0; f < frogPitch.Length; f++)
            {
                float time = (float)rng.NextDouble() * 4f;
                while (time < LoopSeconds)
                {
                    AddCroak(output, rate, time, frogPitch[f], 0.5f - f * 0.1f);
                    AddCroak(output, rate, time + 0.16f, frogPitch[f] * 1.06f, 0.45f - f * 0.1f);
                    time += 3f + (float)rng.NextDouble() * 4.5f;
                }
            }
            return Normalize(output, 0.5f);
        }

        /// <summary>A bird of prey's falling scream, the warning before a dive.</summary>
        public static float[] BirdCall(int rate)
        {
            var rng = new System.Random(67);
            int n = (int)(1.1f * rate);
            var output = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float sweep = Mathf.Lerp(3300f, 1900f, Mathf.Clamp01(t / 0.9f));
                float vibrato = 1f + 0.03f * Mathf.Sin(2f * Mathf.PI * 24f * t);
                phase += 2f * Mathf.PI * sweep * vibrato / rate;
                float env = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((1.05f - t) / 0.35f);
                float voice = Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 2f) + 0.15f * Mathf.Sin(phase * 3f);
                float breath = ((float)rng.NextDouble() * 2f - 1f) * 0.12f;
                output[i] = (voice + breath) * env;
            }
            return Normalize(output, 0.8f);
        }

        private static void AddTone(float[] output, int rate, float start, float duration, float freq, float level, float glide)
        {
            int first = (int)(start * rate);
            int count = (int)(duration * rate);
            for (int k = 0; k < count; k++)
            {
                float t = (float)k / rate;
                float env = Mathf.Sin(Mathf.PI * k / count);
                output[(first + k) % output.Length] += Mathf.Sin(2f * Mathf.PI * freq * (1f + glide * t) * t) * env * level;
            }
        }

        private static void AddCroak(float[] output, int rate, float start, float freq, float level)
        {
            int first = (int)(start * rate);
            int count = (int)(0.11f * rate);
            for (int k = 0; k < count; k++)
            {
                float t = (float)k / rate;
                float env = Mathf.Sin(Mathf.PI * k / count);
                float buzz = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 32f * t);
                float tone = 0f;
                for (int h = 1; h <= 5; h++) tone += Mathf.Sin(2f * Mathf.PI * freq * h * t) / h;
                output[(first + k) % output.Length] += tone * buzz * env * level;
            }
        }

        private static int Length(int rate) => (int)(LoopSeconds * rate);

        private static float[] WhiteNoise(System.Random rng, int n)
        {
            var noise = new float[n];
            for (int i = 0; i < n; i++) noise[i] = (float)rng.NextDouble() * 2f - 1f;
            return noise;
        }

        /// <summary>One-pole low pass, run round the loop twice so the end flows into the start.</summary>
        private static float[] LowPass(float[] input, int rate, float cutoff)
        {
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / rate);
            var output = new float[input.Length];
            float y = 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < input.Length; i++)
                {
                    y += a * (input[i] - y);
                    output[i] = y;
                }
            }
            return output;
        }

        private static float[] Normalize(float[] samples, float peak)
        {
            float max = 0.0001f;
            for (int i = 0; i < samples.Length; i++) max = Mathf.Max(max, Mathf.Abs(samples[i]));
            float scale = peak / max;
            for (int i = 0; i < samples.Length; i++) samples[i] *= scale;
            return samples;
        }
    }
}
