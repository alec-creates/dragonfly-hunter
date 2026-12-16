using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Who hunts whom among NPC bugs. Species answers come from <see cref="FoodChain"/> so there is one diet table;
    /// only the fly, which is not a playable species, is special-cased as small prey.
    /// </summary>
    public static class NpcFoodWeb
    {
        /// <summary>Number of <see cref="NpcBugKind"/> values. A test keeps this in step with the enum.</summary>
        public const int KindCount = 4;

        public static bool TryGetSpecies(NpcBugKind kind, out SpeciesId species)
        {
            switch (kind)
            {
                case NpcBugKind.Moth: species = SpeciesId.Moth; return true;
                case NpcBugKind.Dragonfly: species = SpeciesId.Dragonfly; return true;
                case NpcBugKind.PrayingMantis: species = SpeciesId.PrayingMantis; return true;
                default: species = default; return false;
            }
        }

        public static NpcBugKind KindOf(SpeciesId species)
        {
            switch (species)
            {
                case SpeciesId.Moth: return NpcBugKind.Moth;
                case SpeciesId.PrayingMantis: return NpcBugKind.PrayingMantis;
                default: return NpcBugKind.Dragonfly;
            }
        }

        public static bool CanHunt(NpcBugKind hunter, NpcBugKind target)
        {
            if (!TryGetSpecies(hunter, out SpeciesId hunterSpecies)) return false;
            if (!TryGetSpecies(target, out SpeciesId targetSpecies))
                return FoodChain.Eats(hunterSpecies, DietType.SmallPrey);
            return FoodChain.CanPreyOn(hunterSpecies, targetSpecies);
        }

        /// <summary>True when <paramref name="other"/> can hunt <paramref name="self"/>.</summary>
        public static bool IsThreat(NpcBugKind self, NpcBugKind other) => CanHunt(other, self);

        public static bool RequiresAmbush(NpcBugKind kind)
        {
            return TryGetSpecies(kind, out SpeciesId species) && FoodChain.RequiresAmbush(species);
        }

        /// <summary>True when <paramref name="hunter"/> has at least one kind it can hunt.</summary>
        public static bool HasPrey(NpcBugKind hunter)
        {
            for (int i = 0; i < KindCount; i++)
                if (CanHunt(hunter, (NpcBugKind)i)) return true;
            return false;
        }
    }
}
