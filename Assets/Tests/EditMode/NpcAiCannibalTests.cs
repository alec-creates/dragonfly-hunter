using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>
    /// The cannibal hunt ported from the old NpcBrain. Adult dragonflies are 4.6 size power plus 0.5 per instar, so an
    /// instar-1 rival against an instar-2 self is clearly weaker, and an equal instar is only taken by hunger.
    /// </summary>
    public class NpcAiCannibalTests
    {
        private static readonly NpcAiCombat Self2 = NpcAiFixtures.Adult(instar: 2);

        private static NpcAiBrain Brain() => NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

        [Test]
        public void OnlySpeciesThatAllowCannibalismHuntTheirOwnKind()
        {
            Assert.IsTrue(new NpcAiBrain(NpcAiTuning.CreateDefault(NpcBugKind.Dragonfly), default, 1).HuntsRivals);
            Assert.IsFalse(new NpcAiBrain(NpcAiTuning.CreateDefault(NpcBugKind.PrayingMantis), default, 1).HuntsRivals);
            Assert.IsFalse(new NpcAiBrain(NpcAiTuning.CreateDefault(NpcBugKind.Moth), default, 1).HuntsRivals);
            Assert.IsFalse(new NpcAiBrain(NpcAiTuning.CreateDefault(NpcBugKind.Fly), default, 1).HuntsRivals);
        }

        [Test]
        public void AClearlyWeakerRivalIsHuntedEvenWhenSated()
        {
            NpcAiBrain brain = Brain();
            NpcAiContact weaker = NpcAiFixtures.Seen(4, NpcBugKind.Dragonfly, 3f, 0f, combat: NpcAiFixtures.Adult(instar: 1));

            NpcAiDecision decision = brain.Tick(0.1f, NpcAiFixtures.Fighter(Self2, hunger: 0f), new[] { weaker });

            Assert.AreEqual(NpcAiState.Hunt, decision.State);
            Assert.AreEqual(NpcAiTargetReason.Prey, decision.TargetReason);
            Assert.AreEqual(4, decision.TargetId);

            // Sated, the chase keeps going while the rival stays inside the sated give-up distance (6).
            decision = brain.Tick(0.1f, NpcAiFixtures.Fighter(Self2, hunger: 0f),
                new[] { NpcAiFixtures.Seen(4, NpcBugKind.Dragonfly, 5f, 0f, combat: NpcAiFixtures.Adult(instar: 1)) });
            Assert.AreEqual(NpcAiTargetReason.Prey, decision.TargetReason);
        }

        [Test]
        public void ALowVitalityRivalCountsAsClearlyWeaker()
        {
            NpcAiContact hurt = NpcAiFixtures.Seen(4, NpcBugKind.Dragonfly, 3f, 0f, combat: NpcAiFixtures.Adult(instar: 2, vitality: 40f));
            NpcAiDecision decision = Brain().Tick(0.1f, NpcAiFixtures.Fighter(Self2), new[] { hurt });
            Assert.AreEqual(NpcAiTargetReason.Prey, decision.TargetReason);
        }

        [Test]
        public void AnEqualRivalIsEvictedWhenSated()
        {
            NpcAiContact equal = NpcAiFixtures.Seen(4, NpcBugKind.Dragonfly, 3f, 0f, combat: NpcAiFixtures.Adult(instar: 2));
            NpcAiDecision decision = Brain().Tick(0.1f, NpcAiFixtures.Fighter(Self2, hunger: 0f), new[] { equal }, 0f);
            Assert.AreEqual(NpcAiTargetReason.Intruder, decision.TargetReason);
        }

        [Test]
        public void HungerOpensAnEqualRivalOnlyWhenTheRollLandsUnderTheBar()
        {
            // Starving: willingness 1 x 0.7.
            NpcAiContact equal = NpcAiFixtures.Seen(4, NpcBugKind.Dragonfly, 3f, 0f, combat: NpcAiFixtures.Adult(instar: 2));
            NpcAiSelf starving = NpcAiFixtures.Fighter(Self2, hunger: 1f);

            Assert.AreEqual(NpcAiTargetReason.Prey, Brain().Tick(0.1f, starving, new[] { equal }, 0.5f).TargetReason);
            Assert.AreEqual(NpcAiTargetReason.Intruder, Brain().Tick(0.1f, starving, new[] { equal }, 0.8f).TargetReason);
            Assert.AreEqual(NpcAiTargetReason.Intruder, Brain().Tick(0.1f, starving, new[] { equal }).TargetReason, "NaN declines");
            Assert.AreEqual(NpcAiTargetReason.Intruder, Brain().Tick(0.1f, starving, new[] { equal }, 1.5f).TargetReason);
        }

        [Test]
        public void ANewRollDoesNotDropARivalAlreadyBeingChased()
        {
            NpcAiBrain brain = Brain();
            NpcAiContact equal = NpcAiFixtures.Seen(4, NpcBugKind.Dragonfly, 3f, 0f, combat: NpcAiFixtures.Adult(instar: 2));
            NpcAiSelf starving = NpcAiFixtures.Fighter(Self2, hunger: 1f);

            brain.Tick(0.1f, starving, new[] { equal }, 0.1f);
            NpcAiDecision decision = brain.Tick(0.1f, starving, new[] { equal }, 0.99f);

            Assert.AreEqual(NpcAiTargetReason.Prey, decision.TargetReason);
            Assert.AreEqual(4, decision.TargetId);
        }

        [Test]
        public void ALargerOrProtectedRivalIsNeverHunted()
        {
            NpcAiSelf starving = NpcAiFixtures.Fighter(Self2, hunger: 1f);
            NpcAiContact larger = NpcAiFixtures.Seen(4, NpcBugKind.Dragonfly, 3f, 0f, combat: NpcAiFixtures.Adult(instar: 3));
            NpcAiContact protectedRival = NpcAiFixtures.Seen(5, NpcBugKind.Dragonfly, 3f, 0f, combat: NpcAiFixtures.Adult(instar: 0, protection: 1f));

            Assert.AreEqual(NpcAiTargetReason.Intruder, Brain().Tick(0.1f, starving, new[] { larger }, 0f).TargetReason);
            Assert.AreEqual(NpcAiTargetReason.Intruder, Brain().Tick(0.1f, starving, new[] { protectedRival }, 0f).TargetReason);

            NpcAiSelf selfProtected = NpcAiFixtures.Fighter(NpcAiFixtures.Adult(instar: 2, protection: 2f), hunger: 1f);
            NpcAiContact weaker = NpcAiFixtures.Seen(6, NpcBugKind.Dragonfly, 3f, 0f, combat: NpcAiFixtures.Adult(instar: 0));
            Assert.AreEqual(NpcAiTargetReason.Intruder, Brain().Tick(0.1f, selfProtected, new[] { weaker }, 0f).TargetReason);
        }

        [Test]
        public void FamilyAndUnknownBodiesAreNeverRivals()
        {
            NpcAiContact kin = NpcAiFixtures.Seen(4, NpcBugKind.Dragonfly, 3f, 0f, combat: NpcAiFixtures.Adult(instar: 0), lineageId: 7);
            NpcAiDecision decision = Brain().Tick(0.1f, NpcAiFixtures.Fighter(Self2, lineageId: 7), new[] { kin });
            Assert.IsFalse(decision.HasTarget);

            NpcAiContact noBody = NpcAiFixtures.Seen(5, NpcBugKind.Dragonfly, 3f, 0f);
            Assert.AreEqual(NpcAiTargetReason.Intruder, Brain().Tick(0.1f, NpcAiFixtures.Fighter(Self2), new[] { noBody }).TargetReason);

            NpcAiContact weaker = NpcAiFixtures.Seen(6, NpcBugKind.Dragonfly, 3f, 0f, combat: NpcAiFixtures.Adult(instar: 0));
            Assert.AreEqual(NpcAiTargetReason.Intruder, Brain().Tick(0.1f, NpcAiFixtures.Self(), new[] { weaker }).TargetReason,
                "a self with no combat profile never opens a cannibal hunt");
        }

        [Test]
        public void TheCannibalHuntSpendsNoRandom()
        {
            var random = new NpcAiFixtures.ScriptedRandom(0f, 0.5f);
            var brain = new NpcAiBrain(NpcAiFixtures.Tuning(), default, random);
            int before = random.Draws;
            NpcAiContact equal = NpcAiFixtures.Seen(4, NpcBugKind.Dragonfly, 3f, 0f, combat: NpcAiFixtures.Adult(instar: 2));

            for (int i = 0; i < 5; i++) brain.Tick(0.1f, NpcAiFixtures.Fighter(Self2, hunger: 1f), new[] { equal });

            Assert.AreEqual(before, random.Draws);
        }

        [Test]
        public void RivalRulesMatchTheStrikeGates()
        {
            var rules = new NpcRivalRules(SpeciesId.Dragonfly, null);
            Assert.AreEqual(1f, rules.Willingness(Self2, NpcAiFixtures.Adult(instar: 0), 0f, out bool weaker));
            Assert.IsTrue(weaker);
            Assert.AreEqual(0.35f, rules.Willingness(Self2, NpcAiFixtures.Adult(instar: 2), 0.5f, out weaker), 1e-5f);
            Assert.IsFalse(weaker);
            Assert.AreEqual(0f, rules.Willingness(Self2, NpcAiCombat.Unknown, 1f, out _));
            Assert.AreEqual(0f, rules.Willingness(Self2, NpcAiFixtures.Adult(instar: 0, vitality: 0f), 1f, out _), "a dead rival");
            Assert.AreEqual(0f, rules.Willingness(Self2, NpcAiFixtures.Adult(instar: 0, protection: float.NaN), 1f, out _));

            var nymphSelf = new NpcAiCombat(LifeStageId.Nymph, 5, 50f, 0f);
            Assert.AreEqual(0f, rules.Willingness(nymphSelf, NpcAiFixtures.Adult(), 1f, out _), "only adults open a cannibal hunt");

            Assert.IsFalse(new NpcRivalRules(SpeciesId.Moth, null).AllowsCannibalism);
        }
    }
}
