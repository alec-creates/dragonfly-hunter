using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class NpcCannibalHuntTests
    {
        [Test]
        public void DefaultsKeepTheCannibalThresholdsAndTheOldDecisionConstructor()
        {
            NpcSpeciesDecisionTuning dragonfly = NpcSpeciesDecisionTuning.CreateDefault(SpeciesId.Dragonfly);
            Assert.AreEqual(NpcSpeciesDecisionTuning.DefaultCannibalMinInstarAdvantage, dragonfly.CannibalMinInstarAdvantage);
            Assert.AreEqual(NpcSpeciesDecisionTuning.DefaultCannibalMaxSizeRatio, dragonfly.CannibalMaxSizeRatio, 0.0001f);
            Assert.AreEqual(NpcSpeciesDecisionTuning.DefaultCannibalWeakVitalityFraction, dragonfly.CannibalWeakVitalityFraction, 0.0001f);
            Assert.AreEqual(NpcSpeciesDecisionTuning.DefaultCannibalHungerWeight, dragonfly.CannibalHungerWeight, 0.0001f);
            Assert.AreEqual(NpcSpeciesDecisionTuning.DefaultCannibalHungerSizeRatio, dragonfly.CannibalHungerSizeRatio, 0.0001f);
            Assert.AreEqual(NpcSpeciesDecisionTuning.DefaultCannibalPreference, dragonfly.CannibalPreference, 0.0001f);

            NpcDecision plain = new NpcDecision(
                NpcBehaviorState.Wander, NpcIntent.Wander, false, 9, NpcDirection.Zero, 0.2f);
            Assert.IsFalse(plain.HasTarget);
            Assert.AreEqual(0, plain.TargetId);
            Assert.IsFalse(plain.IsCannibalTarget);

            NpcDecision hidden = new NpcDecision(
                NpcBehaviorState.Hunt, NpcIntent.Strike, false, 9, NpcDirection.Zero, 1f, true);
            Assert.IsFalse(hidden.HasTarget);
            Assert.IsFalse(hidden.IsCannibalTarget);
        }

        [Test]
        public void AnUnreportedDragonflyIsNotARivalAndAMothStillIsFood()
        {
            NpcDecision kin = See(NpcFixtures.Bug(2, SpeciesId.Dragonfly, 1f));
            NpcDecision withMoth = See(
                NpcFixtures.Bug(2, SpeciesId.Dragonfly, 1f),
                NpcFixtures.Bug(3, SpeciesId.Moth, 4f));

            Assert.AreEqual(NpcBehaviorState.Wander, kin.State);
            Assert.IsFalse(kin.HasTarget);
            Assert.IsFalse(kin.IsCannibalTarget);
            Assert.AreEqual(3, withMoth.TargetId);
            Assert.IsFalse(withMoth.IsCannibalTarget);
        }

        [Test]
        public void AnAdultStrikesANymphInTheJawAndApproachesOneFartherOut()
        {
            NpcDecision strike = See(Rival(2, 2f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality));
            NpcDecision approach = See(Rival(2, 5f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality));
            NpcDecision outside = See(Rival(2, 9f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality));

            Assert.AreEqual(NpcIntent.Strike, strike.Intent);
            Assert.AreEqual(2, strike.TargetId);
            Assert.IsTrue(strike.IsCannibalTarget);
            Assert.AreEqual(1f, strike.Direction.X, 1e-5f);
            Assert.AreEqual(NpcIntent.Approach, approach.Intent);
            Assert.IsTrue(approach.IsCannibalTarget);
            Assert.Greater(approach.Urgency, 0f);
            Assert.Less(approach.Urgency, 1f);
            Assert.AreEqual(NpcBehaviorState.Wander, outside.State);
            Assert.IsFalse(outside.HasTarget);
        }

        [Test]
        public void AClearlyWeakerRivalIsTakenEvenWhenTheRollWouldDeclineABorderline()
        {
            NpcDecision nymph = See(1f, Rival(2, 4f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality));
            NpcDecision lowerInstar = See(1f, Rival(2, 4f, instar: 0), instar: 1);
            NpcDecision hurt = See(1f, Rival(2, 4f, vitality: 45f));
            NpcDecision justAbove = See(0f, Rival(2, 4f, vitality: 46f));

            Assert.AreEqual(2, nymph.TargetId);
            Assert.IsTrue(nymph.IsCannibalTarget);
            Assert.AreEqual(2, lowerInstar.TargetId);
            Assert.AreEqual(2, hurt.TargetId);
            Assert.IsFalse(justAbove.HasTarget);
        }

        [Test]
        public void AnEqualSatedAdultIsLeftAloneAndAHigherInstarStaysUnsafe()
        {
            NpcDecision equal = See(0f, Rival(2, 2f));
            NpcDecision elder = See(0f, Rival(2, 2f, instar: 3, vitality: 10f), food: 0f);
            NpcDecision dead = See(Rival(2, 1f, vitality: 0f, isAlive: true));
            NpcDecision corpse = See(Rival(2, 1f, isAlive: false));
            NpcDecision larva = See(Rival(2, 1f, LifeStageId.Larva, vitality: 40f));

            Assert.IsFalse(equal.HasTarget);
            Assert.IsFalse(elder.HasTarget);
            Assert.IsFalse(dead.HasTarget);
            Assert.IsFalse(corpse.HasTarget);
            Assert.IsFalse(larva.HasTarget);
        }

        [Test]
        public void ANymphDoesNotOpenACannibalFight()
        {
            NpcSelfState nymph = NpcFixtures.Self(
                SpeciesId.Dragonfly, stage: LifeStageId.Nymph, instar: 3, foodFraction: 0f);
            NpcDecision onlyKin = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                nymph,
                0f,
                0f,
                Rival(2, 1f, LifeStageId.Nymph, instar: 0, vitality: 10f));
            NpcDecision moth = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                nymph,
                0f,
                0f,
                Rival(2, 1f, LifeStageId.Nymph, instar: 0, vitality: 10f),
                NpcFixtures.Bug(3, SpeciesId.Moth, 4f));

            Assert.IsFalse(onlyKin.HasTarget);
            Assert.AreEqual(3, moth.TargetId);
            Assert.IsFalse(moth.IsCannibalTarget);
        }

        [Test]
        public void HatchProtectionOnEitherSideBlocksTheStart()
        {
            NearbyBugSnapshot nymph = Rival(2, 2f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality);
            NpcDecision selfProtected = See(0f, nymph, protection: 0.1f);
            NpcDecision targetProtected = See(0f, Rival(2, 2f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality, protection: 2f));
            NpcDecision corrupt = See(0f, Rival(2, 2f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality, protection: float.NaN));
            NpcDecision expired = See(0f, Rival(2, 2f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality, protection: -1f));

            Assert.IsFalse(selfProtected.HasTarget);
            Assert.IsFalse(targetProtected.HasTarget);
            Assert.IsFalse(corrupt.HasTarget);
            Assert.AreEqual(2, expired.TargetId);
        }

        [Test]
        public void SameNonZeroLineageIsImmuneAndUnaffiliatedBugsStillFight()
        {
            NearbyBugSnapshot weak = Rival(2, 2f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality);
            NpcDecision family = See(0f, Rival(2, 2f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality, lineage: 4), lineage: 4);
            NpcDecision other = See(0f, Rival(2, 2f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality, lineage: 5), lineage: 4);
            NpcDecision wild = See(0f, weak, lineage: 0);

            Assert.IsFalse(family.HasTarget);
            Assert.AreEqual(2, other.TargetId);
            Assert.AreEqual(2, wild.TargetId);
            Assert.IsTrue(other.IsCannibalTarget);
        }

        [Test]
        public void HungerOpensAnEqualRivalOnlyWhenTheRollLandsUnderTheBar()
        {
            NearbyBugSnapshot equal = Rival(2, 4f);
            NpcDecision empty = See(0f, equal, food: 0f);
            NpcDecision missed = See(0.99f, equal, food: 0f);
            NpcDecision sated = See(0f, equal, food: 1f);
            NpcDecision unreported = See(0f, equal, food: float.NaN);
            NpcDecision badRoll = See(1.5f, equal, food: 0f);

            Assert.AreEqual(NpcIntent.Approach, empty.Intent);
            Assert.IsTrue(empty.IsCannibalTarget);
            Assert.IsFalse(missed.HasTarget);
            Assert.IsFalse(sated.HasTarget);
            Assert.IsFalse(unreported.HasTarget);
            Assert.IsFalse(badRoll.HasTarget);
        }

        [Test]
        public void TheRivalRollIsDrawnOnlyForANewBorderlineChoice()
        {
            CountingRandom random = new CountingRandom(0.99f);
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly, random);
            Assert.AreEqual(1, random.Calls);

            NpcDecision nymph = NpcFixtures.Tick(
                brain,
                Adult(),
                0.1f,
                Rival(2, 4f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality));
            Assert.AreEqual(2, nymph.TargetId);
            Assert.AreEqual(1, random.Calls);

            CountingRandom hungry = new CountingRandom(0.99f);
            NpcDecision declined = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly, hungry),
                Adult(food: 0f),
                0.1f,
                Rival(2, 4f));
            Assert.IsFalse(declined.HasTarget);
            Assert.AreEqual(2, hungry.Calls);

            CountingRandom scripted = new CountingRandom(0f);
            NpcDecision forced = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly, scripted),
                Adult(food: 0f),
                0.1f,
                0f,
                Rival(2, 4f));
            Assert.AreEqual(2, forced.TargetId);
            Assert.AreEqual(1, scripted.Calls);
        }

        [Test]
        public void SeedOneDeclinesAStarvingEqualBecauseItsSecondSampleSitsAboveTheHungerBar()
        {
            // The constructor spends the first sample on the wander heading. The locked second sample of seed 1
            // is about 0.827, above the 0.7 hunger weight, so this equal rival is refused. A nymph does not draw.
            NpcBrain declined = new NpcBrain(SpeciesId.Dragonfly, 1);
            NpcDecision equal = NpcFixtures.Tick(declined, Adult(food: 0f), 0.1f, Rival(2, 4f));
            NpcBrain certain = new NpcBrain(SpeciesId.Dragonfly, 1);
            NpcDecision nymph = NpcFixtures.Tick(
                certain,
                Adult(food: 1f),
                0.1f,
                Rival(2, 4f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality));

            Assert.IsFalse(equal.HasTarget);
            Assert.AreEqual(2, nymph.TargetId);

            NpcBrain left = new NpcBrain(SpeciesId.Dragonfly, 42);
            NpcBrain right = new NpcBrain(SpeciesId.Dragonfly, 42);
            NpcDecision first = NpcFixtures.Tick(left, Adult(food: 0f), 0.1f, Rival(2, 4f));
            NpcDecision second = NpcFixtures.Tick(right, Adult(food: 0f), 0.1f, Rival(2, 4f));
            Assert.AreEqual(first.State, second.State);
            Assert.AreEqual(first.HasTarget, second.HasTarget);
            Assert.AreEqual(first.TargetId, second.TargetId);
        }

        [Test]
        public void AHeldBorderlineRivalSurvivesAFailingRollUntilTheMealIsGone()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NearbyBugSnapshot equal = Rival(2, 4f);
            NpcDecision started = NpcFixtures.Tick(brain, Adult(food: 0f), 0.1f, 0f, equal);
            NpcDecision held = NpcFixtures.Tick(brain, Adult(food: 0f), 0.1f, 1f, equal);
            NpcDecision sated = NpcFixtures.Tick(brain, Adult(food: 1f), 0.1f, 0f, equal);

            Assert.AreEqual(2, started.TargetId);
            Assert.AreEqual(2, held.TargetId);
            Assert.IsTrue(held.IsCannibalTarget);
            Assert.IsFalse(sated.HasTarget);
        }

        [Test]
        public void ProtectionAppearingMidChaseDropsTheTarget()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NpcDecision started = NpcFixtures.Tick(
                brain,
                Adult(),
                0.1f,
                Rival(2, 2f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality));
            NpcDecision blocked = NpcFixtures.Tick(
                brain,
                Adult(),
                0.1f,
                Rival(2, 2f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality, protection: 1f));

            Assert.AreEqual(NpcIntent.Strike, started.Intent);
            Assert.IsFalse(blocked.HasTarget);
            Assert.IsFalse(blocked.IsCannibalTarget);
            Assert.AreNotEqual(NpcIntent.Strike, blocked.Intent);
        }

        [Test]
        public void AClearlyWeakerRivalBeatsAMothAtTheSameDistanceAndLosesWhenTheMothIsInTheJaw()
        {
            NearbyBugSnapshot nymph = Rival(2, 4f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality);
            NpcDecision favored = See(nymph, NpcFixtures.Bug(3, SpeciesId.Moth, 4f));
            NpcDecision jaw = See(
                Rival(2, 6f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality),
                NpcFixtures.Bug(3, SpeciesId.Moth, 1f));
            NpcDecision tie = SeeAll(0f, 0f, Rival(2, 4f), NpcFixtures.Bug(3, SpeciesId.Moth, 4f));

            Assert.AreEqual(2, favored.TargetId);
            Assert.IsTrue(favored.IsCannibalTarget);
            Assert.AreEqual(3, jaw.TargetId);
            Assert.IsFalse(jaw.IsCannibalTarget);
            Assert.AreEqual(NpcIntent.Strike, jaw.Intent);
            Assert.AreEqual(3, tie.TargetId);
            Assert.IsFalse(tie.IsCannibalTarget);
        }

        [Test]
        public void TheCloserBorderlineRivalWinsAndAPlayerIsStillACannibal()
        {
            NpcDecision closer = SeeAll(0f, 0f, Rival(2, 5f), Rival(3, 4f));
            NpcDecision player = See(Rival(8, 2f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality, isPlayer: true));

            Assert.AreEqual(3, closer.TargetId);
            Assert.IsTrue(closer.IsCannibalTarget);
            Assert.AreEqual(8, player.TargetId);
            Assert.IsTrue(player.IsCannibalTarget);
        }

        [Test]
        public void FleeBeatsAWeakerRival()
        {
            NpcDecision decision = See(
                Rival(2, 2f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality),
                NpcFixtures.Bug(4, SpeciesId.PrayingMantis, 3f));

            Assert.AreEqual(NpcBehaviorState.Flee, decision.State);
            Assert.AreEqual(4, decision.TargetId);
            Assert.IsFalse(decision.IsCannibalTarget);
        }

        [Test]
        public void MothsAndMantisesDoNotEatTheirOwn()
        {
            NpcDecision moth = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Moth),
                NpcFixtures.Self(SpeciesId.Moth, stage: LifeStageId.Adult, foodFraction: 0f),
                0f,
                0f,
                NpcFixtures.Bug(2, SpeciesId.Moth, 1f, stage: LifeStageId.Adult, vitality: 10f));
            NpcDecision mantis = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.PrayingMantis),
                NpcFixtures.Self(SpeciesId.PrayingMantis, stage: LifeStageId.Adult),
                0f,
                0f,
                NpcFixtures.Bug(2, SpeciesId.PrayingMantis, 1f, stage: LifeStageId.Adult, vitality: 10f));
            NpcDecision food = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.PrayingMantis),
                NpcFixtures.Self(SpeciesId.PrayingMantis, stage: LifeStageId.Adult),
                0f,
                0f,
                Rival(2, 4f, LifeStageId.Nymph, vitality: SpeciesCombatTuning.DragonflyNymphVitality));

            Assert.AreEqual(NpcBehaviorState.Forage, moth.State);
            Assert.IsFalse(moth.HasTarget);
            Assert.AreEqual(NpcBehaviorState.Wander, mantis.State);
            Assert.IsFalse(mantis.HasTarget);
            Assert.IsTrue(food.HasTarget);
            Assert.IsFalse(food.IsCannibalTarget);
        }

        [Test]
        public void ACombatRowThatForbidsCannibalismLeavesTheNymphAlone()
        {
            SpeciesCombatTuning peaceful = new SpeciesCombatTuning(
                SpeciesId.Dragonfly,
                false,
                new[]
                {
                    new StageCombatTuning(LifeStageId.Nymph, 70f, 18f, 0.85f, 1.75f, 2.4f),
                    new StageCombatTuning(LifeStageId.Adult, 100f, 28f, 0.7f, 3f, 4.6f),
                },
                PreyCounterplayTuning.CreateDefault(SpeciesId.Dragonfly));
            PvpCombatConfig config = PvpCombatConfig.CreateDefault().WithTuning(peaceful);
            NpcBrain brain = NpcFixtures.Brain(NpcSpeciesDecisionTuning.CreateDefault(SpeciesId.Dragonfly), combat: config);

            NpcDecision kin = NpcFixtures.Tick(
                brain,
                Adult(food: 0f),
                0f,
                0f,
                Rival(2, 1f, LifeStageId.Nymph, vitality: 10f));
            NpcDecision moth = NpcFixtures.Tick(
                brain,
                Adult(food: 0f),
                0f,
                0f,
                NpcFixtures.Bug(3, SpeciesId.Moth, 4f));

            Assert.IsFalse(kin.HasTarget);
            Assert.AreEqual(3, moth.TargetId);
        }

        [Test]
        public void ThresholdsAreTunable()
        {
            NpcBrain strict = NpcFixtures.Brain(DragonflyTuning(minInstarAdvantage: 3));
            NpcDecision gap = NpcFixtures.Tick(strict, Adult(instar: 1), 0f, 0f, Rival(2, 2f, instar: 0));
            NpcBrain noHunger = NpcFixtures.Brain(DragonflyTuning(hungerWeight: 0f));
            NpcDecision equal = NpcFixtures.Tick(noHunger, Adult(food: 0f), 0f, 0f, Rival(2, 2f));
            NpcBrain loose = NpcFixtures.Brain(DragonflyTuning());
            NpcDecision normal = NpcFixtures.Tick(loose, Adult(instar: 1), 0f, 1f, Rival(2, 2f, instar: 0));

            Assert.IsFalse(gap.HasTarget);
            Assert.IsFalse(equal.HasTarget);
            Assert.AreEqual(2, normal.TargetId);
        }

        [Test]
        public void BadCannibalThresholdsThrow()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DragonflyTuning(minInstarAdvantage: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => DragonflyTuning(maxSizeRatio: 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => DragonflyTuning(maxSizeRatio: 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => DragonflyTuning(weakVitality: 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => DragonflyTuning(weakVitality: 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => DragonflyTuning(hungerWeight: 1.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => DragonflyTuning(preference: -0.1f));
            Assert.Throws<ArgumentException>(() => DragonflyTuning(maxSizeRatio: 0.9f, hungerSizeRatio: 0.5f));
        }

        private static NpcDecision See(params NearbyBugSnapshot[] nearby)
        {
            return SeeAll(0f, float.NaN, nearby);
        }

        private static NpcDecision See(
            float rivalRoll,
            NearbyBugSnapshot rival,
            int instar = 0,
            float food = float.NaN,
            int lineage = 0,
            float protection = 0f)
        {
            return NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                Adult(instar, food, lineage, protection),
                0f,
                rivalRoll,
                rival);
        }

        private static NpcDecision SeeAll(float rivalRoll, float food, params NearbyBugSnapshot[] nearby)
        {
            return NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                Adult(food: food),
                0f,
                rivalRoll,
                nearby);
        }

        private static NpcSelfState Adult(int instar = 0, float food = float.NaN, int lineage = 0, float protection = 0f)
        {
            return NpcFixtures.Self(
                SpeciesId.Dragonfly,
                lineageId: lineage,
                stage: LifeStageId.Adult,
                instar: instar,
                spawnProtectionRemaining: protection,
                foodFraction: food);
        }

        private static NearbyBugSnapshot Rival(
            int id,
            float distance,
            LifeStageId stage = LifeStageId.Adult,
            int instar = 0,
            float vitality = SpeciesCombatTuning.DragonflyAdultVitality,
            int lineage = 0,
            float protection = 0f,
            bool isPlayer = false,
            bool isAlive = true)
        {
            return NpcFixtures.Bug(
                id,
                SpeciesId.Dragonfly,
                distance,
                isPlayer: isPlayer,
                isAlive: isAlive,
                lineageId: lineage,
                stage: stage,
                instar: instar,
                vitality: vitality,
                spawnProtectionRemaining: protection);
        }

        private static NpcSpeciesDecisionTuning DragonflyTuning(
            int minInstarAdvantage = NpcSpeciesDecisionTuning.DefaultCannibalMinInstarAdvantage,
            float maxSizeRatio = NpcSpeciesDecisionTuning.DefaultCannibalMaxSizeRatio,
            float weakVitality = NpcSpeciesDecisionTuning.DefaultCannibalWeakVitalityFraction,
            float hungerWeight = NpcSpeciesDecisionTuning.DefaultCannibalHungerWeight,
            float hungerSizeRatio = NpcSpeciesDecisionTuning.DefaultCannibalHungerSizeRatio,
            float preference = NpcSpeciesDecisionTuning.DefaultCannibalPreference)
        {
            NpcSpeciesDecisionTuning source = NpcSpeciesDecisionTuning.CreateDefault(SpeciesId.Dragonfly);
            return new NpcSpeciesDecisionTuning(
                source.Species,
                source.CalmState,
                source.CanFlee,
                source.CanHunt,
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
                source.MinFleeSeconds,
                source.MinHuntSeconds,
                source.MinStalkSeconds,
                source.MinAmbushSeconds,
                source.RetargetMargin,
                source.PlayerHuntBias,
                source.ClosingScoreWeight,
                source.WanderHoldSeconds,
                source.WanderUrgency,
                source.ForageUrgency,
                minInstarAdvantage,
                maxSizeRatio,
                weakVitality,
                hungerWeight,
                hungerSizeRatio,
                preference);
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
    }
}
