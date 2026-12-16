using System;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class NpcAiTuningTests
    {
        [Test]
        public void CreateDefaultIsValidForEveryKind()
        {
            for (int i = 0; i < NpcFoodWeb.KindCount; i++)
            {
                NpcBugKind kind = (NpcBugKind)i;
                NpcAiTuning tuning = null;

                Assert.DoesNotThrow(() => tuning = NpcAiTuning.CreateDefault(kind), kind.ToString());
                Assert.AreEqual(kind, tuning.Kind);
                Assert.GreaterOrEqual(tuning.LeashRadius, tuning.TerritoryRadius);
                Assert.GreaterOrEqual(tuning.FleeSafeRadius, tuning.FleeRadius);
            }
        }

        [Test]
        public void DefaultsDescribeTheThreeRoles()
        {
            NpcAiTuning dragonfly = NpcAiTuning.CreateDefault(NpcBugKind.Dragonfly);
            Assert.IsTrue(dragonfly.IsTerritorial);
            Assert.IsFalse(dragonfly.IsAmbusher);
            Assert.AreEqual(12f, dragonfly.TerritoryRadius);
            Assert.AreEqual(20f, dragonfly.LeashRadius);
            Assert.AreEqual(4, dragonfly.PatrolPointCount);
            Assert.AreEqual(0.3f, dragonfly.HuntHungerThreshold);
            Assert.AreEqual(6f, dragonfly.HuntRadiusSated);
            Assert.AreEqual(14f, dragonfly.HuntRadiusStarving);

            NpcAiTuning mantis = NpcAiTuning.CreateDefault(NpcBugKind.PrayingMantis);
            Assert.IsFalse(mantis.IsTerritorial);
            Assert.IsTrue(mantis.IsAmbusher);
            Assert.AreEqual(0, mantis.PatrolPointCount);
            Assert.AreEqual(2.5f, mantis.AmbushRadius);
            Assert.AreEqual(1.5f, mantis.StrikeRadius);
            Assert.AreEqual(0.2f, mantis.HuntHungerThreshold);

            foreach (NpcBugKind kind in new[] { NpcBugKind.Moth, NpcBugKind.Fly })
            {
                NpcAiTuning grazer = NpcAiTuning.CreateDefault(kind);
                Assert.IsFalse(grazer.IsTerritorial);
                Assert.IsFalse(grazer.HasPrey);
                Assert.AreEqual(3, grazer.PatrolPointCount);
            }
        }

        [Test]
        public void ConstructorRejectsLeashSmallerThanTerritory()
        {
            Assert.Catch<ArgumentException>(() => NpcAiFixtures.Tuning(territoryRadius: 10f, leashRadius: 9f));
            Assert.DoesNotThrow(() => NpcAiFixtures.Tuning(territoryRadius: 10f, leashRadius: 10f));
        }

        [Test]
        public void ConstructorRejectsSafeRadiusSmallerThanFleeRadius()
        {
            Assert.Catch<ArgumentException>(() => NpcAiFixtures.Tuning(fleeRadius: 6f, fleeSafeRadius: 5f));
        }

        [Test]
        public void ConstructorRejectsIdleMaxBelowMin()
        {
            Assert.Catch<ArgumentException>(() => NpcAiFixtures.Tuning(idleMinSeconds: 3f, idleMaxSeconds: 2f));
        }

        [Test]
        public void ConstructorRejectsThresholdOutsideZeroToOne()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => NpcAiFixtures.Tuning(huntHungerThreshold: -0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => NpcAiFixtures.Tuning(huntHungerThreshold: 1.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => NpcAiFixtures.Tuning(huntHungerThreshold: float.NaN));
        }

        [Test]
        public void ConstructorRejectsOtherBadValues()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => NpcAiFixtures.Tuning(territoryRadius: 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => NpcAiFixtures.Tuning(patrolPointCount: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => NpcAiFixtures.Tuning(patrolRadiusFraction: 1.5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => NpcAiFixtures.Tuning(patrolUrgency: 2f));
            Assert.Throws<ArgumentOutOfRangeException>(() => NpcAiFixtures.Tuning(fleeRadius: float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => NpcAiFixtures.Tuning(kind: (NpcBugKind)99));
            Assert.Catch<ArgumentException>(() => NpcAiFixtures.Tuning(isAmbusher: true, ambushRadius: 0f));
            Assert.Catch<ArgumentException>(() => NpcAiFixtures.Tuning(huntRadiusSated: 5f, giveUpDistanceSated: 4f));
        }

        [Test]
        public void BrainConstructorRejectsNullsAndANonFiniteHome()
        {
            NpcAiTuning tuning = NpcAiFixtures.Tuning();
            INpcRandom random = new SeededNpcRandom(1);

            Assert.Throws<ArgumentNullException>(() => new NpcAiBrain(null, new NpcPlanePoint(0f, 0f), random));
            Assert.Throws<ArgumentNullException>(() => new NpcAiBrain(tuning, new NpcPlanePoint(0f, 0f), (INpcRandom)null));
            Assert.Catch<ArgumentException>(() => new NpcAiBrain(tuning, new NpcPlanePoint(float.NaN, 0f), random));
        }

        [Test]
        public void ProfileDefaultsRoundTripToTheDragonflyDefaults()
        {
            NpcAiProfile profile = ScriptableObject.CreateInstance<NpcAiProfile>();
            try
            {
                NpcAiTuning expected = NpcAiTuning.CreateDefault(NpcBugKind.Dragonfly);
                NpcAiTuning actual = profile.ToTuning();

                Assert.AreEqual(NpcBugKind.Dragonfly, profile.Kind);
                Assert.AreEqual(expected.Kind, actual.Kind);
                Assert.AreEqual(expected.IsTerritorial, actual.IsTerritorial);
                Assert.AreEqual(expected.IsAmbusher, actual.IsAmbusher);
                Assert.AreEqual(expected.ChasesOtherKinds, actual.ChasesOtherKinds);
                Assert.AreEqual(expected.TerritoryRadius, actual.TerritoryRadius);
                Assert.AreEqual(expected.LeashRadius, actual.LeashRadius);
                Assert.AreEqual(expected.EvictMargin, actual.EvictMargin);
                Assert.AreEqual(expected.PatrolPointCount, actual.PatrolPointCount);
                Assert.AreEqual(expected.PatrolRadiusFraction, actual.PatrolRadiusFraction);
                Assert.AreEqual(expected.ArriveRadius, actual.ArriveRadius);
                Assert.AreEqual(expected.IdleMinSeconds, actual.IdleMinSeconds);
                Assert.AreEqual(expected.IdleMaxSeconds, actual.IdleMaxSeconds);
                Assert.AreEqual(expected.HuntHungerThreshold, actual.HuntHungerThreshold);
                Assert.AreEqual(expected.HuntRadiusSated, actual.HuntRadiusSated);
                Assert.AreEqual(expected.HuntRadiusStarving, actual.HuntRadiusStarving);
                Assert.AreEqual(expected.GiveUpDistanceSated, actual.GiveUpDistanceSated);
                Assert.AreEqual(expected.GiveUpDistanceStarving, actual.GiveUpDistanceStarving);
                Assert.AreEqual(expected.StarvingLeashBonus, actual.StarvingLeashBonus);
                Assert.AreEqual(expected.AmbushRadius, actual.AmbushRadius);
                Assert.AreEqual(expected.StrikeRadius, actual.StrikeRadius);
                Assert.AreEqual(expected.FleeRadius, actual.FleeRadius);
                Assert.AreEqual(expected.FleeSafeRadius, actual.FleeSafeRadius);
                Assert.AreEqual(expected.MinFleeSeconds, actual.MinFleeSeconds);
                Assert.AreEqual(expected.PatrolUrgency, actual.PatrolUrgency);
                Assert.AreEqual(expected.ReturnUrgency, actual.ReturnUrgency);
                Assert.AreEqual(expected.EvictUrgency, actual.EvictUrgency);
                Assert.AreEqual(expected.HuntUrgencySated, actual.HuntUrgencySated);
                Assert.AreEqual(expected.HuntUrgencyStarving, actual.HuntUrgencyStarving);
                Assert.AreEqual(expected.FleeUrgencyMin, actual.FleeUrgencyMin);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void ProfileBuildsAFreshTuningEachTime()
        {
            NpcAiProfile profile = ScriptableObject.CreateInstance<NpcAiProfile>();
            try
            {
                Assert.AreNotSame(profile.ToTuning(), profile.ToTuning());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }
    }
}
