using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PvpFairnessTests
    {
        [Test]
        public void HatchProtectionBlocksBothDirectionsUntilItTicksOff()
        {
            PvpCombatConfig config = PvpFixtures.Config;
            BugCombatant fresh = BugCombatant.Hatch(1, 0, SpeciesId.Dragonfly, LifeStageId.Adult, true, config);
            BugCombatant other = BugCombatant.Hatch(2, 0, SpeciesId.Moth, LifeStageId.Adult, true, config);
            BugCombatant ready = PvpFixtures.Dragonfly(3);

            Assert.AreEqual(config.SpawnProtectionSeconds, fresh.SpawnProtectionRemaining);
            Assert.AreEqual(SpeciesCombatTuning.DragonflyAdultVitality, fresh.Vitality);
            Assert.AreEqual(StrikeOutcome.AttackerProtected, PvpFixtures.Strike(fresh, ready).Outcome);
            Assert.AreEqual(StrikeOutcome.DefenderProtected, PvpFixtures.Strike(ready, fresh).Outcome);
            Assert.AreEqual(StrikeOutcome.AttackerProtected, PvpFixtures.Strike(fresh, other).Outcome);

            BugStrikeResult blocked = PvpFixtures.Strike(fresh, ready);
            Assert.AreEqual(0f, fresh.ApplyAttacker(blocked).StrikeCooldownRemaining);

            fresh = fresh.Tick(config.SpawnProtectionSeconds, config);
            Assert.AreEqual(0f, fresh.SpawnProtectionRemaining);
            Assert.AreEqual(StrikeOutcome.Hit, PvpFixtures.Strike(fresh, PvpFixtures.Moth(4)).Outcome);
        }

        [Test]
        public void SharedLineageIsImmuneAndZeroIsNotAFamily()
        {
            BugCombatant kinA = PvpFixtures.Dragonfly(1, lineage: 4);
            BugCombatant kinB = PvpFixtures.Dragonfly(2, lineage: 4);
            Assert.AreEqual(StrikeOutcome.LineageImmune, PvpFixtures.Strike(kinA, kinB).Outcome);
            Assert.IsFalse(PvpFixtures.Strike(kinA, kinB).Committed);

            Assert.AreEqual(StrikeOutcome.Hit, PvpFixtures.Strike(
                PvpFixtures.Dragonfly(1, lineage: 0),
                PvpFixtures.Dragonfly(2, lineage: 0)).Outcome);
            Assert.AreEqual(StrikeOutcome.Hit, PvpFixtures.Strike(
                PvpFixtures.Dragonfly(1, lineage: 0),
                PvpFixtures.Moth(2, lineage: 4)).Outcome);
            Assert.AreEqual(StrikeOutcome.Hit, PvpFixtures.Strike(
                PvpFixtures.Dragonfly(1, lineage: 4),
                PvpFixtures.Moth(2, lineage: 5)).Outcome);
        }

        [Test]
        public void DeadBugsAndCorruptPacketsTakeNoDamage()
        {
            BugCombatant dragon = PvpFixtures.Dragonfly(1);
            BugCombatant moth = PvpFixtures.Moth(2);

            Assert.AreEqual(StrikeOutcome.Self, PvpFixtures.Strike(dragon, PvpFixtures.Dragonfly(1, lineage: 9)).Outcome);
            Assert.AreEqual(StrikeOutcome.AttackerDead, PvpFixtures.Strike(dragon.WithAlive(false), moth).Outcome);
            Assert.AreEqual(StrikeOutcome.DefenderDead, PvpFixtures.Strike(dragon, moth.WithAlive(false)).Outcome);
            Assert.AreEqual(StrikeOutcome.DefenderDead, PvpFixtures.Strike(dragon, moth.WithVitality(0f)).Outcome);
            Assert.AreEqual(StrikeOutcome.Invalid, PvpFixtures.Strike(dragon, moth.WithVitality(-1f)).Outcome);
            Assert.AreEqual(StrikeOutcome.Invalid, PvpFixtures.Strike(dragon, moth.WithVitality(float.NaN)).Outcome);
            Assert.AreEqual(StrikeOutcome.Invalid, PvpFixtures.Strike(dragon, moth, float.NaN).Outcome);
            Assert.AreEqual(StrikeOutcome.Invalid, PvpFixtures.Strike(dragon, moth, float.PositiveInfinity).Outcome);
            Assert.AreEqual(StrikeOutcome.Hit, PvpFixtures.Strike(dragon, moth, -3f).Outcome);
            Assert.AreEqual(StrikeOutcome.Invalid, PvpFixtures.Strike(dragon, moth, 1f, float.NaN).Outcome);
            Assert.AreEqual(StrikeOutcome.Invalid, PvpFixtures.Strike(dragon, moth, 1f, -0.01f).Outcome);
            Assert.AreEqual(StrikeOutcome.Invalid, PvpFixtures.Strike(dragon, moth, 1f, 1.01f).Outcome);

            BugCombatant negativeLineage = new BugCombatant(
                8, -1, SpeciesId.Dragonfly, LifeStageId.Adult, 0, 100f,
                true, true, false, false, false, 0f, 0f, 0f, 0f, 1f);
            Assert.AreEqual(StrikeOutcome.Invalid, PvpFixtures.Strike(negativeLineage, moth).Outcome);

            BugCombatant unknown = new BugCombatant(
                8, 0, (SpeciesId)99, LifeStageId.Adult, 0, 100f,
                true, true, false, false, false, 0f, 0f, 0f, 0f, 1f);
            Assert.AreEqual(StrikeOutcome.Invalid, PvpFixtures.Strike(unknown, moth).Outcome);

            BugCombatant larva = new BugCombatant(
                8, 0, SpeciesId.Dragonfly, LifeStageId.Larva, 0, 40f,
                true, true, false, false, false, 0f, 0f, 0f, 0f, 1f);
            Assert.AreEqual(StrikeOutcome.Invalid, PvpFixtures.Strike(larva, moth).Outcome);

            BugCombatant negativeId = new BugCombatant(
                -3, 0, SpeciesId.Dragonfly, LifeStageId.Adult, 0, 100f,
                true, true, false, false, false, 0f, 0f, 0f, 0f, 1f);
            Assert.AreEqual(StrikeOutcome.Invalid, PvpFixtures.Strike(negativeId, moth).Outcome);

            Assert.Throws<System.ArgumentNullException>(() =>
                PvpStrikeRules.Resolve(dragon, moth, 1f, 1f, null));
        }

        [Test]
        public void ACorpseDoesNotPayTwiceAndANanCooldownTicksBackToZero()
        {
            BugCombatant dragon = PvpFixtures.Dragonfly(1);
            BugCombatant moth = PvpFixtures.Moth(2);
            BugStrikeResult first = PvpFixtures.Strike(dragon, moth);
            moth = moth.ApplyDefender(first);
            dragon = dragon.ApplyAttacker(first);
            dragon = dragon.Tick(dragon.StrikeCooldownRemaining, PvpFixtures.Config);
            BugStrikeResult kill = PvpFixtures.Strike(dragon, moth);
            Assert.AreEqual(StrikeOutcome.Eaten, kill.Outcome);
            moth = moth.ApplyDefender(kill);

            BugStrikeResult again = PvpFixtures.Strike(dragon.WithStrikeCooldown(0f), moth);
            Assert.AreEqual(StrikeOutcome.DefenderDead, again.Outcome);
            Assert.IsFalse(again.Reward.Granted);
            Assert.IsFalse(again.UpdatesVitality);

            BugCombatant stuck = PvpFixtures.Dragonfly(1).WithStrikeCooldown(float.NaN);
            Assert.AreEqual(StrikeOutcome.Invalid, PvpFixtures.Strike(stuck, PvpFixtures.Moth(9)).Outcome);
            BugCombatant repaired = stuck.Tick(0.01f, PvpFixtures.Config);
            Assert.AreEqual(0f, repaired.StrikeCooldownRemaining);
            Assert.AreEqual(StrikeOutcome.Hit, PvpFixtures.Strike(repaired, PvpFixtures.Moth(9)).Outcome);

            BugCombatant unchanged = stuck.Tick(float.NaN, PvpFixtures.Config);
            Assert.IsNaN(unchanged.StrikeCooldownRemaining);
        }

        [Test]
        public void GrowthChangesStageWithoutHealing()
        {
            BugCombatant nymph = PvpFixtures.Nymph(2).WithVitality(12f);
            Assert.IsFalse(nymph.TryGrow(LifeStageId.Larva, 0, out _));
            Assert.IsTrue(nymph.TryGrow(LifeStageId.Adult, 1, out BugCombatant adult));
            Assert.AreEqual(LifeStageId.Adult, adult.Stage);
            Assert.AreEqual(1, adult.Instar);
            Assert.AreEqual(12f, adult.Vitality);
        }
    }
}
