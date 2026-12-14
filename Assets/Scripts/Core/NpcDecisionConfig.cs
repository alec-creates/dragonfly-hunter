using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Decision tuning for every species, indexed by <see cref="SpeciesId"/>.
    /// The array passed in is copied, same as <see cref="MarshEcosystemConfig"/>.
    /// Share one instance across the marsh; each NPC still gets its own <see cref="NpcBrain"/>.
    /// </summary>
    public sealed class NpcDecisionConfig
    {
        private readonly NpcSpeciesDecisionTuning[] tunings;

        public NpcDecisionConfig(NpcSpeciesDecisionTuning[] tunings)
        {
            if (tunings == null) throw new ArgumentNullException(nameof(tunings));

            int count = SpeciesCatalog.Count;
            if (tunings.Length != count)
                throw new ArgumentException("Need one decision tuning per SpeciesId.", nameof(tunings));

            this.tunings = new NpcSpeciesDecisionTuning[count];
            for (int i = 0; i < count; i++)
            {
                NpcSpeciesDecisionTuning tuning = tunings[i];
                if (tuning == null)
                    throw new ArgumentException("Decision tuning for " + (SpeciesId)i + " is missing.", nameof(tunings));
                if (tuning.Species != (SpeciesId)i)
                    throw new ArgumentException(
                        "Decision tuning at index " + i + " is for " + tuning.Species + ", not " + (SpeciesId)i + ".",
                        nameof(tunings));
                this.tunings[i] = tuning;
            }
        }

        public NpcSpeciesDecisionTuning TuningFor(SpeciesId species)
        {
            int index = (int)species;
            if ((uint)index >= (uint)tunings.Length)
                throw new ArgumentOutOfRangeException(nameof(species));
            return tunings[index];
        }

        public static NpcDecisionConfig CreateDefault()
        {
            int count = SpeciesCatalog.Count;
            NpcSpeciesDecisionTuning[] built = new NpcSpeciesDecisionTuning[count];
            for (int i = 0; i < count; i++)
                built[i] = NpcSpeciesDecisionTuning.CreateDefault((SpeciesId)i);
            return new NpcDecisionConfig(built);
        }
    }
}
