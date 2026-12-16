using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How the weather schedule behaves: how long each spell holds, how long the blend between spells takes, which kind
    /// the run opens with, what each kind looks like and how likely it is to be picked as the next step. Plain values,
    /// read from <see cref="WeatherSettings"/> in play and built by hand in tests. Clamped so a bad asset cannot make the
    /// weather flicker or turn punishing.
    /// </summary>
    public readonly struct WeatherTuning
    {
        public readonly float MinHoldSeconds;
        public readonly float MaxHoldSeconds;
        public readonly float TransitionSeconds;
        public readonly WeatherKind StartKind;
        public readonly float RainGustsMaxHoldSeconds;
        public readonly float GustPeriodSeconds;

        private readonly WeatherLook calm;
        private readonly WeatherLook breezy;
        private readonly WeatherLook lightRain;
        private readonly WeatherLook rainGusts;
        private readonly float calmWeight;
        private readonly float breezyWeight;
        private readonly float lightRainWeight;
        private readonly float rainGustsWeight;

        public WeatherTuning(float minHoldSeconds, float maxHoldSeconds, float transitionSeconds, WeatherKind startKind,
            WeatherLook calm, WeatherLook breezy, WeatherLook lightRain, WeatherLook rainGusts,
            float calmWeight, float breezyWeight, float lightRainWeight, float rainGustsWeight,
            float rainGustsMaxHoldSeconds, float gustPeriodSeconds)
        {
            MinHoldSeconds = minHoldSeconds > 1f ? minHoldSeconds : 1f;
            MaxHoldSeconds = maxHoldSeconds > MinHoldSeconds ? maxHoldSeconds : MinHoldSeconds;
            // A blend longer than the shortest hold would never settle before the next one starts.
            float transition = transitionSeconds > 0.5f ? transitionSeconds : 0.5f;
            TransitionSeconds = transition < MinHoldSeconds ? transition : MinHoldSeconds;
            StartKind = startKind >= WeatherKind.Calm && startKind <= WeatherKind.RainGusts ? startKind : WeatherKind.Calm;
            RainGustsMaxHoldSeconds = rainGustsMaxHoldSeconds > MinHoldSeconds ? rainGustsMaxHoldSeconds : MinHoldSeconds;
            GustPeriodSeconds = gustPeriodSeconds > 1f ? gustPeriodSeconds : 1f;
            this.calm = calm;
            this.breezy = breezy;
            this.lightRain = lightRain;
            this.rainGusts = rainGusts;
            // A floor keeps every neighbour reachable, so weights of zero cannot trap the schedule in one rung pair.
            this.calmWeight = calmWeight > 0.01f ? calmWeight : 0.01f;
            this.breezyWeight = breezyWeight > 0.01f ? breezyWeight : 0.01f;
            this.lightRainWeight = lightRainWeight > 0.01f ? lightRainWeight : 0.01f;
            this.rainGustsWeight = rainGustsWeight > 0.01f ? rainGustsWeight : 0.01f;
        }

        public WeatherLook LookFor(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Breezy: return breezy;
                case WeatherKind.LightRain: return lightRain;
                case WeatherKind.RainGusts: return rainGusts;
                default: return calm;
            }
        }

        /// <summary>How strongly a kind is favoured when the schedule chooses between its two neighbouring rungs.</summary>
        public float WeightFor(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Breezy: return breezyWeight;
                case WeatherKind.LightRain: return lightRainWeight;
                case WeatherKind.RainGusts: return rainGustsWeight;
                default: return calmWeight;
            }
        }

        /// <summary>The longest a spell of this kind may hold. Stormy spells are capped shorter so they pass.</summary>
        public float MaxHoldFor(WeatherKind kind)
        {
            if (kind == WeatherKind.RainGusts && RainGustsMaxHoldSeconds < MaxHoldSeconds) return RainGustsMaxHoldSeconds;
            return MaxHoldSeconds;
        }

        /// <summary>Peaceful defaults: opens calm, mostly gentle, storms short and soft.</summary>
        public static WeatherTuning Default => new WeatherTuning(
            60f, 150f, 20f, WeatherKind.Calm,
            new WeatherLook(0.4f, 0f, 0f, 0f),
            new WeatherLook(2f, 0.15f, 0f, 0.08f),
            new WeatherLook(1.5f, 0.1f, 0.5f, 0.3f),
            new WeatherLook(3f, 0.6f, 0.85f, 0.45f),
            1f, 1f, 1f, 0.6f,
            70f, 9f);
    }
}
