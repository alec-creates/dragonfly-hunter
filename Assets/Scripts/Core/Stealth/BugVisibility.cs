namespace DragonflyHunter.Core
{
    /// <summary>
    /// The one visibility rule: how far a bug can be spotted, as a multiple of the spotter's base range.
    /// Weather rain x camouflage (cover) x parts x stillness, floored at <see cref="Floor"/> so nothing is ever fully
    /// invisible. Aim assist, NPC senses and birds all scale their ranges by it, and the mantis camouflage reports through
    /// it. The weather and Mantis code call <see cref="Combine(float, in WeatherEffectTuning, in VisibilityFactors)"/>
    /// (or <c>MarshSight</c> in Networking, which fills the factors for a live bug).
    /// </summary>
    public static class BugVisibility
    {
        /// <summary>Lowest visibility anything can have: the same 20% floor every stat multiplier uses.</summary>
        public const float Floor = AccountProgressionService.MinStatMultiplier;
        /// <summary>Camouflage multiplier inside a hiding plant (a moth in a Broad Fern). The floor still applies.</summary>
        public const float InCover = 0f;
        /// <summary>Share of visibility a full stillness charge removes from an ordinary bug. A tuning guess.</summary>
        public const float DefaultStillnessReduction = 0.15f;

        /// <summary>Visibility from a rain multiplier (1 dry, see <see cref="WeatherEffects.VisibilityMultiplier"/>) and the bug's factors.</summary>
        public static float Combine(float rainMultiplier, in VisibilityFactors factors)
        {
            float rain = float.IsNaN(rainMultiplier) || rainMultiplier < 0f ? 1f : rainMultiplier;
            float still = 1f - factors.StillnessReduction * factors.Stillness;
            float visibility = rain * factors.Camouflage * factors.Parts * still;
            if (float.IsNaN(visibility) || float.IsInfinity(visibility)) return 1f;
            return visibility < Floor ? Floor : visibility;
        }

        /// <summary>Visibility with the weather read straight from a rain amount (0 dry to 1 downpour).</summary>
        public static float Combine(float rain, in WeatherEffectTuning weather, in VisibilityFactors factors)
        {
            float rainMultiplier = float.IsNaN(rain) ? 1f : WeatherEffects.VisibilityMultiplier(rain, weather);
            return Combine(rainMultiplier, factors);
        }

        /// <summary>A spotter's base range scaled by <paramref name="visibility"/> (clamped to at least the floor).</summary>
        public static float SpotRange(float baseRange, float visibility)
        {
            if (float.IsNaN(baseRange) || baseRange <= 0f) return 0f;
            float v = float.IsNaN(visibility) ? 1f : visibility < Floor ? Floor : visibility;
            return baseRange * v;
        }
    }
}
