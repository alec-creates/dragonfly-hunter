using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Tuning for a moth life. Forage and the host plant gate egg-laying.
    /// Larva feeding and a predator escape are milestones either way.
    /// The escape also grants <see cref="EvasionPerkId"/>, which is the ascend bonus on top of that milestone.
    /// </summary>
    public static class MothRules
    {
        public const float NectarToFinish = 4f;
        public const float NectarPerFlower = 1f;
        public const int ClutchEggs = 4;
        public const string EvasionPerkId = SpeciesPowerTree.MothPetalSlip;
        public const string RareBloomPerkId = SpeciesPowerTree.MothRareBloom;

        /// <summary>Ascend essence <see cref="EvasionPerkId"/> banks when the life lays eggs.</summary>
        public static int EvasionBonusEssence
        {
            get
            {
                LifePerkDefinition perk = SpeciesPowerTree.GetPerk(EvasionPerkId);
                return perk == null ? 0 : perk.AscendEssence;
            }
        }
    }

    /// <summary>
    /// One moth life. Construct with <c>new</c> and drop it with the life.
    /// <see cref="ToLifeCompletion"/> is the value <see cref="AccountProgressionService.RecordLifeCompleted"/> takes.
    /// Milestone bits match <see cref="SpeciesCatalog"/> moth ids one for one, so the payout cap stays honest.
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
        /// Records a predator escape. The first one sets <see cref="SpeciesCatalog.MothEvadedPredator"/>
        /// and arms <see cref="MothRules.EvasionPerkId"/>. Later escapes still increment <see cref="NearMissCount"/>.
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

        /// <summary>
        /// Grants bloom and evasion perks already earned. Safe after the first grant; the build rejects duplicates.
        /// Call when the milestone happens so the stat bonus applies for the rest of the life, and again via
        /// <see cref="ToLifeCompletion"/> before the account banks the life.
        /// </summary>
        public void ApplyEarnedPerks(ActiveLifeBuild life)
        {
            if (life == null || life.Species != SpeciesId.Moth) return;
            if (HasRareBloom) life.TryGrant(MothRules.RareBloomPerkId);
            if (HasEvadedPredator) life.TryGrant(MothRules.EvasionPerkId);
        }

        public LifeCompletion ToLifeCompletion(ActiveLifeBuild life)
        {
            ApplyEarnedPerks(life);
            int milestonesMet = SurvivalMilestones;
            int cap = SpeciesCatalog.MilestoneCount(SpeciesId.Moth);
            if (milestonesMet > cap) milestonesMet = cap;
            int eggs = laid ? MothRules.ClutchEggs : 0;
            return new LifeCompletion(SpeciesId.Moth, laid, eggs, milestonesMet);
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
        public const string StillnessPerkId = SpeciesPowerTree.MantisFrozenReed;
        public const string KillingStrokePerkId = SpeciesPowerTree.MantisKillingStroke;
    }

    /// <summary>
    /// One mantis life. <see cref="IsAmbushReady"/> is the flag <see cref="FoodChain.CatchSucceeds"/> wants.
    /// Claim, a landed ambush, and an ootheca site gate laying. Holding the reed is a separate milestone.
    /// </summary>
    public sealed class MantisAmbushTracker
    {
        private const int ClaimedBit = 1;
        private const int AmbushBit = 2;
        private const int HeldBit = 4;
        private const int SiteBit = 8;

        private readonly StillnessTracker stillness = new StillnessTracker(StillnessTuning.Default);
        private float lungeCooldown;
        private int milestones;
        private bool stillnessMastered;
        private bool laid;

        public float AmbushCharge => stillness.Charge;
        public bool IsAmbushReady => stillness.IsReady;
        /// <summary>The shared stillness clock behind the charge, for visibility and debugging.</summary>
        public StillnessTracker Stillness => stillness;
        public float LungeCooldownRemaining => lungeCooldown;
        public bool IsLungeReady => IsAmbushReady && lungeCooldown <= 0f;
        public int SurvivalMilestones => CountMilestones();
        public bool HasClaimedReed => Has(ClaimedBit);
        public bool HasLandedAmbush => Has(AmbushBit);
        public bool HasHeldTerritory => Has(HeldBit);
        public bool HasOothecaSite => Has(SiteBit);
        public bool HasLaidOotheca => laid;

        public bool ReadyToLayOotheca =>
            !laid && HasClaimedReed && HasLandedAmbush && HasOothecaSite;

        /// <summary>Passes <see cref="IsAmbushReady"/> straight into <see cref="FoodChain.CatchSucceeds"/>.</summary>
        public bool CatchSucceedsAgainst(SpeciesId prey) =>
            FoodChain.CatchSucceeds(SpeciesId.PrayingMantis, prey, IsAmbushReady);

        public void Tick(float deltaTime, float speed)
        {
            if (float.IsNaN(deltaTime) || deltaTime <= 0f) return;

            // A creep keeps most of its cover, as a player's does.
            stillness.Tick(MantisCamouflageTuning.Default.CoverStep(deltaTime, speed), speed);
            if (stillness.IsReady) stillnessMastered = true;

            if (lungeCooldown > 0f)
            {
                lungeCooldown -= deltaTime;
                if (lungeCooldown < 0f) lungeCooldown = 0f;
            }
        }

        /// <summary>Commits a strike when camouflage is full, the lunge is off cooldown, and the target is in range.</summary>
        public bool TryLunge(float distance)
        {
            if (!IsLungeReady) return false;
            if (float.IsNaN(distance)) return false;
            if (distance < 0f) distance = 0f;
            if (distance > MantisRules.LungeRange) return false;

            SpendLunge();
            Set(AmbushBit);
            return true;
        }

        /// <summary>A strike was made, hit or miss: cover is gone and the lunge cools down.</summary>
        public void SpendLunge()
        {
            stillness.Break();
            lungeCooldown = MantisRules.LungeCooldown;
        }

        public bool TryClaimReed() => Set(ClaimedBit);

        public bool TryHoldTerritory()
        {
            if (!HasClaimedReed) return false;
            return Set(HeldBit);
        }

        public bool TryMarkOothecaSite()
        {
            if (!HasClaimedReed) return false;
            return Set(SiteBit);
        }

        public bool TryLayOotheca()
        {
            if (!ReadyToLayOotheca) return false;
            laid = true;
            return true;
        }

        public void ApplyEarnedPerks(ActiveLifeBuild life)
        {
            if (life == null || life.Species != SpeciesId.PrayingMantis) return;
            if (stillnessMastered) life.TryGrant(MantisRules.StillnessPerkId);
            if (HasLandedAmbush) life.TryGrant(MantisRules.KillingStrokePerkId);
        }

        public LifeCompletion ToLifeCompletion(ActiveLifeBuild life)
        {
            ApplyEarnedPerks(life);
            int milestonesMet = SurvivalMilestones;
            int cap = SpeciesCatalog.MilestoneCount(SpeciesId.PrayingMantis);
            if (milestonesMet > cap) milestonesMet = cap;
            int eggs = laid ? MantisRules.OothecaEggs : 0;
            return new LifeCompletion(SpeciesId.PrayingMantis, laid, eggs, milestonesMet);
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
            if (HasClaimedReed) count++;
            if (HasLandedAmbush) count++;
            if (HasHeldTerritory) count++;
            if (HasOothecaSite) count++;
            return count;
        }
    }

    /// <summary>One hunter against one prey, already resolved into distance and defense. The evaluator does not read the scene.</summary>
    public readonly struct PredationAttempt
    {
        public readonly SpeciesId Hunter;
        public readonly SpeciesId Target;
        public readonly float Distance;
        public readonly float StrikeRange;
        public readonly bool AmbushReady;
        public readonly int ChitinCharges;
        public readonly bool ChitinGraceActive;

        public PredationAttempt(
            SpeciesId hunter,
            SpeciesId target,
            float distance,
            float strikeRange,
            bool ambushReady,
            int chitinCharges = 0,
            bool chitinGraceActive = false)
        {
            Hunter = hunter;
            Target = target;
            Distance = distance;
            StrikeRange = strikeRange;
            AmbushReady = ambushReady;
            ChitinCharges = chitinCharges;
            ChitinGraceActive = chitinGraceActive;
        }
    }

    /// <summary>Result of <see cref="PredationRules.Evaluate"/>. A plate absorbs the hit that would have landed, then grace holds until it ends.</summary>
    public readonly struct PredationOutcome
    {
        public readonly bool IsLegalPrey;
        public readonly bool InStrikeRange;
        public readonly bool Caught;
        public readonly bool AbsorbedByChitin;
        public readonly bool HeldByChitinGrace;

        public PredationOutcome(bool isLegalPrey, bool inStrikeRange, bool caught, bool absorbedByChitin, bool heldByChitinGrace)
        {
            IsLegalPrey = isLegalPrey;
            InStrikeRange = inStrikeRange;
            Caught = caught;
            AbsorbedByChitin = absorbedByChitin;
            HeldByChitinGrace = heldByChitinGrace;
        }
    }

    /// <summary>One nearby hunter for <see cref="PredationRules.ComputePredatorThreatIntensity"/>.</summary>
    public readonly struct PredatorThreatSample
    {
        public readonly SpeciesId Hunter;
        public readonly float Distance;
        public readonly float ClosingSpeed;
        public readonly bool AmbushReady;

        public PredatorThreatSample(SpeciesId hunter, float distance, float closingSpeed, bool ambushReady)
        {
            Hunter = hunter;
            Distance = distance;
            ClosingSpeed = closingSpeed;
            AmbushReady = ambushReady;
        }
    }

    /// <summary>
    /// Catch and threat checks shared by players and NPCs.
    /// <see cref="ChitinPlatingId"/> is <see cref="EvolutionCatalog.ChitinPlatingId"/>.
    /// The grace window matches the shield invulnerability already used when an exoskeleton saves a life.
    /// </summary>
    public static class PredationRules
    {
        public const float ChitinGraceSeconds = 2f;
        public const float DefaultAwarenessRadius = 8f;
        public const float ClosingSpeedForFullThreat = 8f;
        /// <summary>Share of the remaining gap that a full closing speed can fill. A hunter already on top of you stays at 1.</summary>
        public const float ClosingLift = 0.5f;
        public const float AmbushThreatBonus = 0.25f;

        public static bool IsChitinPlating(string defenseId)
        {
            return !string.IsNullOrEmpty(defenseId) && defenseId == EvolutionCatalog.ChitinPlatingId;
        }

        public static PredationOutcome Evaluate(in PredationAttempt attempt)
        {
            bool legal = FoodChain.CanPreyOn(attempt.Hunter, attempt.Target);
            bool inRange = IsInStrikeRange(attempt.Distance, attempt.StrikeRange);
            bool wouldHit = inRange && FoodChain.CatchSucceeds(attempt.Hunter, attempt.Target, attempt.AmbushReady);
            if (!wouldHit)
                return new PredationOutcome(legal, inRange, false, false, false);

            // An open grace window is the plate already spent. Do not spend a second charge.
            if (attempt.ChitinGraceActive)
                return new PredationOutcome(legal, inRange, false, false, true);

            if (attempt.ChitinCharges > 0)
                return new PredationOutcome(legal, inRange, false, true, false);

            return new PredationOutcome(legal, inRange, true, false, false);
        }

        public static float ComputePredatorThreatIntensity(SpeciesId self, ReadOnlySpan<PredatorThreatSample> hunters)
        {
            return ComputePredatorThreatIntensity(self, hunters, DefaultAwarenessRadius);
        }

        /// <summary>
        /// Normalized danger, 0 calm to 1 critical, for <see cref="RunState.SetThreatIntensity"/>.
        /// The loudest legal hunter wins. Hunters outside <paramref name="awarenessRadius"/> contribute nothing,
        /// so a distant crowd cannot pile into a full vignette.
        /// </summary>
        public static float ComputePredatorThreatIntensity(
            SpeciesId self,
            ReadOnlySpan<PredatorThreatSample> hunters,
            float awarenessRadius)
        {
            if (hunters.Length == 0) return 0f;
            if (float.IsNaN(awarenessRadius) || awarenessRadius <= 0f) return 0f;

            float best = 0f;
            for (int i = 0; i < hunters.Length; i++)
            {
                float intensity = IntensityFrom(self, hunters[i], awarenessRadius);
                if (intensity > best) best = intensity;
            }
            if (best < 0f || float.IsNaN(best)) return 0f;
            if (best > 1f) return 1f;
            return best;
        }

        private static float IntensityFrom(SpeciesId self, PredatorThreatSample sample, float awarenessRadius)
        {
            if (!FoodChain.CanPreyOn(sample.Hunter, self)) return 0f;

            float distance = sample.Distance;
            if (float.IsNaN(distance)) return 0f;
            if (distance < 0f) distance = 0f;
            if (distance >= awarenessRadius) return 0f;

            float proximity = 1f - distance / awarenessRadius;
            float closing = sample.ClosingSpeed;
            if (float.IsNaN(closing) || closing < 0f) closing = 0f;
            float closing01 = closing >= ClosingSpeedForFullThreat ? 1f : closing / ClosingSpeedForFullThreat;
            float intensity = proximity + (1f - proximity) * (closing01 * ClosingLift);

            if (sample.AmbushReady && FoodChain.RequiresAmbush(sample.Hunter))
                intensity += AmbushThreatBonus;

            if (intensity < 0f || float.IsNaN(intensity)) return 0f;
            if (intensity > 1f) return 1f;
            return intensity;
        }

        private static bool IsInStrikeRange(float distance, float strikeRange)
        {
            if (float.IsNaN(distance) || float.IsNaN(strikeRange) || strikeRange < 0f) return false;
            if (distance < 0f) distance = 0f;
            return distance <= strikeRange;
        }
    }
}
