using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// How visible a live marsh bug is right now: <see cref="BugVisibility"/> fed with the current rain, the hiding plant
    /// it may be in (<see cref="HazardCover"/>), and its own parts and stillness (<see cref="ISightFactors"/>, else its
    /// <see cref="IMarshBug.Build"/>). NPC senses, birds and the dragonfly's aim assist scale their ranges by it.
    /// The weather code calls <see cref="SetWeather"/> when the rain changes; every machine runs the same seeded schedule,
    /// so each one can feed its own copy. Static beside <see cref="MarshBugs"/> and <see cref="HazardCover"/> for the same
    /// reason: predators ask it every frame without a scene reference.
    /// </summary>
    public static class MarshSight
    {
        private static float rain;
        private static WeatherEffectTuning weather = WeatherEffectTuning.Default;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            rain = 0f;
            weather = WeatherEffectTuning.Default;
        }

        /// <summary>Current rain, 0 dry to 1 downpour.</summary>
        public static float Rain => rain;

        /// <summary>Multiplier the weather alone puts on every spotting range (1 dry, down to the weather's floor).</summary>
        public static float RainMultiplier => WeatherEffects.VisibilityMultiplier(rain, weather);

        /// <summary>Weather wiring: the rain now (0..1) and the tuning that turns it into a visibility multiplier.</summary>
        public static void SetWeather(float currentRain, in WeatherEffectTuning tuning)
        {
            rain = float.IsNaN(currentRain) ? 0f : Mathf.Clamp01(currentRain);
            weather = tuning;
        }

        /// <summary>Visibility of something that is not a marsh bug (a plain fly): weather only.</summary>
        public static float OpenAir => BugVisibility.Combine(RainMultiplier, VisibilityFactors.Open);

        /// <summary>Visibility of <paramref name="bug"/>; at least <see cref="BugVisibility.Floor"/>, 1 for null.</summary>
        public static float Of(IMarshBug bug)
        {
            if (bug == null) return 1f;
            VisibilityFactors factors = FactorsOf(bug).InCover(HazardCover.IsConcealed(bug));
            return BugVisibility.Combine(RainMultiplier, factors);
        }

        /// <summary>
        /// Visibility with the parts term replaced by <paramref name="partsMultiplier"/>: for a spotter that already has its
        /// own detect multiplier for this bug (a bird reads a player's lineage camouflage times parts).
        /// </summary>
        public static float Of(IMarshBug bug, float partsMultiplier)
        {
            if (bug == null) return 1f;
            VisibilityFactors own = FactorsOf(bug);
            var factors = new VisibilityFactors(own.Camouflage, partsMultiplier, own.Stillness, own.StillnessReduction);
            return BugVisibility.Combine(RainMultiplier, factors.InCover(HazardCover.IsConcealed(bug)));
        }

        /// <summary>
        /// Whether <paramref name="bug"/> is a dragonfly resting on a perch, and if so whether anything hides it from above:
        /// a hiding plant or a shelter big enough for it. Online a remote player's perch is the flag its owner shares.
        /// </summary>
        public static PerchExposure PerchOf(IMarshBug bug)
        {
            if (bug == null || bug.Species != SpeciesId.Dragonfly || bug.Body == null) return PerchExposure.None;
            bool perched = bug is NetworkDragonfly shared
                ? shared.IsPerched
                : bug.Body.TryGetComponent(out DragonflyController flown) && flown.IsFlownHere && flown.IsPerched;
            if (!perched) return PerchExposure.None;
            return PerchVulnerability.Of(true, HazardCover.IsConcealed(bug) || ShelterMarker.Covers(bug.Body.position));
        }

        /// <summary>Host: this bite was a mantis killing a dragonfly on its perch, a punish its player's recap names.</summary>
        public static bool IsPerchSnatch(in BugStrikeResult result, SpeciesId attacker, IMarshBug victim) =>
            result.Eaten && attacker == SpeciesId.PrayingMantis && PerchOf(victim) != PerchExposure.None;

        /// <summary>Host: a bird may hunt this mantis now (<see cref="BirdMantisRules"/>): its camouflage is thin and nothing hides it from above.</summary>
        public static bool IsOpenToBirds(NetworkMantis mantis)
        {
            Vector3 position = mantis.Body.position;
            bool covered = mantis.Grabber.IsInReeds || HazardCover.CoversFromAbove(position) || ShelterMarker.Covers(position);
            return BirdMantisRules.IsExposed(mantis.SightFactors.Stillness, covered);
        }

        /// <summary>The bug's own terms, before cover and weather.</summary>
        public static VisibilityFactors FactorsOf(IMarshBug bug)
        {
            if (bug is ISightFactors sight) return sight.SightFactors;
            PartBuild build = bug.Build;
            if (build != null)
            {
                PartCondition motion = PartConditions.FromMotion(bug.Velocity.magnitude, false, false);
                return new VisibilityFactors(1f, build.StatMultiplier(Stat.Visibility, motion), 0f, 0f);
            }
            return VisibilityFactors.Open;
        }
    }
}
