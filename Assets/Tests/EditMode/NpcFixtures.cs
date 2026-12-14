using System;
using DragonflyHunter.Core;

namespace DragonflyHunter.Tests.EditMode
{
    internal static class NpcFixtures
    {
        public static NpcSelfState Self(
            SpeciesId species,
            int id = 1,
            int lineageId = 0,
            bool isAlive = true,
            bool isLungeReady = false,
            bool hasForageBearing = false,
            float forageX = 0f,
            float forageY = 0f,
            float forageZ = 0f,
            LifeStageId stage = LifeStageId.Larva,
            int instar = 0,
            float spawnProtectionRemaining = 0f,
            float foodFraction = float.NaN)
        {
            return new NpcSelfState(
                id,
                lineageId,
                species,
                isAlive,
                isLungeReady,
                hasForageBearing,
                forageX,
                forageY,
                forageZ,
                stage,
                instar,
                spawnProtectionRemaining,
                foodFraction);
        }

        public static NearbyBugSnapshot Bug(
            int id,
            SpeciesId species,
            float distance,
            float closingSpeed = 0f,
            bool isPlayer = false,
            bool isAlive = true,
            int lineageId = 0,
            bool ambushReady = false,
            float directionX = 1f,
            float directionY = 0f,
            float directionZ = 0f,
            LifeStageId stage = LifeStageId.Larva,
            int instar = 0,
            float vitality = float.NaN,
            float spawnProtectionRemaining = 0f)
        {
            return new NearbyBugSnapshot(
                id,
                lineageId,
                species,
                distance,
                closingSpeed,
                isPlayer,
                isAlive,
                ambushReady,
                directionX,
                directionY,
                directionZ,
                stage,
                instar,
                vitality,
                spawnProtectionRemaining);
        }

        public static NpcBrain Brain(SpeciesId species, INpcRandom random = null, int seed = 1)
        {
            return new NpcBrain(species, NpcDecisionConfig.CreateDefault(), random ?? new SeededNpcRandom(seed));
        }

        public static NpcBrain Brain(
            NpcSpeciesDecisionTuning tuning,
            INpcRandom random = null,
            int seed = 1,
            PvpCombatConfig combat = null)
        {
            return new NpcBrain(tuning, random ?? new SeededNpcRandom(seed), combat);
        }

        public static NpcDecision Tick(NpcBrain brain, NpcSelfState self, float deltaTime, params NearbyBugSnapshot[] nearby)
        {
            if (nearby == null) nearby = Array.Empty<NearbyBugSnapshot>();
            return brain.Tick(deltaTime, self, nearby);
        }

        public static NpcDecision Tick(
            NpcBrain brain,
            NpcSelfState self,
            float deltaTime,
            float rivalRoll,
            params NearbyBugSnapshot[] nearby)
        {
            if (nearby == null) nearby = Array.Empty<NearbyBugSnapshot>();
            return brain.Tick(deltaTime, self, nearby, rivalRoll);
        }

        public static NpcSpeciesDecisionTuning Copy(
            NpcSpeciesDecisionTuning source,
            float minFleeSeconds = float.NaN,
            float minHuntSeconds = float.NaN,
            float minStalkSeconds = float.NaN,
            float minAmbushSeconds = float.NaN,
            float playerHuntBias = float.NaN,
            float retargetMargin = float.NaN,
            bool? canFlee = null,
            bool? canHunt = null)
        {
            return new NpcSpeciesDecisionTuning(
                source.Species,
                source.CalmState,
                canFlee ?? source.CanFlee,
                canHunt ?? source.CanHunt,
                source.CanStalk,
                source.CanAmbush,
                source.FleeRadius,
                source.HuntAcquireRadius,
                source.StrikeRadius,
                source.StalkRadius,
                source.AmbushEnterRadius,
                source.AmbushLeashRadius,
                source.FleeEnterIntensity,
                source.FleeExitIntensity,
                source.FleeExitDistanceScale,
                source.EngageExitDistanceScale,
                Pick(minFleeSeconds, source.MinFleeSeconds),
                Pick(minHuntSeconds, source.MinHuntSeconds),
                Pick(minStalkSeconds, source.MinStalkSeconds),
                Pick(minAmbushSeconds, source.MinAmbushSeconds),
                Pick(retargetMargin, source.RetargetMargin),
                Pick(playerHuntBias, source.PlayerHuntBias),
                source.ClosingScoreWeight,
                source.WanderHoldSeconds,
                source.WanderUrgency,
                source.ForageUrgency);
        }

        public static void AssertUnit(NpcDirection direction)
        {
            float sqr = direction.X * direction.X + direction.Y * direction.Y + direction.Z * direction.Z;
            NUnit.Framework.Assert.AreEqual(1f, sqr, 1e-5f);
        }

        private static float Pick(float overrideValue, float fallback)
        {
            return float.IsNaN(overrideValue) ? fallback : overrideValue;
        }
    }
}
