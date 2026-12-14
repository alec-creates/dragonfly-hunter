using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PvpCombatConfigTests
    {
        [Test]
        public void DefaultsCoverEveryStageAndOnlyDragonfliesCannibalize()
        {
            PvpCombatConfig config = PvpCombatConfig.CreateDefault();

            for (int i = 0; i < SpeciesCatalog.Count; i++)
            {
                SpeciesId species = (SpeciesId)i;
                SpeciesCombatTuning tuning = config.TuningFor(species);
                SpeciesDefinition definition = SpeciesCatalog.Get(species);

                Assert.AreEqual(species, tuning.Species);
                Assert.AreEqual(species == SpeciesId.Dragonfly, tuning.AllowsCannibalism);
                Assert.AreEqual(definition.LifeStages.Length, CountStages(tuning, definition));

                for (int s = 0; s < definition.LifeStages.Length; s++)
                {
                    Assert.IsTrue(tuning.TryGetStage(definition.LifeStages[s], out StageCombatTuning stage));
                    Assert.Greater(stage.MaxVitality, 0f);
                    Assert.Greater(stage.SizePower, 0f);
                }
            }

            SpeciesCombatTuning dragonfly = config.TuningFor(SpeciesId.Dragonfly);
            Assert.IsTrue(dragonfly.TryGetStage(LifeStageId.Adult, out StageCombatTuning adult));
            Assert.AreEqual(NpcSpeciesProfile.Get(SpeciesId.Dragonfly).AggroRadius, adult.StrikeRange);
            Assert.AreEqual(SpeciesCombatTuning.DragonflyAdultDamage, adult.AttackDamage);
            Assert.AreEqual(SpeciesCombatTuning.DragonflyAdultVitality, adult.MaxVitality);
            Assert.IsTrue(dragonfly.TryGetStage(LifeStageId.Nymph, out StageCombatTuning nymph));
            Assert.AreEqual(SpeciesCombatTuning.DragonflyNymphRange, nymph.StrikeRange);

            SpeciesCombatTuning mantis = config.TuningFor(SpeciesId.PrayingMantis);
            Assert.IsTrue(mantis.TryGetStage(LifeStageId.Adult, out StageCombatTuning mantisAdult));
            Assert.AreEqual(MantisRules.LungeCooldown, mantisAdult.StrikeCooldown);
            Assert.AreEqual(MantisRules.LungeRange, mantisAdult.StrikeRange);
            Assert.IsTrue(mantis.TryGetStage(LifeStageId.Nymph, out StageCombatTuning mantisNymph));
            Assert.AreEqual(MantisRules.LungeCooldown, mantisNymph.StrikeCooldown);
            Assert.AreEqual(MantisRules.LungeRange, mantisNymph.StrikeRange);

            SpeciesCombatTuning moth = config.TuningFor(SpeciesId.Moth);
            Assert.IsTrue(moth.TryGetStage(LifeStageId.Adult, out StageCombatTuning mothAdult));
            Assert.AreEqual(0f, mothAdult.AttackDamage);
            Assert.Less(moth.Counterplay.FleeDamageMultiplier, dragonfly.Counterplay.FleeDamageMultiplier);

            Assert.Greater(config.PlayerKillEcoPoints, config.NpcKillEcoPoints);
            Assert.Greater(config.PlayerHungerFraction, config.NpcHungerFraction);
            Assert.AreEqual(PvpCombatConfig.DefaultPlayerKillEcoPoints, config.PlayerKillEcoPoints);
            Assert.AreEqual(PvpCombatConfig.DefaultNpcKillEcoPoints, config.NpcKillEcoPoints);
            Assert.AreEqual(PvpCombatConfig.DefaultPlayerHungerFraction, config.PlayerHungerFraction);
            Assert.AreEqual(PvpCombatConfig.DefaultNpcHungerFraction, config.NpcHungerFraction);
            Assert.AreEqual(PvpCombatConfig.DefaultSpawnProtectionSeconds, config.SpawnProtectionSeconds);
            Assert.AreEqual(LifeEssenceRules.MaxCountedEggs, LifeScoreConfig.DefaultMaxCountedEggs);
        }

        [Test]
        public void ConfigCopiesTheCallerArray()
        {
            SpeciesCombatTuning[] tunings = PvpFixtures.CopyTunings();
            PvpCombatConfig config = new PvpCombatConfig(tunings);

            tunings[(int)SpeciesId.Dragonfly] = tunings[(int)SpeciesId.Moth];

            Assert.AreEqual(SpeciesId.Dragonfly, config.TuningFor(SpeciesId.Dragonfly).Species);
            Assert.IsTrue(config.TuningFor(SpeciesId.Dragonfly).AllowsCannibalism);
        }

        [Test]
        public void RejectsAHunterThatCannotBite()
        {
            StageCombatTuning larva = new StageCombatTuning(LifeStageId.Larva, 40f, 0f, 0f, 0f, 1.1f);
            StageCombatTuning adult = new StageCombatTuning(LifeStageId.Adult, 64f, 0f, 0f, 0f, 2.6f);

            Assert.Throws<ArgumentException>(() => new SpeciesCombatTuning(
                SpeciesId.Moth,
                true,
                new[] { larva, adult },
                PreyCounterplayTuning.None()));
        }

        [Test]
        public void RejectsNegativeVitalityAndInvertedRewards()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new StageCombatTuning(LifeStageId.Adult, -1f, 1f, 1f, 1f, 1f));

            SpeciesCombatTuning[] tunings = PvpFixtures.CopyTunings();
            Assert.Throws<ArgumentException>(() => new PvpCombatConfig(
                tunings,
                PvpCombatConfig.DefaultSpawnProtectionSeconds,
                PvpCombatConfig.DefaultInstarPower,
                PvpCombatConfig.DefaultMinDamageMultiplier,
                PvpCombatConfig.DefaultMaxDamageMultiplier,
                PvpCombatConfig.DefaultBaseEscapeChance,
                PvpCombatConfig.DefaultEscapeChancePerDisadvantage,
                PvpCombatConfig.DefaultMaxEscapeChance,
                PvpCombatConfig.DefaultPlayerHungerFraction,
                PvpCombatConfig.DefaultNpcHungerFraction,
                1,
                PvpCombatConfig.DefaultNpcKillEcoPoints,
                PvpCombatConfig.DefaultAssistWindowSeconds,
                PvpCombatConfig.DefaultAssistMinShare,
                PvpCombatConfig.DefaultAssistFraction));
        }

        [Test]
        public void RejectsBrokenBands()
        {
            Assert.Throws<ArgumentNullException>(() => new PvpCombatConfig(null));
            Assert.Throws<ArgumentException>(() => new PvpCombatConfig(new SpeciesCombatTuning[1]));

            SpeciesCombatTuning[] swapped = PvpFixtures.CopyTunings();
            swapped[(int)SpeciesId.Dragonfly] = swapped[(int)SpeciesId.Moth];
            Assert.Throws<ArgumentException>(() => new PvpCombatConfig(swapped));

            Assert.Throws<ArgumentOutOfRangeException>(() => new PreyCounterplayTuning(
                0f, 0f, 0f, 1f, 0.2f, 0.2f, 0f, 0f));
            Assert.Throws<ArgumentException>(() => new PreyCounterplayTuning(
                0.5f, 0.5f, 0.2f, 1f, 0.4f, 0.2f, 0.5f, 0.1f));
            Assert.Throws<ArgumentException>(() => new PreyCounterplayTuning(
                0f, 0f, 0f, 1f, 0f, 0.2f, 0.5f, 0f));

            Assert.Throws<ArgumentException>(() => new LifeScoreConfig(
                12f, 15, 2, 5, 4, 1, 4, 40f, 6, 50f, 3, 3, 8));
        }

        private static int CountStages(SpeciesCombatTuning tuning, SpeciesDefinition definition)
        {
            int count = 0;
            for (int i = 0; i < definition.LifeStages.Length; i++)
            {
                if (tuning.TryGetStage(definition.LifeStages[i], out _)) count++;
            }
            return count;
        }
    }
}
