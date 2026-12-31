using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Every number the territorial / food-chain brain reads. Immutable and validated on construction, so a brain
    /// never has to guard against a bad radius mid-tick. <see cref="NpcAiProfile"/> is the Inspector-facing source.
    /// </summary>
    public sealed class NpcAiTuning
    {
        public NpcAiTuning(
            NpcBugKind kind,
            bool isTerritorial,
            bool chasesOtherKinds,
            bool isAmbusher,
            float territoryRadius,
            float leashRadius,
            float evictMargin,
            int patrolPointCount,
            float patrolRadiusFraction,
            float arriveRadius,
            float idleMinSeconds,
            float idleMaxSeconds,
            float huntHungerThreshold,
            float huntRadiusSated,
            float huntRadiusStarving,
            float giveUpDistanceSated,
            float giveUpDistanceStarving,
            float starvingLeashBonus,
            float ambushRadius,
            float strikeRadius,
            float fleeRadius,
            float fleeSafeRadius,
            float minFleeSeconds,
            float patrolUrgency,
            float returnUrgency,
            float evictUrgency,
            float huntUrgencySated,
            float huntUrgencyStarving,
            float fleeUrgencyMin)
        {
            if ((int)kind < 0 || (int)kind >= NpcFoodWeb.KindCount)
                throw new ArgumentOutOfRangeException(nameof(kind), "Unknown bug kind.");

            Kind = kind;
            IsTerritorial = isTerritorial;
            ChasesOtherKinds = chasesOtherKinds;
            IsAmbusher = isAmbusher;
            TerritoryRadius = Positive(territoryRadius, nameof(territoryRadius));
            LeashRadius = Positive(leashRadius, nameof(leashRadius));
            if (leashRadius < territoryRadius)
                throw new ArgumentException("Leash radius cannot be smaller than the territory radius.", nameof(leashRadius));
            EvictMargin = NonNegative(evictMargin, nameof(evictMargin));
            if (patrolPointCount < 0)
                throw new ArgumentOutOfRangeException(nameof(patrolPointCount), "Patrol point count cannot be negative.");
            PatrolPointCount = patrolPointCount;
            PatrolRadiusFraction = Unit(patrolRadiusFraction, nameof(patrolRadiusFraction));
            ArriveRadius = Positive(arriveRadius, nameof(arriveRadius));
            IdleMinSeconds = NonNegative(idleMinSeconds, nameof(idleMinSeconds));
            IdleMaxSeconds = NonNegative(idleMaxSeconds, nameof(idleMaxSeconds));
            if (idleMaxSeconds < idleMinSeconds)
                throw new ArgumentException("Idle maximum cannot be shorter than the minimum.", nameof(idleMaxSeconds));
            HuntHungerThreshold = Unit(huntHungerThreshold, nameof(huntHungerThreshold));
            HuntRadiusSated = NonNegative(huntRadiusSated, nameof(huntRadiusSated));
            HuntRadiusStarving = NonNegative(huntRadiusStarving, nameof(huntRadiusStarving));
            if (huntRadiusStarving < huntRadiusSated)
                throw new ArgumentException("A starving hunter cannot sense less than a sated one.", nameof(huntRadiusStarving));
            GiveUpDistanceSated = NonNegative(giveUpDistanceSated, nameof(giveUpDistanceSated));
            GiveUpDistanceStarving = NonNegative(giveUpDistanceStarving, nameof(giveUpDistanceStarving));
            // Giving up inside the acquire radius would drop prey the same tick it was taken.
            if (giveUpDistanceSated < huntRadiusSated || giveUpDistanceStarving < huntRadiusStarving)
                throw new ArgumentException("Give-up distance cannot be smaller than the hunt radius.", nameof(giveUpDistanceSated));
            StarvingLeashBonus = NonNegative(starvingLeashBonus, nameof(starvingLeashBonus));
            AmbushRadius = NonNegative(ambushRadius, nameof(ambushRadius));
            if (isAmbusher && ambushRadius <= 0f)
                throw new ArgumentException("An ambusher needs a positive ambush radius.", nameof(ambushRadius));
            StrikeRadius = NonNegative(strikeRadius, nameof(strikeRadius));
            FleeRadius = NonNegative(fleeRadius, nameof(fleeRadius));
            FleeSafeRadius = NonNegative(fleeSafeRadius, nameof(fleeSafeRadius));
            if (fleeSafeRadius < fleeRadius)
                throw new ArgumentException("Flee safe radius cannot be smaller than the flee radius.", nameof(fleeSafeRadius));
            MinFleeSeconds = NonNegative(minFleeSeconds, nameof(minFleeSeconds));
            PatrolUrgency = Unit(patrolUrgency, nameof(patrolUrgency));
            ReturnUrgency = Unit(returnUrgency, nameof(returnUrgency));
            EvictUrgency = Unit(evictUrgency, nameof(evictUrgency));
            HuntUrgencySated = Unit(huntUrgencySated, nameof(huntUrgencySated));
            HuntUrgencyStarving = Unit(huntUrgencyStarving, nameof(huntUrgencyStarving));
            FleeUrgencyMin = Unit(fleeUrgencyMin, nameof(fleeUrgencyMin));
            HasPrey = NpcFoodWeb.HasPrey(kind);
        }

        public NpcBugKind Kind { get; }
        public bool IsTerritorial { get; }
        /// <summary>A territorial bug also evicts non-threat bugs of other kinds that are not its prey. Same-kind rivals are always intruders.</summary>
        public bool ChasesOtherKinds { get; }
        public bool IsAmbusher { get; }
        public float TerritoryRadius { get; }
        /// <summary>Distance from home past which hunts and evictions are dropped.</summary>
        public float LeashRadius { get; }
        /// <summary>An intruder counts as gone once it is beyond TerritoryRadius + EvictMargin from home.</summary>
        public float EvictMargin { get; }
        /// <summary>0 means no patrol; ambushers use 0.</summary>
        public int PatrolPointCount { get; }
        public float PatrolRadiusFraction { get; }
        public float ArriveRadius { get; }
        public float IdleMinSeconds { get; }
        public float IdleMaxSeconds { get; }
        public float HuntHungerThreshold { get; }
        public float HuntRadiusSated { get; }
        public float HuntRadiusStarving { get; }
        public float GiveUpDistanceSated { get; }
        public float GiveUpDistanceStarving { get; }
        /// <summary>Effective prey leash is LeashRadius * (1 + bonus * aggression). Evictions use the plain leash.</summary>
        public float StarvingLeashBonus { get; }
        /// <summary>
        /// Ambusher only: inside this it freezes and waits for its lunge. Prey out to the hunt radius beyond it is stalked
        /// at hunt urgency.
        /// </summary>
        public float AmbushRadius { get; }
        public float StrikeRadius { get; }
        public float FleeRadius { get; }
        public float FleeSafeRadius { get; }
        public float MinFleeSeconds { get; }
        public float PatrolUrgency { get; }
        public float ReturnUrgency { get; }
        public float EvictUrgency { get; }
        public float HuntUrgencySated { get; }
        public float HuntUrgencyStarving { get; }
        /// <summary>Flee urgency at FleeSafeRadius; it rises to 1 at contact.</summary>
        public float FleeUrgencyMin { get; }
        /// <summary>True when the food web gives this kind anything to hunt.</summary>
        public bool HasPrey { get; }

        /// <summary>
        /// 0 below the hunger threshold, then 0..1 up to starving. Aggression scales the hunt radius,
        /// urgency and prey leash, so a starving bug is bolder than one that is merely peckish.
        /// </summary>
        public float Aggression(float hunger)
        {
            if (float.IsNaN(hunger) || hunger < HuntHungerThreshold) return 0f;
            float span = 1f - HuntHungerThreshold;
            // A threshold of 1 leaves no span: only full starvation hunts, and it does so at full aggression.
            if (span <= 0f) return 1f;
            return NpcAiMath.Clamp01((hunger - HuntHungerThreshold) / span);
        }

        /// <summary>How far from home a hunt may go, in metres: the leash, longer the hungrier it is.</summary>
        public float HuntLeash(float hunger) => LeashRadius * (1f + StarvingLeashBonus * Aggression(hunger));

        public bool WantsToHunt(float hunger)
        {
            return HasPrey && !float.IsNaN(hunger) && hunger >= HuntHungerThreshold;
        }

        public static NpcAiTuning CreateDefault(NpcBugKind kind)
        {
            switch (kind)
            {
                case NpcBugKind.Dragonfly:
                    return new NpcAiTuning(
                        kind, isTerritorial: true, chasesOtherKinds: false, isAmbusher: false,
                        territoryRadius: 12f, leashRadius: 20f, evictMargin: 3f,
                        patrolPointCount: 4, patrolRadiusFraction: 0.6f, arriveRadius: 1f,
                        idleMinSeconds: 1f, idleMaxSeconds: 3f,
                        huntHungerThreshold: 0.3f, huntRadiusSated: 6f, huntRadiusStarving: 14f,
                        giveUpDistanceSated: 9f, giveUpDistanceStarving: 20f, starvingLeashBonus: 0.5f,
                        ambushRadius: 0f, strikeRadius: 2f,
                        fleeRadius: 8f, fleeSafeRadius: 12f, minFleeSeconds: 1.5f,
                        patrolUrgency: 0.5f, returnUrgency: 0.7f, evictUrgency: 0.9f,
                        huntUrgencySated: 0.6f, huntUrgencyStarving: 1f, fleeUrgencyMin: 0.6f);
                case NpcBugKind.PrayingMantis:
                    return new NpcAiTuning(
                        kind, isTerritorial: false, chasesOtherKinds: false, isAmbusher: true,
                        territoryRadius: 6f, leashRadius: 12f, evictMargin: 2f,
                        patrolPointCount: 0, patrolRadiusFraction: 0f, arriveRadius: 1f,
                        idleMinSeconds: 1f, idleMaxSeconds: 2f,
                        // Stalks from 5 m (8 m starving) at a creep, then freezes inside the 2.5 m ambush radius.
                        huntHungerThreshold: 0.2f, huntRadiusSated: 5f, huntRadiusStarving: 8f,
                        giveUpDistanceSated: 7.5f, giveUpDistanceStarving: 12f, starvingLeashBonus: 0f,
                        ambushRadius: 2.5f, strikeRadius: 1.5f,
                        fleeRadius: 0f, fleeSafeRadius: 0f, minFleeSeconds: 0f,
                        patrolUrgency: 0f, returnUrgency: 0.6f, evictUrgency: 0f,
                        huntUrgencySated: 0.1f, huntUrgencyStarving: 0.2f, fleeUrgencyMin: 0f);
                case NpcBugKind.Moth:
                    return CreateGrazer(kind, territoryRadius: 10f, leashRadius: 16f, fleeRadius: 6f, fleeSafeRadius: 10f);
                default:
                    return CreateGrazer(kind, territoryRadius: 8f, leashRadius: 14f, fleeRadius: 5f, fleeSafeRadius: 8f);
            }
        }

        // Moth and fly share one shape: wander a loose ring, run from anything that hunts them, hunt nothing.
        private static NpcAiTuning CreateGrazer(NpcBugKind kind, float territoryRadius, float leashRadius, float fleeRadius, float fleeSafeRadius)
        {
            return new NpcAiTuning(
                kind, isTerritorial: false, chasesOtherKinds: false, isAmbusher: false,
                territoryRadius: territoryRadius, leashRadius: leashRadius, evictMargin: 2f,
                patrolPointCount: 3, patrolRadiusFraction: 0.8f, arriveRadius: 1f,
                idleMinSeconds: 0.5f, idleMaxSeconds: 2f,
                huntHungerThreshold: 0.5f, huntRadiusSated: 0f, huntRadiusStarving: 0f,
                giveUpDistanceSated: 0f, giveUpDistanceStarving: 0f, starvingLeashBonus: 0f,
                ambushRadius: 0f, strikeRadius: 0f,
                fleeRadius: fleeRadius, fleeSafeRadius: fleeSafeRadius, minFleeSeconds: 1.5f,
                patrolUrgency: 0.4f, returnUrgency: 0.6f, evictUrgency: 0f,
                huntUrgencySated: 0f, huntUrgencyStarving: 0f, fleeUrgencyMin: 0.5f);
        }

        private static float NonNegative(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                throw new ArgumentOutOfRangeException(name, value, "Must be a finite value of at least 0.");
            return value;
        }

        private static float Positive(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
                throw new ArgumentOutOfRangeException(name, value, "Must be a finite value above 0.");
            return value;
        }

        private static float Unit(float value, string name)
        {
            if (float.IsNaN(value) || value < 0f || value > 1f)
                throw new ArgumentOutOfRangeException(name, value, "Must be between 0 and 1.");
            return value;
        }
    }
}
