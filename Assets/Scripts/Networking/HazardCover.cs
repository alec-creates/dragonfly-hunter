using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The hazard plants that hide bugs (the Broad Fern hides a moth), for anything that looks for prey: NPCs, birds and aim
    /// assist see a hidden bug only from close by, and each machine dims other players hidden inside. Pure geometry on synced positions, so every machine
    /// agrees without a message. Static beside <see cref="MarshBugs"/>: predators ask it every frame without a scene
    /// reference. <see cref="MarshSight"/> turns concealment into the camouflage term of a bug's visibility.
    /// </summary>
    public static class HazardCover
    {
        private struct Cover
        {
            public Vector3 Position;
            public HazardPlantTuning Tuning;
        }

        private static readonly List<Cover> covers = new List<Cover>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => covers.Clear();

        public static int Count => covers.Count;

        /// <summary>Adds a plant if it hides anything; plants that hide nothing are ignored.</summary>
        public static void Add(Vector3 position, HazardPlantTuning tuning)
        {
            if (tuning == null || tuning.ConcealTargets == HazardTargets.None) return;
            covers.Add(new Cover { Position = position, Tuning = tuning });
        }

        public static void Clear() => covers.Clear();

        /// <summary>True while <paramref name="bug"/> is inside a plant that hides its kind.</summary>
        public static bool IsConcealed(IMarshBug bug) => bug != null && bug.Body != null && TryGetBrightness(bug.Species, bug.Body.position, out _);

        /// <summary>True inside any plant that hides something: seen from above, its leaves cover every bug under them.</summary>
        public static bool CoversFromAbove(Vector3 position)
        {
            for (int i = 0; i < covers.Count; i++)
                if (HazardRules.Inside(covers[i].Tuning, covers[i].Position, position)) return true;
            return false;
        }

        /// <summary>True when a bug of <paramref name="species"/> at <paramref name="position"/> is hidden; how bright others see it.</summary>
        public static bool TryGetBrightness(SpeciesId species, Vector3 position, out float brightness)
        {
            HazardTargets who = HazardRules.TargetOf(species);
            for (int i = 0; i < covers.Count; i++)
            {
                Cover cover = covers[i];
                if (!HazardRules.Conceals(cover.Tuning, who) || !HazardRules.Inside(cover.Tuning, cover.Position, position)) continue;
                brightness = cover.Tuning.ConcealBrightness;
                return true;
            }
            brightness = 1f;
            return false;
        }
    }
}
