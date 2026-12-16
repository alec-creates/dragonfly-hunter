using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class NpcAiHungerTests
    {
        // Custom tuning: threshold 0.5, hunt radius 4 (aggression 0) to 12 (aggression 1), urgency 0.6 to 1, strike radius 2.

        [Test]
        public void SatedDragonflyIgnoresAFly()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(hunger: 0.2f), 0.1f, NpcAiFixtures.Contact(2, NpcBugKind.Fly, 2f, 0f));

            Assert.AreEqual(NpcAiState.Patrol, decision.State);
            Assert.IsFalse(decision.HasTarget);
        }

        [Test]
        public void HungryDragonflyHuntsAFly()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

            // Hunger 0.5 is exactly the threshold: aggression 0, so urgency is the sated value 0.6.
            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(hunger: 0.5f), 0.1f, NpcAiFixtures.Contact(2, NpcBugKind.Fly, 3f, 0f));

            Assert.AreEqual(NpcAiState.Hunt, decision.State);
            Assert.AreEqual(NpcAiTargetReason.Prey, decision.TargetReason);
            Assert.AreEqual(2, decision.TargetId);
            Assert.AreEqual(1f, decision.Direction.X, 1e-4f);
            Assert.AreEqual(0.6f, decision.Urgency, 1e-5f);
            Assert.IsFalse(decision.WantsStrike);
        }

        [Test]
        public void StrikeIsRequestedInsideTheStrikeRadius()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(hunger: 0.5f), 0.1f, NpcAiFixtures.Contact(2, NpcBugKind.Fly, 1.5f, 0f));

            Assert.IsTrue(decision.WantsStrike);
        }

        [Test]
        public void AggressionScalesTheHuntRadius()
        {
            NpcAiContact fly = NpcAiFixtures.Contact(2, NpcBugKind.Fly, 7f, 0f);

            // Hunger 0.5: aggression 0, radius 4, so a fly at 7 m is ignored.
            Assert.AreEqual(NpcAiState.Patrol, NpcAiFixtures.Tick(
                NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(hunger: 0.5f), 0.1f, fly).State);

            // Hunger 0.75: aggression (0.75 - 0.5) / 0.5 = 0.5, radius 4 + (12 - 4) * 0.5 = 8, so 7 m is taken.
            NpcAiDecision mid = NpcAiFixtures.Tick(
                NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(hunger: 0.75f), 0.1f, fly);
            Assert.AreEqual(NpcAiState.Hunt, mid.State);
            // Urgency 0.6 + (1 - 0.6) * 0.5.
            Assert.AreEqual(0.8f, mid.Urgency, 1e-5f);

            // A fly at 9 m is beyond that 8 m radius.
            Assert.AreEqual(NpcAiState.Patrol, NpcAiFixtures.Tick(
                NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(hunger: 0.75f), 0.1f,
                NpcAiFixtures.Contact(2, NpcBugKind.Fly, 9f, 0f)).State);

            // Starving: radius 12, urgency 1.
            NpcAiDecision starving = NpcAiFixtures.Tick(
                NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(hunger: 1f), 0.1f,
                NpcAiFixtures.Contact(2, NpcBugKind.Fly, 9f, 0f));
            Assert.AreEqual(NpcAiState.Hunt, starving.State);
            Assert.AreEqual(1f, starving.Urgency, 1e-5f);
        }

        [Test]
        public void NearestPreyWinsAndAMothCountsAsPreyForADragonfly()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(hunger: 1f), 0.1f,
                NpcAiFixtures.Contact(2, NpcBugKind.Fly, 6f, 0f), NpcAiFixtures.Contact(3, NpcBugKind.Moth, 0f, 4f));

            Assert.AreEqual(3, decision.TargetId);
        }

        [Test]
        public void PreyHuntingOutranksEvictionWhenHungry()
        {
            NpcAiContact rival = NpcAiFixtures.Contact(9, NpcBugKind.Dragonfly, 6f, 0f);
            NpcAiContact fly = NpcAiFixtures.Contact(2, NpcBugKind.Fly, 0f, 3f);

            NpcAiDecision sated = NpcAiFixtures.Tick(
                NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(hunger: 0f), 0.1f, rival, fly);
            Assert.AreEqual(NpcAiTargetReason.Intruder, sated.TargetReason);
            Assert.AreEqual(9, sated.TargetId);

            NpcAiDecision hungry = NpcAiFixtures.Tick(
                NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(hunger: 1f), 0.1f, rival, fly);
            Assert.AreEqual(NpcAiTargetReason.Prey, hungry.TargetReason);
            Assert.AreEqual(2, hungry.TargetId);
        }

        [Test]
        public void GrowingHungryWhileEvictingSwitchesToThePrey()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiContact rival = NpcAiFixtures.Contact(9, NpcBugKind.Dragonfly, 6f, 0f);
            NpcAiContact fly = NpcAiFixtures.Contact(2, NpcBugKind.Fly, 0f, 3f);
            Assert.AreEqual(9, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(hunger: 0f), 0.1f, rival, fly).TargetId);

            NpcAiDecision decision = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(hunger: 1f), 0.1f, rival, fly);

            Assert.AreEqual(NpcAiTargetReason.Prey, decision.TargetReason);
            Assert.AreEqual(2, decision.TargetId);
        }

        [Test]
        public void HuntEndsWhenHungerFallsBelowTheThreshold()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiContact fly = NpcAiFixtures.Contact(2, NpcBugKind.Fly, 3f, 0f);
            Assert.AreEqual(NpcAiState.Hunt, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(hunger: 1f), 0.1f, fly).State);

            Assert.AreEqual(NpcAiState.Patrol, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(hunger: 0.4f), 0.1f, fly).State);
        }

        [Test]
        public void GrazersNeverHuntEvenWhenStarving()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcBugKind.Moth, new NpcPlanePoint(0f, 0f), 1);

            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(NpcBugKind.Moth, hunger: 1f), 0.1f, NpcAiFixtures.Contact(2, NpcBugKind.Fly, 1f, 0f));

            Assert.AreEqual(NpcAiState.Patrol, decision.State);
        }

        [Test]
        public void SelfHungerClampsAndNanReadsAsSated()
        {
            Assert.AreEqual(0f, NpcAiFixtures.Self(hunger: float.NaN).Hunger);
            Assert.AreEqual(0f, NpcAiFixtures.Self(hunger: -3f).Hunger);
            Assert.AreEqual(1f, NpcAiFixtures.Self(hunger: 7f).Hunger);
            Assert.AreEqual(0.25f, NpcAiFixtures.Self(hunger: 0.25f).Hunger);
        }

        [Test]
        public void AggressionEdgeValues()
        {
            NpcAiTuning tuning = NpcAiFixtures.Tuning();

            Assert.AreEqual(0f, tuning.Aggression(0f));
            Assert.AreEqual(0f, tuning.Aggression(0.49f));
            Assert.AreEqual(0f, tuning.Aggression(0.5f));
            // (0.75 - 0.5) / (1 - 0.5)
            Assert.AreEqual(0.5f, tuning.Aggression(0.75f), 1e-6f);
            Assert.AreEqual(1f, tuning.Aggression(1f));
            Assert.AreEqual(1f, tuning.Aggression(5f));
            Assert.AreEqual(0f, tuning.Aggression(float.NaN));
            Assert.AreEqual(0f, tuning.Aggression(-1f));
        }

        [Test]
        public void ThresholdOfOneHuntsOnlyAtFullStarvation()
        {
            NpcAiTuning tuning = NpcAiFixtures.Tuning(huntHungerThreshold: 1f);

            Assert.AreEqual(0f, tuning.Aggression(0.99f));
            Assert.AreEqual(1f, tuning.Aggression(1f));
            Assert.IsFalse(tuning.WantsToHunt(0.99f));
            Assert.IsTrue(tuning.WantsToHunt(1f));
        }

        [Test]
        public void WantsToHuntNeedsBothHungerAndPrey()
        {
            NpcAiTuning dragonfly = NpcAiFixtures.Tuning();

            Assert.IsFalse(dragonfly.WantsToHunt(0.49f));
            Assert.IsTrue(dragonfly.WantsToHunt(0.5f));
            Assert.IsFalse(dragonfly.WantsToHunt(float.NaN));
            Assert.IsFalse(NpcAiTuning.CreateDefault(NpcBugKind.Moth).WantsToHunt(1f));
            Assert.IsFalse(NpcAiTuning.CreateDefault(NpcBugKind.Fly).WantsToHunt(1f));
        }

        [Test]
        public void NpcHungerRisesWithTime()
        {
            NpcHunger hunger = new NpcHunger(0.1f, 0.5f);

            hunger.Tick(2f);

            // 0.5 + 0.1 * 2
            Assert.AreEqual(0.7f, hunger.Value, 1e-5f);
        }

        [Test]
        public void NpcHungerIgnoresBadDeltaTime()
        {
            NpcHunger hunger = new NpcHunger(0.1f, 0.5f);

            hunger.Tick(float.NaN);
            hunger.Tick(-1f);
            hunger.Tick(0f);

            Assert.AreEqual(0.5f, hunger.Value);
        }

        [Test]
        public void NpcHungerClampsAtBothEnds()
        {
            NpcHunger hunger = new NpcHunger(1f, 0.9f);
            hunger.Tick(5f);
            Assert.AreEqual(1f, hunger.Value);

            hunger.Eat(0.25f);
            Assert.AreEqual(0.75f, hunger.Value, 1e-6f);

            hunger.Eat(10f);
            Assert.AreEqual(0f, hunger.Value);
        }

        [Test]
        public void NpcHungerIgnoresBadEatAndClampsStartValue()
        {
            NpcHunger hunger = new NpcHunger(0.1f, 0.5f);
            hunger.Eat(float.NaN);
            hunger.Eat(-0.3f);
            Assert.AreEqual(0.5f, hunger.Value);

            Assert.AreEqual(1f, new NpcHunger(0.1f, 3f).Value);
            Assert.AreEqual(0f, new NpcHunger(0.1f, float.NaN).Value);
            Assert.AreEqual(0f, new NpcHunger(0.1f).Value);
        }

        [Test]
        public void NpcHungerRejectsABadRate()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new NpcHunger(-0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new NpcHunger(float.NaN));
        }
    }
}
