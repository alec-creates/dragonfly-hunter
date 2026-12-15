using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>A marsh that gives the moth a weak bite back at what hunts it (the game's species profiles do).</summary>
    public class MothBiteBackTests
    {
        private static PvpCombatConfig MothBitesBack(float damage = 20f, float range = 1.8f)
        {
            PvpCombatConfig config = PvpCombatConfig.CreateDefault();
            SpeciesCombatTuning moth = config.TuningFor(SpeciesId.Moth);
            moth.TryGetStage(LifeStageId.Larva, out StageCombatTuning larva);
            moth.TryGetStage(LifeStageId.Adult, out StageCombatTuning adult);
            var stages = new[]
            {
                larva,
                new StageCombatTuning(LifeStageId.Adult, adult.MaxVitality, damage, 0.55f, range, adult.SizePower),
            };
            return config.WithTuning(new SpeciesCombatTuning(SpeciesId.Moth, false, stages, moth.Counterplay, true));
        }

        private static BugCombatant Ready(SpeciesId species, int id, PvpCombatConfig config) =>
            BugCombatant.Hatch(id, 0, species, LifeStageId.Adult, true, config, 0).WithSpawnProtection(0f);

        [Test]
        public void DefaultMarshStillHasNoMothBite()
        {
            Assert.IsFalse(PvpFixtures.Config.TuningFor(SpeciesId.Moth).BitesBack);
            Assert.IsFalse(PvpStrikeRules.IsLegalMatchup(SpeciesId.Moth, SpeciesId.Dragonfly, PvpFixtures.Config));
        }

        [Test]
        public void MothBitesBackAtWhatHuntsItButNotAtOtherMoths()
        {
            PvpCombatConfig config = MothBitesBack();
            Assert.IsTrue(PvpStrikeRules.IsLegalMatchup(SpeciesId.Moth, SpeciesId.Dragonfly, config));
            Assert.IsTrue(PvpStrikeRules.IsLegalMatchup(SpeciesId.Moth, SpeciesId.PrayingMantis, config));
            Assert.IsFalse(PvpStrikeRules.IsLegalMatchup(SpeciesId.Moth, SpeciesId.Moth, config));
            Assert.IsTrue(PvpStrikeRules.IsLegalMatchup(SpeciesId.Dragonfly, SpeciesId.Moth, config), "The hunter's side is unchanged.");
        }

        [Test]
        public void MothBiteIsWeakAndShort()
        {
            PvpCombatConfig config = MothBitesBack();
            BugCombatant moth = Ready(SpeciesId.Moth, 1, config);
            BugCombatant dragon = Ready(SpeciesId.Dragonfly, 2, config);

            BugStrikeResult nip = PvpStrikeRules.Resolve(moth, dragon, 1f, 1f, config);
            Assert.AreEqual(StrikeOutcome.Hit, nip.Outcome);
            BugStrikeResult bite = PvpStrikeRules.Resolve(dragon, moth, 1f, 1f, config);
            Assert.Greater(bite.Damage, nip.Damage * 3f, "A dragonfly bite is several moth bites.");
            Assert.Greater(dragon.Vitality / nip.Damage, 6f, "Trading bites loses: a moth needs many.");

            Assert.AreEqual(StrikeOutcome.OutOfRange, PvpStrikeRules.Resolve(moth, dragon, 2.5f, 1f, config).Outcome);
        }

        [Test]
        public void LarvaStillCannotBite()
        {
            PvpCombatConfig config = MothBitesBack();
            BugCombatant larva = BugCombatant.Hatch(1, 0, SpeciesId.Moth, LifeStageId.Larva, true, config, 0).WithSpawnProtection(0f);
            BugCombatant dragon = Ready(SpeciesId.Dragonfly, 2, config);
            BugStrikeResult result = PvpStrikeRules.Resolve(larva, dragon, 0.5f, 1f, config);
            Assert.IsFalse(result.Landed, "A larva has no reach and no damage: " + result.Outcome);
            Assert.AreEqual(0f, result.Damage);
        }
    }
}
