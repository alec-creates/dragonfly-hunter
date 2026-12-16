using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Inspector-facing numbers for <see cref="NpcAiBrain"/>. Data only: <see cref="ToTuning"/> copies them into an
    /// immutable <see cref="NpcAiTuning"/>, and every brain's runtime state lives in the brain, never in this asset.
    /// Defaults match <see cref="NpcAiTuning.CreateDefault"/> for a dragonfly.
    /// </summary>
    [CreateAssetMenu(fileName = "NpcAiProfile", menuName = "Dragonfly Hunter/NPC AI Profile")]
    public sealed class NpcAiProfile : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Which bug this profile drives. A brain refuses a self report of any other kind.")]
        [SerializeField] private NpcBugKind kind = NpcBugKind.Dragonfly;
        [Tooltip("Holds a territory: evicts same-kind rivals and returns when it strays out.")]
        [SerializeField] private bool isTerritorial = true;
        [Tooltip("A territorial bug also evicts non-threat bugs of other kinds that are not its prey. Same-kind rivals are always evicted.")]
        [SerializeField] private bool chasesOtherKinds;
        [Tooltip("Ambush predator: holds still and only engages prey that comes close.")]
        [SerializeField] private bool isAmbusher;

        [Header("Territory")]
        [Tooltip("Radius of the home territory, in metres.")]
        [Min(0.01f)] [SerializeField] private float territoryRadius = 12f;
        [Tooltip("Distance from home past which hunts and evictions are dropped. At least the territory radius.")]
        [Min(0.01f)] [SerializeField] private float leashRadius = 20f;
        [Tooltip("An intruder counts as gone once it is beyond territory radius plus this margin from home.")]
        [Min(0f)] [SerializeField] private float evictMargin = 3f;

        [Header("Patrol")]
        [Tooltip("Patrol points on a ring around home. 0 means no patrol (the bug idles at home).")]
        [Min(0)] [SerializeField] private int patrolPointCount = 4;
        [Tooltip("Patrol ring radius as a share of the territory radius.")]
        [Range(0f, 1f)] [SerializeField] private float patrolRadiusFraction = 0.6f;
        [Tooltip("How close counts as reaching a patrol point, in metres.")]
        [Min(0.01f)] [SerializeField] private float arriveRadius = 1f;
        [Tooltip("Shortest pause at a patrol point, in seconds.")]
        [Min(0f)] [SerializeField] private float idleMinSeconds = 1f;
        [Tooltip("Longest pause at a patrol point, in seconds.")]
        [Min(0f)] [SerializeField] private float idleMaxSeconds = 3f;

        [Header("Hunting")]
        [Tooltip("Hunger (0 full, 1 starving) below which the predator ignores prey.")]
        [Range(0f, 1f)] [SerializeField] private float huntHungerThreshold = 0.3f;
        [Tooltip("How far a just-hungry predator senses prey, in metres.")]
        [Min(0f)] [SerializeField] private float huntRadiusSated = 6f;
        [Tooltip("How far a starving predator senses prey, in metres.")]
        [Min(0f)] [SerializeField] private float huntRadiusStarving = 14f;
        [Tooltip("A just-hungry predator drops prey that gets farther than this from it.")]
        [Min(0f)] [SerializeField] private float giveUpDistanceSated = 9f;
        [Tooltip("A starving predator drops prey that gets farther than this from it.")]
        [Min(0f)] [SerializeField] private float giveUpDistanceStarving = 20f;
        [Tooltip("Extra prey leash when starving: leash * (1 + bonus * aggression).")]
        [Min(0f)] [SerializeField] private float starvingLeashBonus = 0.5f;
        [Tooltip("Ambusher only: inside this it freezes and waits for its lunge. Prey out to the hunt radius beyond it is stalked at hunt urgency.")]
        [Min(0f)] [SerializeField] private float ambushRadius;
        [Tooltip("Distance at which the brain asks the body to strike.")]
        [Min(0f)] [SerializeField] private float strikeRadius = 2f;

        [Header("Fleeing")]
        [Tooltip("A threat this close sends the bug fleeing.")]
        [Min(0f)] [SerializeField] private float fleeRadius = 8f;
        [Tooltip("Fleeing continues until every threat is beyond this distance. At least the flee radius.")]
        [Min(0f)] [SerializeField] private float fleeSafeRadius = 12f;
        [Tooltip("Shortest time to keep fleeing once started, in seconds.")]
        [Min(0f)] [SerializeField] private float minFleeSeconds = 1.5f;

        [Header("Urgency (share of top speed)")]
        [Range(0f, 1f)] [SerializeField] private float patrolUrgency = 0.5f;
        [Range(0f, 1f)] [SerializeField] private float returnUrgency = 0.7f;
        [Range(0f, 1f)] [SerializeField] private float evictUrgency = 0.9f;
        [Range(0f, 1f)] [SerializeField] private float huntUrgencySated = 0.6f;
        [Range(0f, 1f)] [SerializeField] private float huntUrgencyStarving = 1f;
        [Tooltip("Flee urgency at the safe radius; it rises to 1 at contact.")]
        [Range(0f, 1f)] [SerializeField] private float fleeUrgencyMin = 0.6f;

        public NpcBugKind Kind => kind;

        /// <summary>Builds a validated, immutable copy of the current values. Throws if the Inspector values contradict each other.</summary>
        public NpcAiTuning ToTuning()
        {
            return new NpcAiTuning(
                kind, isTerritorial, chasesOtherKinds, isAmbusher,
                territoryRadius, leashRadius, evictMargin,
                patrolPointCount, patrolRadiusFraction, arriveRadius, idleMinSeconds, idleMaxSeconds,
                huntHungerThreshold, huntRadiusSated, huntRadiusStarving,
                giveUpDistanceSated, giveUpDistanceStarving, starvingLeashBonus,
                ambushRadius, strikeRadius,
                fleeRadius, fleeSafeRadius, minFleeSeconds,
                patrolUrgency, returnUrgency, evictUrgency, huntUrgencySated, huntUrgencyStarving, fleeUrgencyMin);
        }

        /// <summary>
        /// The tuning a <paramref name="kind"/> NPC should run: the profile's when it is assigned, of that kind and valid,
        /// otherwise <see cref="NpcAiTuning.CreateDefault"/> (what <c>Load Defaults For Kind</c> writes into a new asset),
        /// so NPCs work before any profile asset exists. <paramref name="problem"/> says why a given profile was not used,
        /// and is null when it was used or none was given.
        /// </summary>
        public static NpcAiTuning Resolve(NpcAiProfile profile, NpcBugKind kind, out string problem)
        {
            problem = null;
            if (profile == null) return NpcAiTuning.CreateDefault(kind);
            if (profile.kind != kind)
            {
                problem = "NPC AI profile '" + profile.name + "' is for " + profile.kind + ", not " + kind + "; using code defaults.";
                return NpcAiTuning.CreateDefault(kind);
            }

            try
            {
                return profile.ToTuning();
            }
            catch (ArgumentException exception)
            {
                problem = "NPC AI profile '" + profile.name + "' is invalid (" + exception.Message + "); using code defaults.";
                return NpcAiTuning.CreateDefault(kind);
            }
        }

        // [Min] and [Range] cannot express rules between fields, so keep the pairs NpcAiTuning checks
        // valid here; otherwise a bad Inspector edit only surfaces as a throw from ToTuning at runtime.
        private void OnValidate()
        {
            if (leashRadius < territoryRadius) leashRadius = territoryRadius;
            if (idleMaxSeconds < idleMinSeconds) idleMaxSeconds = idleMinSeconds;
            if (huntRadiusStarving < huntRadiusSated) huntRadiusStarving = huntRadiusSated;
            if (giveUpDistanceSated < huntRadiusSated) giveUpDistanceSated = huntRadiusSated;
            if (giveUpDistanceStarving < huntRadiusStarving) giveUpDistanceStarving = huntRadiusStarving;
            if (fleeSafeRadius < fleeRadius) fleeSafeRadius = fleeRadius;
            if (isAmbusher && ambushRadius <= 0f) ambushRadius = strikeRadius > 0f ? strikeRadius : 1f;
        }

        [ContextMenu("Load Defaults For Kind")]
        private void LoadDefaultsForKind()
        {
            NpcAiTuning defaults = NpcAiTuning.CreateDefault(kind);
            isTerritorial = defaults.IsTerritorial;
            chasesOtherKinds = defaults.ChasesOtherKinds;
            isAmbusher = defaults.IsAmbusher;
            territoryRadius = defaults.TerritoryRadius;
            leashRadius = defaults.LeashRadius;
            evictMargin = defaults.EvictMargin;
            patrolPointCount = defaults.PatrolPointCount;
            patrolRadiusFraction = defaults.PatrolRadiusFraction;
            arriveRadius = defaults.ArriveRadius;
            idleMinSeconds = defaults.IdleMinSeconds;
            idleMaxSeconds = defaults.IdleMaxSeconds;
            huntHungerThreshold = defaults.HuntHungerThreshold;
            huntRadiusSated = defaults.HuntRadiusSated;
            huntRadiusStarving = defaults.HuntRadiusStarving;
            giveUpDistanceSated = defaults.GiveUpDistanceSated;
            giveUpDistanceStarving = defaults.GiveUpDistanceStarving;
            starvingLeashBonus = defaults.StarvingLeashBonus;
            ambushRadius = defaults.AmbushRadius;
            strikeRadius = defaults.StrikeRadius;
            fleeRadius = defaults.FleeRadius;
            fleeSafeRadius = defaults.FleeSafeRadius;
            minFleeSeconds = defaults.MinFleeSeconds;
            patrolUrgency = defaults.PatrolUrgency;
            returnUrgency = defaults.ReturnUrgency;
            evictUrgency = defaults.EvictUrgency;
            huntUrgencySated = defaults.HuntUrgencySated;
            huntUrgencyStarving = defaults.HuntUrgencyStarving;
            fleeUrgencyMin = defaults.FleeUrgencyMin;
        }
    }
}
