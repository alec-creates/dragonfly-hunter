using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Distances, dwell, and biases for one species. Construct with <c>new</c> or take
    /// <see cref="CreateDefault"/>, which reads <see cref="NpcSpeciesProfile"/> so the radii
    /// stay aligned with the population planner. Invalid bands throw; a live brain never sees them.
    /// </summary>
    public sealed class NpcSpeciesDecisionTuning
    {
        public const float DefaultFleeEnterIntensity = 0.45f;
        public const float DefaultFleeExitIntensity = 0.22f;
        public const float DefaultFleeExitDistanceScale = 1.4f;
        public const float DefaultEngageExitDistanceScale = 1.35f;
        public const float DefaultMinFleeSeconds = 0.75f;
        public const float DefaultMinHuntSeconds = 0.6f;
        public const float DefaultMinStalkSeconds = 0.45f;
        public const float DefaultMinAmbushSeconds = 0.8f;
        public const float DefaultRetargetMargin = 0.2f;
        public const float DefaultPlayerHuntBias = 0.08f;
        public const float DefaultClosingScoreWeight = 0.15f;
        public const float DefaultWanderHoldSeconds = 2.5f;
        public const float DefaultWanderUrgency = 0.25f;
        public const float DefaultForageUrgency = 0.4f;
        /// <summary>Ambush begins this many lunge-lengths out, so the set starts before the jaw can reach.</summary>
        public const float DefaultAmbushEnterScale = 1.35f;
        /// <summary>Prey must clear this many lunge-lengths before a set is abandoned.</summary>
        public const float DefaultAmbushLeashScale = 2.2f;
        public const float HuntApproachMinUrgency = 0.45f;
        public const float HuntApproachMaxUrgency = 0.85f;
        public const float StalkApproachMaxUrgency = 0.5f;
        /// <summary>Same-stage rival must be this many instars smaller to count as clearly weaker.</summary>
        public const int DefaultCannibalMinInstarAdvantage = 1;
        /// <summary>Target size power divided by ours. At or below this, the rival is clearly smaller.</summary>
        public const float DefaultCannibalMaxSizeRatio = 0.8f;
        /// <summary>Vitality divided by the stage maximum. At or below this, a rival who is not larger is hurt enough to hunt.</summary>
        public const float DefaultCannibalWeakVitalityFraction = 0.45f;
        /// <summary>How far an empty stomach pushes a borderline, not-larger rival. 0 leaves hunger out of the choice.</summary>
        public const float DefaultCannibalHungerWeight = 0.7f;
        /// <summary>Hunger will not consider a rival whose size ratio is above this. 1 means "not larger than us".</summary>
        public const float DefaultCannibalHungerSizeRatio = 1f;
        /// <summary>Added to the prey score of a clearly weaker rival so they beat a moth at the same distance.</summary>
        public const float DefaultCannibalPreference = 0.35f;

        public NpcSpeciesDecisionTuning(
            SpeciesId species,
            NpcBehaviorState calmState,
            bool canFlee,
            bool canHunt,
            bool canStalk,
            bool canAmbush,
            float fleeRadius,
            float huntAcquireRadius,
            float strikeRadius,
            float stalkRadius,
            float ambushEnterRadius,
            float ambushLeashRadius,
            float fleeEnterIntensity = DefaultFleeEnterIntensity,
            float fleeExitIntensity = DefaultFleeExitIntensity,
            float fleeExitDistanceScale = DefaultFleeExitDistanceScale,
            float engageExitDistanceScale = DefaultEngageExitDistanceScale,
            float minFleeSeconds = DefaultMinFleeSeconds,
            float minHuntSeconds = DefaultMinHuntSeconds,
            float minStalkSeconds = DefaultMinStalkSeconds,
            float minAmbushSeconds = DefaultMinAmbushSeconds,
            float retargetMargin = DefaultRetargetMargin,
            float playerHuntBias = DefaultPlayerHuntBias,
            float closingScoreWeight = DefaultClosingScoreWeight,
            float wanderHoldSeconds = DefaultWanderHoldSeconds,
            float wanderUrgency = DefaultWanderUrgency,
            float forageUrgency = DefaultForageUrgency,
            int cannibalMinInstarAdvantage = DefaultCannibalMinInstarAdvantage,
            float cannibalMaxSizeRatio = DefaultCannibalMaxSizeRatio,
            float cannibalWeakVitalityFraction = DefaultCannibalWeakVitalityFraction,
            float cannibalHungerWeight = DefaultCannibalHungerWeight,
            float cannibalHungerSizeRatio = DefaultCannibalHungerSizeRatio,
            float cannibalPreference = DefaultCannibalPreference)
        {
            if (!Enum.IsDefined(typeof(SpeciesId), species))
                throw new ArgumentOutOfRangeException(nameof(species), "Unknown species.");
            if (calmState != NpcBehaviorState.Wander && calmState != NpcBehaviorState.Forage)
                throw new ArgumentException(
                    "The calm state is wander or forage. Engaged states need a target.",
                    nameof(calmState));

            Species = species;
            CalmState = calmState;
            CanFlee = canFlee;
            CanHunt = canHunt;
            CanStalk = canStalk;
            CanAmbush = canAmbush;

            FleeRadius = RequireNonNegative(nameof(fleeRadius), fleeRadius);
            HuntAcquireRadius = RequireNonNegative(nameof(huntAcquireRadius), huntAcquireRadius);
            StrikeRadius = RequireNonNegative(nameof(strikeRadius), strikeRadius);
            StalkRadius = RequireNonNegative(nameof(stalkRadius), stalkRadius);
            AmbushEnterRadius = RequireNonNegative(nameof(ambushEnterRadius), ambushEnterRadius);
            AmbushLeashRadius = RequireNonNegative(nameof(ambushLeashRadius), ambushLeashRadius);

            FleeEnterIntensity = RequireRange(nameof(fleeEnterIntensity), fleeEnterIntensity, 0f, 1f);
            FleeExitIntensity = RequireRange(nameof(fleeExitIntensity), fleeExitIntensity, 0f, 1f);
            if (FleeExitIntensity >= FleeEnterIntensity)
                throw new ArgumentException(
                    "Flee exit intensity must be below the enter intensity so a bug on the boundary does not flicker.",
                    nameof(fleeExitIntensity));

            FleeExitDistanceScale = RequireFinite(nameof(fleeExitDistanceScale), fleeExitDistanceScale);
            EngageExitDistanceScale = RequireFinite(nameof(engageExitDistanceScale), engageExitDistanceScale);
            if (FleeExitDistanceScale <= 1f)
                throw new ArgumentOutOfRangeException(
                    nameof(fleeExitDistanceScale),
                    "Flee exit distance must sit outside the enter radius.");
            if (EngageExitDistanceScale <= 1f)
                throw new ArgumentOutOfRangeException(
                    nameof(engageExitDistanceScale),
                    "Disengage distance must sit outside the acquire radius.");

            if (canFlee && FleeRadius <= 0f)
                throw new ArgumentOutOfRangeException(nameof(fleeRadius), "A fleeing species needs a flee radius.");
            if (canHunt && (HuntAcquireRadius <= StrikeRadius || HuntAcquireRadius <= 0f))
                throw new ArgumentException(
                    "Hunt acquire must sit outside the strike so the chase has an approach band.",
                    nameof(huntAcquireRadius));
            if (canStalk && StalkRadius <= 0f)
                throw new ArgumentOutOfRangeException(nameof(stalkRadius), "A stalking species needs a stalk radius.");
            if (canAmbush)
            {
                if (StrikeRadius <= 0f)
                    throw new ArgumentOutOfRangeException(nameof(strikeRadius), "An ambush needs a strike radius.");
                if (AmbushEnterRadius <= StrikeRadius)
                    throw new ArgumentException(
                        "Ambush starts outside the lunge so the mantis can set before it strikes.",
                        nameof(ambushEnterRadius));
                if (AmbushLeashRadius <= AmbushEnterRadius)
                    throw new ArgumentException(
                        "Ambush leash must be wider than the enter radius so a jittering prey does not cancel the set.",
                        nameof(ambushLeashRadius));
            }
            if (canStalk && canAmbush && StalkRadius <= AmbushLeashRadius)
                throw new ArgumentException(
                    "Stalk reach must sit outside the ambush leash so leaving a set can still be a stalk.",
                    nameof(stalkRadius));

            MinFleeSeconds = RequireNonNegative(nameof(minFleeSeconds), minFleeSeconds);
            MinHuntSeconds = RequireNonNegative(nameof(minHuntSeconds), minHuntSeconds);
            MinStalkSeconds = RequireNonNegative(nameof(minStalkSeconds), minStalkSeconds);
            MinAmbushSeconds = RequireNonNegative(nameof(minAmbushSeconds), minAmbushSeconds);
            RetargetMargin = RequireNonNegative(nameof(retargetMargin), retargetMargin);
            PlayerHuntBias = RequireRange(nameof(playerHuntBias), playerHuntBias, 0f, 1f);
            ClosingScoreWeight = RequireRange(nameof(closingScoreWeight), closingScoreWeight, 0f, 1f);
            WanderHoldSeconds = RequirePositive(nameof(wanderHoldSeconds), wanderHoldSeconds);
            WanderUrgency = RequireRange(nameof(wanderUrgency), wanderUrgency, 0f, 1f);
            ForageUrgency = RequireRange(nameof(forageUrgency), forageUrgency, 0f, 1f);

            if (cannibalMinInstarAdvantage < 1)
                throw new ArgumentOutOfRangeException(
                    nameof(cannibalMinInstarAdvantage),
                    "Instar advantage must be at least 1 so an equal instar is not treated as weaker.");
            CannibalMinInstarAdvantage = cannibalMinInstarAdvantage;
            // Strictly below 1: two equal adults are not "clearly smaller".
            CannibalMaxSizeRatio = RequireOpenUnit(nameof(cannibalMaxSizeRatio), cannibalMaxSizeRatio);
            CannibalWeakVitalityFraction = RequireOpenUnit(
                nameof(cannibalWeakVitalityFraction), cannibalWeakVitalityFraction);
            CannibalHungerWeight = RequireRange(nameof(cannibalHungerWeight), cannibalHungerWeight, 0f, 1f);
            CannibalHungerSizeRatio = RequireRange(nameof(cannibalHungerSizeRatio), cannibalHungerSizeRatio, 0.01f, 1.5f);
            if (CannibalHungerSizeRatio < CannibalMaxSizeRatio)
                throw new ArgumentException(
                    "Hunger may look at a larger rival than the clearly-weaker cutoff, so its size ratio must sit at or above that cutoff.",
                    nameof(cannibalHungerSizeRatio));
            CannibalPreference = RequireRange(nameof(cannibalPreference), cannibalPreference, 0f, 1f);
        }

        public SpeciesId Species { get; }
        public NpcBehaviorState CalmState { get; }
        public bool CanFlee { get; }
        public bool CanHunt { get; }
        public bool CanStalk { get; }
        public bool CanAmbush { get; }
        public float FleeRadius { get; }
        public float HuntAcquireRadius { get; }
        public float StrikeRadius { get; }
        public float StalkRadius { get; }
        public float AmbushEnterRadius { get; }
        public float AmbushLeashRadius { get; }
        public float FleeEnterIntensity { get; }
        public float FleeExitIntensity { get; }
        public float FleeExitDistanceScale { get; }
        public float EngageExitDistanceScale { get; }
        public float MinFleeSeconds { get; }
        public float MinHuntSeconds { get; }
        public float MinStalkSeconds { get; }
        public float MinAmbushSeconds { get; }
        public float RetargetMargin { get; }
        public float PlayerHuntBias { get; }
        public float ClosingScoreWeight { get; }
        public float WanderHoldSeconds { get; }
        public float WanderUrgency { get; }
        public float ForageUrgency { get; }
        public int CannibalMinInstarAdvantage { get; }
        public float CannibalMaxSizeRatio { get; }
        public float CannibalWeakVitalityFraction { get; }
        public float CannibalHungerWeight { get; }
        public float CannibalHungerSizeRatio { get; }
        public float CannibalPreference { get; }

        public float FleeLeashRadius => FleeRadius * FleeExitDistanceScale;
        public float HuntLeashRadius => HuntAcquireRadius * EngageExitDistanceScale;
        public float StalkLeashRadius => StalkRadius * EngageExitDistanceScale;

        /// <summary>
        /// Defaults for one catalog species. Radii come from <see cref="NpcSpeciesProfile"/>
        /// and <see cref="MantisRules"/>; flags follow <see cref="SpeciesRole"/> and <see cref="FoodChain"/>.
        /// </summary>
        public static NpcSpeciesDecisionTuning CreateDefault(SpeciesId species)
        {
            NpcSpeciesProfile profile = NpcSpeciesProfile.Get(species);
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            if (definition == null)
                throw new ArgumentOutOfRangeException(nameof(species), "Unknown species.");

            bool flees = profile.IsThreatAware;
            bool hunts = false;
            bool stalks = false;
            bool ambushes = false;
            NpcBehaviorState calm = NpcBehaviorState.Wander;
            float strike = 0f;
            float acquire = 0f;
            float stalk = 0f;
            float ambushEnter = 0f;
            float ambushLeash = 0f;

            switch (definition.Role)
            {
                case SpeciesRole.PassiveForager:
                    calm = NpcBehaviorState.Forage;
                    break;
                case SpeciesRole.AerialPredator:
                    hunts = profile.HuntsPlayerBugs;
                    if (hunts)
                    {
                        strike = profile.AggroRadius;
                        acquire = PredationRules.DefaultAwarenessRadius;
                        if (acquire <= strike)
                            acquire = strike + PredationRules.DefaultAwarenessRadius;
                    }
                    break;
                case SpeciesRole.AmbushPredator:
                    stalks = profile.HuntsPlayerBugs;
                    ambushes = profile.HuntsPlayerBugs;
                    if (ambushes)
                    {
                        strike = profile.AggroRadius;
                        ambushEnter = strike * DefaultAmbushEnterScale;
                        ambushLeash = strike * DefaultAmbushLeashScale;
                        stalk = PredationRules.DefaultAwarenessRadius;
                        if (stalk <= ambushLeash)
                            stalk = ambushLeash + strike;
                    }
                    break;
                default:
                    throw new InvalidOperationException("No NPC decision defaults for " + definition.Role + ".");
            }

            return new NpcSpeciesDecisionTuning(
                species,
                calm,
                flees,
                hunts,
                stalks,
                ambushes,
                flees ? profile.FleeRadius : 0f,
                acquire,
                strike,
                stalk,
                ambushEnter,
                ambushLeash);
        }

        private static float RequireFinite(string name, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, "Value must be finite.");
            return value;
        }

        private static float RequireNonNegative(string name, float value)
        {
            value = RequireFinite(name, value);
            if (value < 0f)
                throw new ArgumentOutOfRangeException(name, "Value cannot be negative.");
            return value;
        }

        private static float RequirePositive(string name, float value)
        {
            value = RequireFinite(name, value);
            if (value <= 0f)
                throw new ArgumentOutOfRangeException(name, "Value must be positive.");
            return value;
        }

        private static float RequireRange(string name, float value, float min, float max)
        {
            value = RequireFinite(name, value);
            if (value < min || value > max)
                throw new ArgumentOutOfRangeException(name, "Value must be between " + min + " and " + max + ".");
            return value;
        }

        private static float RequireOpenUnit(string name, float value)
        {
            value = RequireFinite(name, value);
            if (!(value > 0f) || !(value < 1f))
                throw new ArgumentOutOfRangeException(name, "Value must sit strictly between 0 and 1.");
            return value;
        }
    }
}
