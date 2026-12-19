using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The Mutation Snap shown when a juvenile molts into its adult in the live marsh: up to three emergence perks from
    /// <see cref="MidRunPerks"/> and a <see cref="FastMoltTimer"/>. Unlike the old emergence card it never pauses anything,
    /// so it always resolves on its own: a pick, an explicit skip, or the timer running out (no perk).
    /// </summary>
    public sealed class FastMoltOffer
    {
        public const int Choices = 3;

        public enum Outcome { Pending, Picked, Skipped, TimedOut }

        private readonly List<string> perkIds;

        private FastMoltOffer(List<string> perkIds, float seconds)
        {
            this.perkIds = perkIds;
            Timer = new FastMoltTimer(seconds);
            // Nothing to offer is the same as skipping: the adult flies on without a perk.
            if (perkIds.Count == 0) Result = Outcome.Skipped;
        }

        /// <summary>Up to <see cref="Choices"/> emergence perks in a random order.</summary>
        public static FastMoltOffer Roll(System.Random random, float seconds = FastMoltTimer.DefaultSeconds)
        {
            var ids = new List<string>(Choices);
            MidRunPerks.FillOffer(MidRunPerks.Slot.Emergence, ids, random);
            if (ids.Count > Choices) ids.RemoveRange(Choices, ids.Count - Choices);
            return new FastMoltOffer(ids, seconds);
        }

        public IReadOnlyList<string> PerkIds => perkIds;
        public FastMoltTimer Timer { get; }
        public Outcome Result { get; private set; }
        public bool IsOpen => Result == Outcome.Pending;
        /// <summary>The picked perk's id, or "" when the snap was skipped, timed out, or is still open.</summary>
        public string ChosenPerkId { get; private set; } = "";
        public MidRunPerks.Definition ChosenPerk => MidRunPerks.Get(ChosenPerkId);

        public bool Pick(int index)
        {
            if (!IsOpen || index < 0 || index >= perkIds.Count) return false;
            ChosenPerkId = perkIds[index];
            Result = Outcome.Picked;
            return true;
        }

        public bool Skip()
        {
            if (!IsOpen) return false;
            Result = Outcome.Skipped;
            return true;
        }

        /// <summary>Counts the snap down. True only on the step it times out.</summary>
        public bool Tick(float deltaSeconds)
        {
            if (!IsOpen || !Timer.Tick(deltaSeconds)) return false;
            Result = Outcome.TimedOut;
            return true;
        }

        /// <summary>
        /// Writes a resolved snap into the lineage: the picked perk becomes this flight's emergence perk, and any outcome
        /// marks the emergence choice as made so it is not offered again. Does nothing while the snap is still open.
        /// </summary>
        public bool ApplyTo(LineageData lineage)
        {
            if (lineage == null || IsOpen) return false;
            lineage.EmergencePerkId = Result == Outcome.Picked ? ChosenPerkId : "";
            lineage.EmergenceChosen = true;
            return true;
        }
    }
}
