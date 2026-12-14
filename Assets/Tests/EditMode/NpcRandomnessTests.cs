using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class NpcRandomnessTests
    {
        [Test]
        public void SameSeedProducesTheSameSequenceAndADifferentSeedDiverges()
        {
            SeededNpcRandom left = new SeededNpcRandom(1);
            SeededNpcRandom right = new SeededNpcRandom(1);
            SeededNpcRandom other = new SeededNpcRandom(2);
            bool diverged = false;

            for (int i = 0; i < 32; i++)
            {
                float sample = left.NextUnitFloat();
                Assert.AreEqual(sample, right.NextUnitFloat());
                Assert.GreaterOrEqual(sample, 0f);
                Assert.Less(sample, 1f);
                if (sample != other.NextUnitFloat()) diverged = true;
            }

            Assert.IsTrue(diverged);
            float fromZero = new SeededNpcRandom(0).NextUnitFloat();
            Assert.GreaterOrEqual(fromZero, 0f);
            Assert.Less(fromZero, 1f);
            Assert.AreNotEqual(new SeededNpcRandom(1).NextUnitFloat(), fromZero);
        }

        [Test]
        public void SeedIsStableAcrossTwoGenerators()
        {
            SeededNpcRandom random = new SeededNpcRandom(1);
            // Locked so a quiet change to the mixer or the xorshift fails here, not only in a same-seed compare.
            Assert.AreEqual(0.7195801734924316f, random.NextUnitFloat(), 1e-6f);
            Assert.AreEqual(0.8272953033447266f, random.NextUnitFloat(), 1e-6f);
        }

        [Test]
        public void TwoBrainsWithTheSameSeedMatchAndAThirdDoesNot()
        {
            NpcSelfState self = NpcFixtures.Self(SpeciesId.Dragonfly);
            NpcBrain first = new NpcBrain(SpeciesId.Dragonfly, 42);
            NpcBrain second = new NpcBrain(SpeciesId.Dragonfly, 42);
            NpcBrain third = new NpcBrain(SpeciesId.Dragonfly, 43);
            bool diverged = false;

            for (int i = 0; i < 5; i++)
            {
                NpcDecision left = NpcFixtures.Tick(first, self, 0.4f);
                NpcDecision right = NpcFixtures.Tick(second, self, 0.4f);
                NpcDecision other = NpcFixtures.Tick(third, self, 0.4f);
                Assert.AreEqual(left.Direction.X, right.Direction.X, 1e-5f);
                Assert.AreEqual(left.Direction.Z, right.Direction.Z, 1e-5f);
                Assert.AreEqual(left.State, right.State);
                if (left.Direction.X != other.Direction.X || left.Direction.Z != other.Direction.Z)
                    diverged = true;
            }

            Assert.IsTrue(diverged);
        }

        [Test]
        public void ScriptedRandomLaysWanderHeadingsOnTheHorizontalPlane()
        {
            SequenceRandom random = new SequenceRandom(0f, 0.25f);
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly, random);
            NpcSelfState self = NpcFixtures.Self(SpeciesId.Dragonfly);

            NpcDecision first = NpcFixtures.Tick(brain, self, 0.1f);
            Assert.AreEqual(1f, first.Direction.X, 1e-5f);
            Assert.AreEqual(0f, first.Direction.Y, 1e-5f);
            Assert.AreEqual(0f, first.Direction.Z, 1e-5f);
            Assert.AreEqual(1, random.Calls);

            NpcDecision held = NpcFixtures.Tick(brain, self, 2.3f);
            Assert.AreEqual(1f, held.Direction.X, 1e-5f);
            Assert.AreEqual(1, random.Calls);

            NpcDecision turned = NpcFixtures.Tick(brain, self, 0.2f);
            Assert.AreEqual(0f, turned.Direction.X, 1e-4f);
            Assert.AreEqual(0f, turned.Direction.Y, 1e-5f);
            Assert.AreEqual(1f, turned.Direction.Z, 1e-4f);
            Assert.AreEqual(2, random.Calls);
        }

        [Test]
        public void ForageBearingIsFollowedAndDoesNotBurnTheWanderHold()
        {
            CountingRandom random = new CountingRandom(0f);
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Moth, random);
            Assert.AreEqual(1, random.Calls);

            NpcDecision foraging = NpcFixtures.Tick(
                brain,
                NpcFixtures.Self(SpeciesId.Moth, hasForageBearing: true, forageX: 0f, forageY: 3f, forageZ: 0f),
                10f);
            Assert.AreEqual(NpcBehaviorState.Forage, foraging.State);
            Assert.AreEqual(NpcIntent.Forage, foraging.Intent);
            Assert.AreEqual(0f, foraging.Direction.X, 1e-5f);
            Assert.AreEqual(1f, foraging.Direction.Y, 1e-5f);
            Assert.AreEqual(NpcSpeciesDecisionTuning.DefaultForageUrgency, foraging.Urgency, 1e-5f);
            Assert.AreEqual(1, random.Calls);

            NpcDecision meander = NpcFixtures.Tick(brain, NpcFixtures.Self(SpeciesId.Moth), 0.1f);
            Assert.AreEqual(NpcIntent.Forage, meander.Intent);
            Assert.AreEqual(1f, meander.Direction.X, 1e-5f);
            Assert.AreEqual(NpcSpeciesDecisionTuning.DefaultWanderUrgency, meander.Urgency, 1e-5f);
            Assert.AreEqual(1, random.Calls);
        }

        [Test]
        public void ABrokenBearingFallsBackToWanderAndHuntersIgnoreBearings()
        {
            CountingRandom random = new CountingRandom(0f);
            NpcDecision broken = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Moth, random),
                NpcFixtures.Self(SpeciesId.Moth, hasForageBearing: true, forageX: float.NaN),
                0.1f);
            Assert.AreEqual(1f, broken.Direction.X, 1e-5f);
            Assert.AreEqual(0f, broken.Direction.Y, 1e-5f);

            NpcBrain withBearing = NpcFixtures.Brain(SpeciesId.Dragonfly, new CountingRandom(0f));
            NpcBrain without = NpcFixtures.Brain(SpeciesId.Dragonfly, new CountingRandom(0f));
            NpcDecision bearing = NpcFixtures.Tick(
                withBearing,
                NpcFixtures.Self(SpeciesId.Dragonfly, hasForageBearing: true, forageX: 0f, forageZ: 1f),
                0.1f);
            NpcDecision plain = NpcFixtures.Tick(without, NpcFixtures.Self(SpeciesId.Dragonfly), 0.1f);
            Assert.AreEqual(NpcBehaviorState.Wander, bearing.State);
            Assert.AreEqual(plain.Direction.X, bearing.Direction.X, 1e-5f);
            Assert.AreEqual(plain.Direction.Z, bearing.Direction.Z, 1e-5f);
        }

        [Test]
        public void WanderHoldDoesNotAdvanceWhileFleeing()
        {
            SequenceRandom random = new SequenceRandom(0f, 0.25f);
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly, random);
            NpcSelfState self = NpcFixtures.Self(SpeciesId.Dragonfly);

            NpcFixtures.Tick(brain, self, 10f, NpcFixtures.Bug(4, SpeciesId.PrayingMantis, 3f));
            Assert.AreEqual(1, random.Calls);

            NpcDecision back = NpcFixtures.Tick(brain, self, 0.1f);
            Assert.AreEqual(NpcBehaviorState.Wander, back.State);
            Assert.AreEqual(1f, back.Direction.X, 1e-5f);
            Assert.AreEqual(1, random.Calls);
        }

        [Test]
        public void NonFiniteRandomSampleDoesNotProduceANonFiniteHeading()
        {
            NpcDecision decision = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly, new CountingRandom(float.NaN)),
                NpcFixtures.Self(SpeciesId.Dragonfly),
                0.1f);

            NpcFixtures.AssertUnit(decision.Direction);
            Assert.AreEqual(1f, decision.Direction.X, 1e-5f);
        }

        private sealed class CountingRandom : INpcRandom
        {
            public int Calls;
            private readonly float value;

            public CountingRandom(float value)
            {
                this.value = value;
            }

            public float NextUnitFloat()
            {
                Calls++;
                return value;
            }
        }

        private sealed class SequenceRandom : INpcRandom
        {
            private readonly float[] values;
            private int index;
            public int Calls { get; private set; }

            public SequenceRandom(params float[] values)
            {
                this.values = values;
            }

            public float NextUnitFloat()
            {
                Calls++;
                float value = values[index];
                if (index < values.Length - 1) index++;
                return value;
            }
        }
    }
}
