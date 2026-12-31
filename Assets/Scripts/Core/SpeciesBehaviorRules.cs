using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Tuning for a moth life. Forage and the host plant gate egg-laying.
    /// Larva feeding and a predator escape are milestones either way.
    /// </summary>
    public static class MothRules
    {
        public const float NectarToFinish = 4f;
        public const float NectarPerFlower = 1f;
        public const int ClutchEggs = 4;
    }

    /// <summary>
    /// One moth life. Construct with <c>new</c> and drop it with the life.
    /// Milestone bits match <see cref="SpeciesCatalog"/> moth ids one for one.
    /// </summary>
    public sealed class MothLifeTracker
    {
        private const int LarvaFedBit = 1;
        private const int RareBloomBit = 2;
        private const int EvadedBit = 4;
        private const int HostPlantBit = 8;

        private float nectar;
        private int nearMisses;
        private int milestones;
        private bool laid;

        public float NectarCollected => nectar;

        public float ForageProgress
        {
            get
            {
                float required = MothRules.NectarToFinish;
                if (required <= 0f) return 1f;
                float progress = nectar / required;
                if (progress < 0f) return 0f;
                if (progress > 1f) return 1f;
                return progress;
            }
        }

        public int NearMissCount => nearMisses;
        public int SurvivalMilestones => CountMilestones();
        public bool HasFedLarva => Has(LarvaFedBit);
        public bool HasRareBloom => Has(RareBloomBit);
        public bool HasEvadedPredator => Has(EvadedBit);
        public bool HasHostPlant => Has(HostPlantBit);
        public bool HasLaidEggs => laid;

        public bool ReadyToLayEggs =>
            !laid && HasHostPlant && nectar >= MothRules.NectarToFinish;

        public void AddNectar(float amount)
        {
            if (float.IsNaN(amount) || amount <= 0f) return;
            nectar += amount;
            float cap = MothRules.NectarToFinish;
            if (cap < 0f) cap = 0f;
            if (nectar > cap) nectar = cap;
        }

        public bool TryFeedLarva() => Set(LarvaFedBit);

        public bool TryDiscoverRareBloom()
        {
            if (!Set(RareBloomBit)) return false;
            AddNectar(MothRules.NectarPerFlower);
            return true;
        }

        /// <summary>
        /// Records a predator escape. The first one sets <see cref="SpeciesCatalog.MothEvadedPredator"/>.
        /// Later escapes still increment <see cref="NearMissCount"/>.
        /// Returns true only when the milestone is new.
        /// </summary>
        public bool TryEvadePredator()
        {
            if (nearMisses < int.MaxValue) nearMisses++;
            return Set(EvadedBit);
        }

        public bool TryReachHostPlant() => Set(HostPlantBit);

        public bool TryLayEggs()
        {
            if (!ReadyToLayEggs) return false;
            laid = true;
            return true;
        }

        private bool Has(int bit) => (milestones & bit) != 0;

        private bool Set(int bit)
        {
            if (Has(bit)) return false;
            milestones |= bit;
            return true;
        }

        private int CountMilestones()
        {
            int count = 0;
            if (HasFedLarva) count++;
            if (HasRareBloom) count++;
            if (HasEvadedPredator) count++;
            if (HasHostPlant) count++;
            return count;
        }
    }

    /// <summary>
    /// Tuning for a mantis life. Stillness fills <see cref="MantisAmbushTracker.AmbushCharge"/> through the shared
    /// <see cref="StillnessTracker"/>, whose <see cref="StillnessTuning"/> owns the still speed and fill times.
    /// Movement empties it, a creep slowly (<see cref="MantisCamouflageTuning.CoverStep"/>). The lunge uses <see cref="LungeRange"/> and then waits <see cref="LungeCooldown"/>.
    /// </summary>
    public static class MantisRules
    {
        public const float SecondsToFullCharge = StillnessTuning.DefaultSecondsToFill;
        public const float SecondsToBreakCover = StillnessTuning.DefaultSecondsToBreak;
        public const float StillSpeed = StillnessTuning.DefaultStillSpeed;
        public const float LungeRange = 2.5f;
        public const float LungeCooldown = 3f;
        public const int OothecaEggs = 4;
    }

    /// <summary>
    /// One wild mantis's cover and lunge.
    /// </summary>
    public sealed class MantisAmbushTracker
    {
        private readonly StillnessTracker stillness = new StillnessTracker(StillnessTuning.Default);
        private float lungeCooldown;

        public float AmbushCharge => stillness.Charge;
        public bool IsAmbushReady => stillness.IsReady;
        /// <summary>The shared stillness clock behind the charge, for visibility and debugging.</summary>
        public StillnessTracker Stillness => stillness;
        public float LungeCooldownRemaining => lungeCooldown;
        public bool IsLungeReady => IsAmbushReady && lungeCooldown <= 0f;
        public bool HasLandedAmbush { get; private set; }

        public void Tick(float deltaTime, float speed)
        {
            if (float.IsNaN(deltaTime) || deltaTime <= 0f) return;

            // A creep keeps most of its cover, as a player's does.
            stillness.Tick(MantisCamouflageTuning.Default.CoverStep(deltaTime, speed), speed);

            if (lungeCooldown > 0f)
            {
                lungeCooldown -= deltaTime;
                if (lungeCooldown < 0f) lungeCooldown = 0f;
            }
        }

        /// <summary>
        /// A strike was made, hit or miss: cover is gone and the lunge cools down. <paramref name="landed"/> is remembered in
        /// <see cref="HasLandedAmbush"/>.
        /// </summary>
        public void SpendLunge(bool landed)
        {
            stillness.Break();
            lungeCooldown = MantisRules.LungeCooldown;
            if (landed) HasLandedAmbush = true;
        }
    }

    /// <summary>How a hunter closing in raises the alarm of what it hunts.</summary>
    public static class PredationRules
    {
        public const float ClosingSpeedForFullThreat = 8f;
        /// <summary>Share of the remaining gap that a full closing speed can fill. A hunter already on top of you stays at 1.</summary>
        public const float ClosingLift = 0.5f;
    }
}
