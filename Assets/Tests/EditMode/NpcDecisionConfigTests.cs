using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class NpcDecisionConfigTests
    {
        [Test]
        public void DefaultsFollowProfileRoleAndFoodChain()
        {
            NpcDecisionConfig config = NpcDecisionConfig.CreateDefault();

            for (int i = 0; i < SpeciesCatalog.Count; i++)
            {
                SpeciesId species = (SpeciesId)i;
                NpcSpeciesDecisionTuning tuning = config.TuningFor(species);
                NpcSpeciesProfile profile = NpcSpeciesProfile.Get(species);
                SpeciesDefinition definition = SpeciesCatalog.Get(species);

                Assert.AreEqual(species, tuning.Species);
                Assert.AreEqual(profile.IsThreatAware, tuning.CanFlee);
                Assert.Greater(tuning.FleeExitDistanceScale, 1f);
                Assert.Greater(tuning.EngageExitDistanceScale, 1f);
                Assert.Less(tuning.FleeExitIntensity, tuning.FleeEnterIntensity);

                if (tuning.CanFlee)
                    Assert.AreEqual(profile.FleeRadius, tuning.FleeRadius);

                if (definition.Role == SpeciesRole.PassiveForager)
                {
                    Assert.AreEqual(NpcBehaviorState.Forage, tuning.CalmState);
                    Assert.IsFalse(tuning.CanHunt);
                    Assert.IsFalse(tuning.CanStalk);
                    Assert.IsFalse(tuning.CanAmbush);
                }
                else if (definition.Role == SpeciesRole.AerialPredator)
                {
                    Assert.AreEqual(NpcBehaviorState.Wander, tuning.CalmState);
                    Assert.AreEqual(profile.HuntsPlayerBugs, tuning.CanHunt);
                    Assert.IsFalse(tuning.CanAmbush);
                    Assert.IsFalse(tuning.CanStalk);
                    Assert.AreEqual(profile.AggroRadius, tuning.StrikeRadius);
                    float acquire = PredationRules.DefaultAwarenessRadius;
                    if (acquire <= profile.AggroRadius)
                        acquire = profile.AggroRadius + PredationRules.DefaultAwarenessRadius;
                    Assert.AreEqual(acquire, tuning.HuntAcquireRadius);
                    Assert.Greater(tuning.HuntAcquireRadius, tuning.StrikeRadius);
                }
                else if (definition.Role == SpeciesRole.AmbushPredator)
                {
                    Assert.AreEqual(NpcBehaviorState.Wander, tuning.CalmState);
                    Assert.IsFalse(tuning.CanHunt);
                    Assert.AreEqual(profile.HuntsPlayerBugs, tuning.CanAmbush);
                    Assert.AreEqual(profile.HuntsPlayerBugs, tuning.CanStalk);
                    Assert.AreEqual(profile.AggroRadius, tuning.StrikeRadius);
                    Assert.AreEqual(MantisRules.LungeRange, tuning.StrikeRadius);
                    Assert.AreEqual(
                        MantisRules.LungeRange * NpcSpeciesDecisionTuning.DefaultAmbushEnterScale,
                        tuning.AmbushEnterRadius,
                        0.0001f);
                    Assert.AreEqual(
                        MantisRules.LungeRange * NpcSpeciesDecisionTuning.DefaultAmbushLeashScale,
                        tuning.AmbushLeashRadius,
                        0.0001f);
                    Assert.Greater(tuning.AmbushEnterRadius, tuning.StrikeRadius);
                    Assert.Greater(tuning.AmbushLeashRadius, tuning.AmbushEnterRadius);
                    Assert.Greater(tuning.StalkRadius, tuning.AmbushLeashRadius);
                }
            }
        }

        [Test]
        public void ConfigCopiesTheCallerArray()
        {
            NpcSpeciesDecisionTuning[] tunings = AllDefaults();
            NpcDecisionConfig config = new NpcDecisionConfig(tunings);

            tunings[(int)SpeciesId.Dragonfly] = tunings[(int)SpeciesId.Moth];

            Assert.AreEqual(SpeciesId.Dragonfly, config.TuningFor(SpeciesId.Dragonfly).Species);
            Assert.AreEqual(NpcBehaviorState.Wander, config.TuningFor(SpeciesId.Dragonfly).CalmState);
        }

        [Test]
        public void RejectsNullWrongLengthNullSlotAndMismatchedSpecies()
        {
            Assert.Throws<ArgumentNullException>(() => new NpcDecisionConfig(null));

            Assert.Throws<ArgumentException>(() => new NpcDecisionConfig(new NpcSpeciesDecisionTuning[1]));

            NpcSpeciesDecisionTuning[] missing = AllDefaults();
            missing[(int)SpeciesId.Moth] = null;
            Assert.Throws<ArgumentException>(() => new NpcDecisionConfig(missing));

            NpcSpeciesDecisionTuning[] swapped = AllDefaults();
            swapped[(int)SpeciesId.Moth] = NpcSpeciesDecisionTuning.CreateDefault(SpeciesId.Dragonfly);
            Assert.Throws<ArgumentException>(() => new NpcDecisionConfig(swapped));
        }

        [Test]
        public void RejectsUnknownSpeciesAndEngagedCalmState()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                NpcSpeciesDecisionTuning.CreateDefault((SpeciesId)40));

            NpcSpeciesDecisionTuning dragonfly = NpcSpeciesDecisionTuning.CreateDefault(SpeciesId.Dragonfly);
            Assert.Throws<ArgumentException>(() => new NpcSpeciesDecisionTuning(
                SpeciesId.Dragonfly,
                NpcBehaviorState.Flee,
                dragonfly.CanFlee,
                dragonfly.CanHunt,
                dragonfly.CanStalk,
                dragonfly.CanAmbush,
                dragonfly.FleeRadius,
                dragonfly.HuntAcquireRadius,
                dragonfly.StrikeRadius,
                dragonfly.StalkRadius,
                dragonfly.AmbushEnterRadius,
                dragonfly.AmbushLeashRadius));
        }

        [Test]
        public void RejectsBandsThatWouldFlicker()
        {
            NpcSpeciesDecisionTuning dragonfly = NpcSpeciesDecisionTuning.CreateDefault(SpeciesId.Dragonfly);
            Assert.Throws<ArgumentException>(() => CopyNumbers(
                dragonfly,
                fleeExitIntensity: dragonfly.FleeEnterIntensity));
            Assert.Throws<ArgumentOutOfRangeException>(() => CopyNumbers(
                dragonfly,
                fleeExitDistanceScale: 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => CopyNumbers(
                dragonfly,
                engageExitDistanceScale: 0.5f));
            Assert.Throws<ArgumentException>(() => CopyNumbers(
                dragonfly,
                huntAcquireRadius: dragonfly.StrikeRadius));
        }

        [Test]
        public void RejectsAmbushAndStalkRadiiThatHaveNoHysteresis()
        {
            NpcSpeciesDecisionTuning mantis = NpcSpeciesDecisionTuning.CreateDefault(SpeciesId.PrayingMantis);
            Assert.Throws<ArgumentException>(() => CopyNumbers(
                mantis,
                ambushEnterRadius: mantis.StrikeRadius));
            Assert.Throws<ArgumentException>(() => CopyNumbers(
                mantis,
                ambushLeashRadius: mantis.AmbushEnterRadius));
            Assert.Throws<ArgumentException>(() => CopyNumbers(
                mantis,
                stalkRadius: mantis.AmbushLeashRadius));
        }

        [Test]
        public void RejectsNonFiniteOrNegativeDurationsAndAFleeWithoutRadius()
        {
            NpcSpeciesDecisionTuning dragonfly = NpcSpeciesDecisionTuning.CreateDefault(SpeciesId.Dragonfly);
            Assert.Throws<ArgumentOutOfRangeException>(() => new NpcSpeciesDecisionTuning(
                dragonfly.Species,
                dragonfly.CalmState,
                dragonfly.CanFlee,
                dragonfly.CanHunt,
                dragonfly.CanStalk,
                dragonfly.CanAmbush,
                float.NaN,
                dragonfly.HuntAcquireRadius,
                dragonfly.StrikeRadius,
                dragonfly.StalkRadius,
                dragonfly.AmbushEnterRadius,
                dragonfly.AmbushLeashRadius));
            Assert.Throws<ArgumentOutOfRangeException>(() => CopyNumbers(dragonfly, minFleeSeconds: -0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => CopyNumbers(dragonfly, wanderHoldSeconds: 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => CopyNumbers(dragonfly, fleeRadius: 0f));
            Assert.Throws<ArgumentNullException>(() =>
                new NpcBrain(SpeciesId.Dragonfly, NpcDecisionConfig.CreateDefault(), null));
            Assert.Throws<ArgumentNullException>(() =>
                new NpcBrain(SpeciesId.Dragonfly, (NpcDecisionConfig)null, new SeededNpcRandom(1)));
            Assert.Throws<ArgumentNullException>(() =>
                new NpcBrain((NpcSpeciesDecisionTuning)null, new SeededNpcRandom(1)));
        }

        private static NpcSpeciesDecisionTuning[] AllDefaults()
        {
            NpcSpeciesDecisionTuning[] tunings = new NpcSpeciesDecisionTuning[SpeciesCatalog.Count];
            for (int i = 0; i < tunings.Length; i++)
                tunings[i] = NpcSpeciesDecisionTuning.CreateDefault((SpeciesId)i);
            return tunings;
        }

        private static NpcSpeciesDecisionTuning CopyNumbers(
            NpcSpeciesDecisionTuning source,
            float fleeRadius = float.NaN,
            float huntAcquireRadius = float.NaN,
            float stalkRadius = float.NaN,
            float ambushEnterRadius = float.NaN,
            float ambushLeashRadius = float.NaN,
            float fleeExitIntensity = float.NaN,
            float fleeExitDistanceScale = float.NaN,
            float engageExitDistanceScale = float.NaN,
            float minFleeSeconds = float.NaN,
            float wanderHoldSeconds = float.NaN)
        {
            return new NpcSpeciesDecisionTuning(
                source.Species,
                source.CalmState,
                source.CanFlee,
                source.CanHunt,
                source.CanStalk,
                source.CanAmbush,
                float.IsNaN(fleeRadius) ? source.FleeRadius : fleeRadius,
                float.IsNaN(huntAcquireRadius) ? source.HuntAcquireRadius : huntAcquireRadius,
                source.StrikeRadius,
                float.IsNaN(stalkRadius) ? source.StalkRadius : stalkRadius,
                float.IsNaN(ambushEnterRadius) ? source.AmbushEnterRadius : ambushEnterRadius,
                float.IsNaN(ambushLeashRadius) ? source.AmbushLeashRadius : ambushLeashRadius,
                source.FleeEnterIntensity,
                float.IsNaN(fleeExitIntensity) ? source.FleeExitIntensity : fleeExitIntensity,
                float.IsNaN(fleeExitDistanceScale) ? source.FleeExitDistanceScale : fleeExitDistanceScale,
                float.IsNaN(engageExitDistanceScale) ? source.EngageExitDistanceScale : engageExitDistanceScale,
                float.IsNaN(minFleeSeconds) ? source.MinFleeSeconds : minFleeSeconds,
                source.MinHuntSeconds,
                source.MinStalkSeconds,
                source.MinAmbushSeconds,
                source.RetargetMargin,
                source.PlayerHuntBias,
                source.ClosingScoreWeight,
                float.IsNaN(wanderHoldSeconds) ? source.WanderHoldSeconds : wanderHoldSeconds,
                source.WanderUrgency,
                source.ForageUrgency);
        }
    }
}
