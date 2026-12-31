using DragonflyHunter.Core;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>Builders for the territorial NPC AI tests. The default tuning is a round-number dragonfly, not the shipped one.</summary>
    internal static class NpcAiFixtures
    {
        /// <summary>Returns the scripted values in order, then repeats the last one forever.</summary>
        public sealed class ScriptedRandom : INpcRandom
        {
            private readonly float[] values;
            private int next;

            public ScriptedRandom(params float[] values)
            {
                this.values = values;
            }

            public int Draws => next;

            public float NextUnitFloat()
            {
                int index = next < values.Length ? next : values.Length - 1;
                next++;
                return values[index];
            }
        }

        public static NpcAiSelf Self(
            NpcBugKind kind = NpcBugKind.Dragonfly,
            int id = 1,
            float x = 0f,
            float z = 0f,
            float hunger = 0f,
            bool isAlive = true,
            bool isAmbushReady = false,
            int lineageId = 0)
        {
            return new NpcAiSelf(id, lineageId, kind, new NpcPlanePoint(x, z), isAlive, hunger, isAmbushReady);
        }

        public static NpcAiContact Contact(
            int id,
            NpcBugKind kind,
            float x,
            float z,
            bool isPlayer = false,
            bool isAlive = true,
            int lineageId = 0)
        {
            return new NpcAiContact(id, lineageId, kind, new NpcPlanePoint(x, z), isPlayer, isAlive);
        }

        /// <summary>A contact with the sensing and combat fields the driver fills.</summary>
        public static NpcAiContact Seen(
            int id,
            NpcBugKind kind,
            float x,
            float z,
            float visibility = 1f,
            float closingSpeed = 0f,
            NpcAiCombat combat = default,
            int lineageId = 0,
            float approachSpeed = 0f,
            bool isStill = false)
        {
            return new NpcAiContact(id, lineageId, kind, new NpcPlanePoint(x, z), false, true, visibility, closingSpeed, combat, approachSpeed, isStill);
        }

        /// <summary>An adult dragonfly combat profile: instar 0 unless given, full adult vitality (100), out of spawn protection.</summary>
        public static NpcAiCombat Adult(int instar = 0, float vitality = SpeciesCombatTuning.DragonflyAdultVitality, float protection = 0f)
        {
            return new NpcAiCombat(LifeStageId.Adult, instar, vitality, protection);
        }

        public static NpcAiSelf Fighter(
            NpcAiCombat combat,
            NpcBugKind kind = NpcBugKind.Dragonfly,
            int id = 1,
            float x = 0f,
            float z = 0f,
            float hunger = 0f,
            int lineageId = 0)
        {
            return new NpcAiSelf(id, lineageId, kind, new NpcPlanePoint(x, z), true, hunger, false, combat);
        }

        /// <summary>
        /// Round numbers: territory 10, leash 20, evict margin 4, 2 patrol points on a ring of 5, hunt threshold 0.5,
        /// hunt radius 4 sated to 12 starving, strike 2, flee 5 and safe 8 with a 2 s minimum.
        /// </summary>
        public static NpcAiTuning Tuning(
            NpcBugKind kind = NpcBugKind.Dragonfly,
            bool isTerritorial = true,
            bool chasesOtherKinds = false,
            bool isAmbusher = false,
            float territoryRadius = 10f,
            float leashRadius = 20f,
            float evictMargin = 4f,
            int patrolPointCount = 2,
            float patrolRadiusFraction = 0.5f,
            float arriveRadius = 1f,
            float idleMinSeconds = 1f,
            float idleMaxSeconds = 3f,
            float huntHungerThreshold = 0.5f,
            float huntRadiusSated = 4f,
            float huntRadiusStarving = 12f,
            float giveUpDistanceSated = 6f,
            float giveUpDistanceStarving = 20f,
            float starvingLeashBonus = 0.5f,
            float ambushRadius = 0f,
            float strikeRadius = 2f,
            float fleeRadius = 5f,
            float fleeSafeRadius = 8f,
            float minFleeSeconds = 2f,
            float patrolUrgency = 0.5f,
            float returnUrgency = 0.7f,
            float evictUrgency = 0.9f,
            float huntUrgencySated = 0.6f,
            float huntUrgencyStarving = 1f,
            float fleeUrgencyMin = 0.5f)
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
        /// Scripted brain: the first draw is the patrol phase (0 puts point 0 at +X of home), every later draw is the idle roll.
        /// An idle roll of 0.5 with the default tuning lasts 1 + 0.5 * (3 - 1) = 2 s.
        /// </summary>
        public static NpcAiBrain Brain(NpcAiTuning tuning, float homeX = 0f, float homeZ = 0f, float phase = 0f, float idleRoll = 0.5f)
        {
            return new NpcAiBrain(tuning, new NpcPlanePoint(homeX, homeZ), new ScriptedRandom(phase, idleRoll));
        }

        public static NpcAiBrain Brain(NpcBugKind kind, NpcPlanePoint home, int seed)
        {
            return new NpcAiBrain(NpcAiTuning.CreateDefault(kind), home, seed);
        }

        public static NpcAiDecision Tick(NpcAiBrain brain, NpcAiSelf self, float deltaTime, params NpcAiContact[] contacts)
        {
            return brain.Tick(deltaTime, self, contacts);
        }

        public static void AssertSameDecision(NpcAiDecision expected, NpcAiDecision actual)
        {
            NUnit.Framework.Assert.AreEqual(expected.State, actual.State);
            NUnit.Framework.Assert.AreEqual(expected.HasTarget, actual.HasTarget);
            NUnit.Framework.Assert.AreEqual(expected.TargetId, actual.TargetId);
            NUnit.Framework.Assert.AreEqual(expected.TargetReason, actual.TargetReason);
            NUnit.Framework.Assert.AreEqual(expected.Direction.X, actual.Direction.X);
            NUnit.Framework.Assert.AreEqual(expected.Direction.Z, actual.Direction.Z);
            NUnit.Framework.Assert.AreEqual(expected.Urgency, actual.Urgency);
            NUnit.Framework.Assert.AreEqual(expected.WantsStrike, actual.WantsStrike);
        }
    }
}
