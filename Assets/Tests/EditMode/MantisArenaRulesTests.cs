using DragonflyHunter.Core;
using NUnit.Framework;
using static DragonflyHunter.Tests.EditMode.MantisTestSupport;

namespace DragonflyHunter.Tests.EditMode
{
    public class MantisArenaRulesTests
    {
        private static readonly PvpCombatConfig Arena = MantisArenaRules.Apply(PvpFixtures.Config, Tuning);

        [Test]
        public void DragonflyAndMothBiteBackAMantisOnlyInTheArenaConfig()
        {
            PvpCombatConfig plain = PvpFixtures.Config;
            Assert.IsFalse(PvpStrikeRules.IsLegalMatchup(SpeciesId.Dragonfly, SpeciesId.PrayingMantis, plain));
            Assert.IsFalse(PvpStrikeRules.IsLegalMatchup(SpeciesId.Moth, SpeciesId.PrayingMantis, plain));
            Assert.IsTrue(PvpStrikeRules.IsLegalMatchup(SpeciesId.Dragonfly, SpeciesId.PrayingMantis, Arena));
            Assert.IsTrue(PvpStrikeRules.IsLegalMatchup(SpeciesId.Moth, SpeciesId.PrayingMantis, Arena));
        }

        [Test]
        public void ExistingRelationsAreUnchanged()
        {
            foreach (SpeciesId a in new[] { SpeciesId.Dragonfly, SpeciesId.Moth, SpeciesId.PrayingMantis })
            foreach (SpeciesId d in new[] { SpeciesId.Dragonfly, SpeciesId.Moth, SpeciesId.PrayingMantis })
            {
                bool before = PvpStrikeRules.IsLegalMatchup(a, d, PvpFixtures.Config);
                bool after = PvpStrikeRules.IsLegalMatchup(a, d, Arena);
                if (before) Assert.IsTrue(after, a + " on " + d + " stays legal.");
            }
            Assert.IsTrue(PvpStrikeRules.IsLegalMatchup(SpeciesId.Dragonfly, SpeciesId.Dragonfly, Arena), "Dragonflies stay cannibals.");
            Assert.IsFalse(PvpStrikeRules.IsLegalMatchup(SpeciesId.PrayingMantis, SpeciesId.PrayingMantis, Arena), "Mantises do not eat their own.");
            Assert.IsFalse(PvpStrikeRules.IsLegalMatchup(SpeciesId.Moth, SpeciesId.Moth, Arena));
            Assert.IsTrue(PvpStrikeRules.IsLegalMatchup(SpeciesId.PrayingMantis, SpeciesId.Dragonfly, Arena));
            Assert.IsTrue(PvpStrikeRules.IsLegalMatchup(SpeciesId.Dragonfly, SpeciesId.Moth, Arena));
            Assert.IsFalse(PvpStrikeRules.IsLegalMatchup(SpeciesId.Moth, SpeciesId.Dragonfly, PvpFixtures.Config), "Moth bite-back toward a dragonfly is the marsh's own row, not this rule's.");
        }

        [Test]
        public void ApplyDoesNotMutateTheInputAndKeepsOtherRows()
        {
            Assert.IsFalse(PvpFixtures.Config.TuningFor(SpeciesId.Dragonfly).BitesBack);
            Assert.IsTrue(Arena.TuningFor(SpeciesId.Dragonfly).AllowsCannibalism);
            PvpCombatConfig source = PvpFixtures.Config;
            Assert.AreEqual(source.SpawnProtectionSeconds, Arena.SpawnProtectionSeconds);
            Assert.AreEqual(source.MaxEscapeChance, Arena.MaxEscapeChance);
            source.TuningFor(SpeciesId.Dragonfly).TryGetStage(LifeStageId.Adult, out StageCombatTuning before);
            Arena.TuningFor(SpeciesId.Dragonfly).TryGetStage(LifeStageId.Adult, out StageCombatTuning after);
            Assert.AreEqual(before.AttackDamage, after.AttackDamage);
            Assert.AreEqual(before.MaxVitality, after.MaxVitality);
            Assert.AreEqual(source.TuningFor(SpeciesId.Dragonfly).Counterplay.MaxFleeStamina,
                Arena.TuningFor(SpeciesId.Dragonfly).Counterplay.MaxFleeStamina);
        }

        [Test]
        public void MantisAdultRowTakesTheTuningNumbers()
        {
            var tuned = Tuning.WithArena(new MantisArenaTuning(150f, 6f, 50f, 2.5f, 3f));
            PvpCombatConfig config = MantisArenaRules.Apply(PvpFixtures.Config, tuned);
            Assert.IsTrue(config.TuningFor(SpeciesId.PrayingMantis).TryGetStage(LifeStageId.Adult, out StageCombatTuning adult));
            Assert.AreEqual(150f, adult.MaxVitality);
            Assert.AreEqual(6f, adult.SizePower);
            Assert.AreEqual(50f, adult.AttackDamage);
            Assert.AreEqual(2.5f, adult.StrikeCooldown);
            Assert.AreEqual(3f, adult.StrikeRange);
            Assert.IsFalse(config.TuningFor(SpeciesId.PrayingMantis).AllowsCannibalism);

            Arena.TuningFor(SpeciesId.PrayingMantis).TryGetStage(LifeStageId.Adult, out StageCombatTuning defaults);
            Assert.AreEqual(SpeciesCombatTuning.MantisAdultVitality, defaults.MaxVitality);
            Assert.AreEqual(SpeciesCombatTuning.MantisAdultSize, defaults.SizePower);
            Arena.TuningFor(SpeciesId.PrayingMantis).TryGetStage(LifeStageId.Nymph, out StageCombatTuning nymph);
            Assert.AreEqual(SpeciesCombatTuning.MantisNymphVitality, nymph.MaxVitality, "Other stages are left alone.");
        }

        [Test]
        public void ApplyRejectsNulls()
        {
            Assert.Throws<System.ArgumentNullException>(() => MantisArenaRules.Apply(null, Tuning));
            Assert.Throws<System.ArgumentNullException>(() => MantisArenaRules.Apply(PvpFixtures.Config, null));
        }

        [Test]
        public void ADragonflyActuallyHurtsAMantisInTheArenaButNotWithoutIt()
        {
            BugCombatant dragonfly = PvpFixtures.Dragonfly(1);
            BugCombatant mantis = PvpFixtures.Mantis(4);
            Assert.AreEqual(StrikeOutcome.IllegalMatchup, PvpStrikeRules.Resolve(dragonfly, mantis, 1f, 1f, PvpFixtures.Config).Outcome);
            BugStrikeResult hit = PvpStrikeRules.Resolve(dragonfly, mantis, 1f, 1f, Arena);
            Assert.AreEqual(StrikeOutcome.Hit, hit.Outcome);
            Assert.Greater(hit.Damage, 0f);
        }

        [Test]
        public void ADefaultGrabCannotOneShotAFullHealthDragonflyOrMoth()
        {
            foreach (BugCombatant victim in new[] { PvpFixtures.Dragonfly(1), PvpFixtures.Moth(3) })
            {
                MantisGrab grab = GrabWith(DefaultMantis);
                WindUp(grab);
                float total = grab.Resolve(PvpFixtures.Mantis(4), victim, 1.5f, Arena).LatchDamage + RunHold(grab);
                Assert.Less(total, victim.Vitality, victim.Species.ToString());
            }
        }

        [Test]
        public void ARaptorialGrabCannotOneShotADragonfly()
        {
            MantisGrab grab = GrabWith(Build(SpeciesId.PrayingMantis, Raptorial));
            WindUp(grab);
            BugCombatant dragonfly = PvpFixtures.Dragonfly(1);
            float total = grab.Resolve(PvpFixtures.Mantis(4), dragonfly, 1.5f, Arena).LatchDamage + RunHold(grab);
            Assert.Less(total, dragonfly.Vitality);
            Assert.Greater(total, dragonfly.Vitality * 0.5f, "It still hurts.");
        }

        [Test]
        public void ADragonflyOutBitesAMantisThatCannotAmbush()
        {
            BugCombatant dragonfly = PvpFixtures.Dragonfly(1);
            BugCombatant mantis = PvpFixtures.Mantis(4);
            Assert.AreEqual(StrikeOutcome.AmbushRequired, PvpStrikeRules.Resolve(mantis, dragonfly, 1f, 1f, Arena).Outcome,
                "A mantis that has lost its cover cannot bite back.");

            int dragonflyHits = MantisArenaRules.HitsToKill(Arena, dragonfly, mantis);
            int mantisHits = MantisArenaRules.HitsToKill(Arena, mantis, dragonfly);
            Assert.AreEqual(6, dragonflyHits);
            Assert.AreEqual(2, mantisHits, "A full-cover mantis needs two landed bites, so one ambush bite never kills.");
            Assert.AreEqual(5 * 0.7f, MantisArenaRules.SecondsToKill(Arena, dragonfly, mantis), 1e-4f);
            Assert.Less(PvpStrikeRules.LandedDamage(Arena, mantis, dragonfly), dragonfly.Vitality);
        }

        [Test]
        public void HitsToKillIsMinusOneWhenABiteDoesNothing()
        {
            Assert.AreEqual(-1, MantisArenaRules.HitsToKill(Arena, PvpFixtures.Moth(3), PvpFixtures.Mantis(4)),
                "The default moth row has no bite; the marsh's combat profile supplies one.");
            Assert.AreEqual(-1f, MantisArenaRules.SecondsToKill(Arena, PvpFixtures.Moth(3), PvpFixtures.Mantis(4)));
        }

        [Test]
        public void EscapeBalanceAcrossMashDashAndDust()
        {
            // Mash: possible inside a 1 s raptorial hold at 8 presses a second, and inside the default 0.5 s hold, which takes half as many.
            MantisGrab raptorial = Holding(Build(SpeciesId.PrayingMantis, Raptorial));
            for (int i = 0; i < 8 && raptorial.IsHolding; i++)
            {
                raptorial.RegisterMash();
                raptorial.Tick(0.125f);
            }
            Assert.AreEqual(MantisGrabRelease.MashEscape, raptorial.LastRelease);

            MantisGrab grasping = Holding(DefaultMantis);
            for (int i = 0; i < 8 && grasping.IsHolding; i++)
            {
                grasping.RegisterMash();
                grasping.Tick(0.125f);
            }
            Assert.AreEqual(MantisGrabRelease.MashEscape, grasping.LastRelease);

            MantisGrab dashed = Holding(DefaultMantis);
            dashed.RegisterDash();
            Assert.AreEqual(MantisGrabRelease.DashEscape, dashed.LastRelease);

            MantisGrab dusted = Holding(Build(SpeciesId.PrayingMantis, Raptorial));
            dusted.BreakByDust();
            Assert.AreEqual(MantisGrabRelease.DustBurst, dusted.LastRelease);
        }
    }
}
