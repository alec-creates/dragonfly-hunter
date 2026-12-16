using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PartCombatTests
    {
        [Test]
        public void DefaultPartsLeaveTheBiteAsTuned()
        {
            foreach (SpeciesId species in new[] { SpeciesId.Dragonfly, SpeciesId.Moth, SpeciesId.PrayingMantis })
            {
                PartStrikeScale scale = PartStrikeScale.For(PartsEvolutionService.DefaultBuild(species), false);
                Assert.AreEqual(1f, scale.Damage, 1e-5f, species.ToString());
                Assert.AreEqual(1f, scale.Reach, 1e-5f, species.ToString());
            }
            Assert.AreEqual(1f, PartStrikeScale.For(null, true).Damage);
        }

        [Test]
        public void MouthPartsChangeBiteDamageAgainstTheSpeciesDefault()
        {
            // Crushing Mandibles (+20%) in place of Hunter Jaws (+10%).
            Assert.AreEqual(1.2f / 1.1f, PartStrikeScale.For(Build(SpeciesId.Dragonfly, "ma_crushing_mandibles"), false).Damage, 1e-4f);
            // Hunter Jaws on a Moth replace the Coiled Proboscis's weak bite (-15%).
            Assert.AreEqual(1.1f / 0.85f, PartStrikeScale.For(Build(SpeciesId.Moth, "df_hunter_jaws"), false).Damage, 1e-4f);
        }

        [Test]
        public void SnappingJawsHitHarderOnlyOnTheFirstBiteAfterADart()
        {
            PartBuild build = Build(SpeciesId.Dragonfly, "df_snapping_jaws");
            float plain = PartStrikeScale.For(build, false).Damage;
            float afterDart = PartStrikeScale.For(build, true).Damage;
            Assert.AreEqual(1.15f / 1.1f, afterDart, 1e-4f);
            Assert.Less(plain, afterDart);
        }

        [Test]
        public void ForelegsStretchStrikeReach()
        {
            // Raptorial Forelegs (+16%) in place of the mantis's Grasping Forelegs (+12%).
            Assert.AreEqual(1.16f / 1.12f, PartStrikeScale.For(Build(SpeciesId.PrayingMantis, "ma_raptorial_forelegs"), false).Reach, 1e-4f);
            Assert.AreEqual(1.16f, PartStrikeScale.For(Build(SpeciesId.Dragonfly, "ma_raptorial_forelegs"), false).Reach, 1e-4f);
        }

        [Test]
        public void TheScaleIsAppliedToRangeAndDamageByTheStrikeRules()
        {
            PvpFixtures.Config.TuningFor(SpeciesId.Dragonfly).TryGetStage(LifeStageId.Adult, out StageCombatTuning stage);
            BugCombatant a = PvpFixtures.Dragonfly(1, true, 1);
            BugCombatant d = PvpFixtures.Dragonfly(2, true, 2);
            float justOut = stage.StrikeRange * 1.1f;

            Assert.AreEqual(StrikeOutcome.OutOfRange, PvpStrikeRules.Resolve(a, d, justOut, 1f, PvpFixtures.Config).Outcome);
            BugStrikeResult reached = PvpStrikeRules.Resolve(a, d, justOut, 1f, PvpFixtures.Config, new PartStrikeScale(1f, 1.2f));
            Assert.IsTrue(reached.Landed, reached.Outcome.ToString());

            float plain = PvpStrikeRules.Resolve(a, d, 1f, 1f, PvpFixtures.Config).Damage;
            float harder = PvpStrikeRules.Resolve(a, d, 1f, 1f, PvpFixtures.Config, new PartStrikeScale(1.1f, 1f)).Damage;
            Assume.That(plain * 1.1f < d.Vitality, "the bite must not be capped by vitality for this check");
            Assert.AreEqual(plain * 1.1f, harder, 1e-4f);

            // An all-zero scale (a struct nobody filled in) changes nothing.
            Assert.AreEqual(plain, PvpStrikeRules.Resolve(a, d, 1f, 1f, PvpFixtures.Config, default).Damage, 1e-5f);
        }

        [Test]
        public void TheScaleIsClampedAgainstBadValues()
        {
            var bad = new PartStrikeScale(float.NaN, 100f);
            Assert.AreEqual(1f, bad.Damage);
            Assert.AreEqual(PartStrikeScale.Max, bad.Reach);
        }

        [Test]
        public void AfterDartBiteCountsOncePerDartAndOnlyForAWhile()
        {
            var bite = new AfterDartBite();
            Assert.IsFalse(bite.Ready);
            bite.Tick(0.1f, true);
            Assert.IsTrue(bite.Ready, "a bite during the dart counts");
            bite.Tick(PartsEvolutionRules.AfterDartWindowSeconds * 0.5f, false);
            Assert.IsTrue(bite.Consume());
            Assert.IsFalse(bite.Ready, "only the first bite");
            Assert.IsFalse(bite.Consume());

            bite.Tick(0.1f, true);
            bite.Tick(PartsEvolutionRules.AfterDartWindowSeconds + 0.1f, false);
            Assert.IsFalse(bite.Consume(), "too long after the dart");
        }

        [Test]
        public void ScaleDustDropsWhenHitThenWaitsItsCooldown()
        {
            var trigger = new ScaleDustTrigger();
            Assert.IsFalse(trigger.TryTrigger(PartsEvolutionService.DefaultBuild(SpeciesId.Moth), out _), "only Scale Dust Legs");

            PartBuild own = Build(SpeciesId.Moth, "mo_scale_dust_legs");
            Assert.IsTrue(trigger.TryTrigger(own, out float seconds));
            Assert.AreEqual(2f, seconds, 1e-5f);
            Assert.IsFalse(trigger.TryTrigger(own, out _), "cooling down");
            trigger.Tick(PartsEvolutionRules.ScaleDustCooldownSeconds - 0.1f);
            Assert.IsFalse(trigger.TryTrigger(own, out _));
            trigger.Tick(0.2f);
            Assert.IsTrue(trigger.TryTrigger(own, out _));

            var foreign = new ScaleDustTrigger();
            Assert.IsTrue(foreign.TryTrigger(Build(SpeciesId.Dragonfly, "mo_scale_dust_legs"), out float shorter));
            Assert.AreEqual(2f * PartsEvolutionRules.ForeignAbilityStrength, shorter, 1e-5f);
        }

        [Test]
        public void HunterJawsOnAMothCannotDrinkNectar()
        {
            Assert.IsTrue(PartsEvolutionRules.CanDrinkNectar(PartsEvolutionService.DefaultBuild(SpeciesId.Moth)));
            Assert.IsTrue(PartsEvolutionRules.CanDrinkNectar(Build(SpeciesId.Moth, "mo_long_proboscis")));
            Assert.IsFalse(PartsEvolutionRules.CanDrinkNectar(Build(SpeciesId.Moth, "df_hunter_jaws")));
            Assert.IsTrue(PartsEvolutionRules.CanDrinkNectar(null));
        }

        private static PartBuild Build(SpeciesId species, params string[] ids)
        {
            PartBuildResult result = ArenaMatch.NormalizedBuild(species, ids);
            Assert.IsTrue(result.IsValid, string.Join(",", ids));
            return result.Build;
        }
    }
}
