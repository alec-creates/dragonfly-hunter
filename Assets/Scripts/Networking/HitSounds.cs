using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The default hit sounds, made in code once so they need no asset (a clip set on
    /// <see cref="HitFeedbackSettings"/> replaces each). Short and dry: a chitin crunch for a bite, a whoosh into a
    /// sharp snap for a dash hit, a soft pop for eating a fly, and a dull thump with a falling buzz for being bitten.
    /// </summary>
    public static class HitSounds
    {
        private const int SampleRate = 44100;

        private static AudioClip crunch;
        private static AudioClip slash;
        private static AudioClip hurt;
        private static AudioClip pop;

        public static AudioClip Crunch => crunch != null ? crunch : crunch = Make("HitCrunch", 0.12f, 101, CrunchSample);
        public static AudioClip Slash => slash != null ? slash : slash = Make("HitSlash", 0.24f, 203, SlashSample);
        public static AudioClip Pop => pop != null ? pop : pop = Make("CatchPop", 0.08f, 409, PopSample);
        public static AudioClip Hurt => hurt != null ? hurt : hurt = Make("HitHurt", 0.26f, 307, HurtSample);

        private delegate float Sample(float t, float noise, ref float state);

        private static AudioClip Make(string name, float seconds, int seed, Sample sample)
        {
            var rng = new System.Random(seed);
            int length = Mathf.RoundToInt(SampleRate * seconds);
            var data = new float[length];
            float state = 0f;
            float peak = 0.0001f;
            for (int i = 0; i < length; i++)
            {
                float noise = (float)rng.NextDouble() * 2f - 1f;
                data[i] = sample(i / (float)SampleRate, noise, ref state);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            // A few samples of fade-in so no clip starts with a click of its own.
            for (int i = 0; i < length; i++) data[i] = data[i] / peak * 0.9f * Mathf.Clamp01(i / 24f);
            AudioClip clip = AudioClip.Create(name, length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>A snap transient, then crackly mid-band noise chopped into grains: shell giving way.</summary>
        private static float CrunchSample(float t, float noise, ref float low)
        {
            low += 0.35f * (noise - low);
            float band = noise - low;
            float snap = Mathf.Exp(-t / 0.004f) * Mathf.Sin(2f * Mathf.PI * 2400f * t);
            float grains = 0.55f + 0.45f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 140f * t + 3f * Mathf.Sin(2f * Mathf.PI * 37f * t)));
            float body = band * grains * Mathf.Exp(-t / 0.035f);
            float knock = Mathf.Sin(2f * Mathf.PI * 180f * t) * Mathf.Exp(-t / 0.02f) * 0.6f;
            return snap * 0.8f + body + knock;
        }

        /// <summary>A rising air whoosh that cuts into a bright, short slash-crack at about 0.12 s.</summary>
        private static float SlashSample(float t, float noise, ref float low)
        {
            const float hit = 0.12f;
            float cutoff = t < hit ? Mathf.Lerp(0.04f, 0.3f, t / hit) : 0.3f;
            low += cutoff * (noise - low);
            float whooshEnv = t < hit ? Mathf.SmoothStep(0f, 1f, t / hit) * 0.5f : 0.5f * Mathf.Exp(-(t - hit) / 0.02f);
            float whoosh = low * whooshEnv;
            if (t < hit) return whoosh;
            float after = t - hit;
            float crack = (noise - low) * Mathf.Exp(-after / 0.012f) * 1.3f;
            float ring = Mathf.Sin(2f * Mathf.PI * 3100f * after) * Mathf.Exp(-after / 0.03f) * 0.35f;
            float thud = Mathf.Sin(2f * Mathf.PI * 150f * after) * Mathf.Exp(-after / 0.03f) * 0.5f;
            return whoosh + crack + ring + thud;
        }

        /// <summary>A soft, rounded pop for eating a fly: a quick downward blip with a breath of noise, no crack.</summary>
        private static float PopSample(float t, float noise, ref float low)
        {
            low += 0.12f * (noise - low);
            float pitch = Mathf.Lerp(720f, 260f, Mathf.Clamp01(t / 0.05f));
            float blip = Mathf.Sin(2f * Mathf.PI * pitch * t) * Mathf.Exp(-t / 0.018f);
            float puff = low * 0.35f * Mathf.Exp(-t / 0.01f);
            return blip + puff;
        }

        /// <summary>A soft low thump under a short downward buzz, like wings faltering.</summary>
        private static float HurtSample(float t, float noise, ref float low)
        {
            low += 0.08f * (noise - low);
            float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 70f, t / 0.26f) * t) * Mathf.Exp(-t / 0.06f);
            float pitch = Mathf.Lerp(420f, 220f, Mathf.Clamp01(t / 0.22f));
            float buzz = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * pitch * t)) * 0.18f * Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-t / 0.09f);
            float breath = low * 0.6f * Mathf.Exp(-t / 0.05f);
            return thump + buzz + breath;
        }
    }
}
