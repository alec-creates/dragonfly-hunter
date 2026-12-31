using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class ArenaBuildModeTests
    {
        private const ulong Host = 0;
        private const ulong Guest = 1;

        private static readonly SpeciesId[] Species = { SpeciesId.Dragonfly, SpeciesId.Moth, SpeciesId.PrayingMantis };

        [Test]
        public void EverySpeciesHasSpeedStealthAndBrawlerPresetsThatAreLegalMarshBuilds()
        {
            foreach (SpeciesId species in Species)
            {
                IReadOnlyList<ArenaPreset> presets = ArenaPresets.For(species);
                Assert.AreEqual(3, presets.Count, species.ToString());
                Assert.AreEqual("Speed", presets[0].Name);
                Assert.AreEqual("Stealth", presets[1].Name);
                Assert.AreEqual("Brawler", presets[2].Name);
                for (int i = 0; i < presets.Count; i++)
                {
                    PartBuildResult result = ArenaPresets.Resolve(species, presets[i]);
                    Assert.IsTrue(result.IsValid, species + " " + presets[i].Name + " breaks the marsh rules");
                    Assert.IsFalse(string.IsNullOrEmpty(presets[i].Summary));
                    var worn = new List<string>();
                    result.Build.CopyPartIds(worn);
                    foreach (string id in presets[i].PartIds) CollectionAssert.Contains(worn, id);
                    Assert.AreEqual(i, ArenaPresets.IndexOf(species, worn));
                }
            }
        }

        [Test]
        public void PresetsAreDistinctSoEachIsARealChoice()
        {
            foreach (SpeciesId species in Species)
            {
                var seen = new HashSet<string>();
                foreach (ArenaPreset preset in ArenaPresets.For(species))
                    Assert.IsTrue(seen.Add(string.Join(",", preset.PartIds)), species + " has two identical presets");
            }
        }

        [Test]
        public void PresetsIsTheDefaultAndEveryoneJoinsOnTheFirstPreset()
        {
            var match = new ArenaMatch(new ArenaSettings(), 3);
            Assert.AreEqual(ArenaBuildMode.Presets, match.BuildMode);
            Join(match);
            Assert.AreEqual(0, PresetOf(match, Host, SpeciesId.Dragonfly));
            Assert.AreEqual(0, PresetOf(match, Guest, SpeciesId.PrayingMantis));
        }

        [Test]
        public void TheDraftKeepsItsPickPhase()
        {
            var match = new ArenaMatch(Draft(), 3);
            Assert.AreEqual(ArenaBuildMode.Draft, match.BuildMode);
            Join(match);
            Assert.IsTrue(match.TryStart());
            WinRound(match, Host);
            match.Tick(match.RoundResultSeconds);
            Assert.AreEqual(ArenaPhase.Picking, match.Phase);
            Assert.AreEqual(ArenaDeny.WrongBuildMode, match.TryChoosePreset(Guest, 1));
            Assert.AreEqual(ArenaDeny.WrongBuildMode, match.TrySetLoadout(Guest, new[] { "df_speedy_wings" }, out _));
        }

        [Test]
        public void SettingsCanStartTheMatchInAnotherMode()
        {
            var settings = new ArenaSettings(3, 90f, 15f, 4f, 2f, 3, 4, 9, ArenaTimeoutRule.HighestHealth, ArenaBuildMode.Normalized);
            Assert.AreEqual(ArenaBuildMode.Normalized, new ArenaMatch(settings, 1).BuildMode);
        }

        [Test]
        public void PresetsModeStartsOnTheFirstPresetAndLetsPlayersSwitchInTheLobby()
        {
            var match = new ArenaMatch(new ArenaSettings(), 3);
            Join(match);
            Assert.AreEqual(ArenaDeny.None, match.TrySetBuildMode(ArenaBuildMode.Presets));
            Assert.AreEqual(0, PresetOf(match, Host, SpeciesId.Dragonfly));

            Assert.AreEqual(ArenaDeny.None, match.TryChoosePreset(Guest, 2));
            Assert.AreEqual(2, PresetOf(match, Guest, SpeciesId.PrayingMantis));
            Assert.AreEqual(ArenaDeny.UnknownPreset, match.TryChoosePreset(Guest, 3));
            Assert.AreEqual(ArenaDeny.UnknownPreset, match.TryChoosePreset(Guest, -1));
            Assert.AreEqual(ArenaDeny.UnknownPlayer, match.TryChoosePreset(7, 0));

            // Changing species starts that species on its first preset.
            Assert.IsTrue(match.TrySetSpecies(Guest, SpeciesId.Dragonfly));
            Assert.AreEqual(0, PresetOf(match, Guest, SpeciesId.Dragonfly));
        }

        [Test]
        public void FixedBuildModesSkipThePickPhaseAndKeepTheBuildThroughTheMatchAndRematch()
        {
            var match = new ArenaMatch(new ArenaSettings(), 3);
            Join(match);
            match.TrySetBuildMode(ArenaBuildMode.Presets);
            match.TryChoosePreset(Host, 1);
            List<string> before = Ids(match, Host);

            Assert.IsTrue(match.TryStart());
            Assert.AreEqual(ArenaDeny.MatchInProgress, match.TryChoosePreset(Host, 2));
            Assert.AreEqual(ArenaDeny.MatchInProgress, match.TrySetBuildMode(ArenaBuildMode.Draft));
            int picks = 0;
            match.PickPhaseStarted += _ => picks++;

            WinRound(match, Host);
            match.Tick(match.RoundResultSeconds);
            Assert.AreEqual(ArenaPhase.Fighting, match.Phase, "no pick phase between rounds");
            Assert.AreEqual(2, match.Round);
            CollectionAssert.AreEqual(before, Ids(match, Host));

            WinRound(match, Host);
            match.Tick(match.RoundResultSeconds);
            WinRound(match, Host);
            Assert.AreEqual(ArenaPhase.Ended, match.Phase);
            Assert.AreEqual(0, picks);

            // After the match the build can change again, and the rematch keeps it.
            Assert.AreEqual(ArenaDeny.None, match.TryChoosePreset(Host, 2));
            match.Rematch();
            Assert.AreEqual(2, PresetOf(match, Host, SpeciesId.Dragonfly));
        }

        [Test]
        public void NormalizedModeAppliesTheMarshRulesWithEveryPartAvailable()
        {
            var match = new ArenaMatch(new ArenaSettings(), 3);
            Join(match);
            Assert.AreEqual(ArenaDeny.None, match.TrySetBuildMode(ArenaBuildMode.Normalized));
            CollectionAssert.AreEqual(Defaults(SpeciesId.Dragonfly), Ids(match, Host));

            // Razor Wings (3) + Snapping Jaws (2) fit the budget of 6; Gripping Legs (2) would make 7.
            ArenaDeny deny = match.TrySetLoadout(Host, new[] { "df_razor_wings", "df_snapping_jaws", "df_gripping_legs" },
                out PartBuildResult result);
            Assert.AreEqual(ArenaDeny.None, deny);
            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(result.HasIssue(PartBuildIssueKind.OverComplexity));
            List<string> worn = Ids(match, Host);
            CollectionAssert.Contains(worn, "df_razor_wings");
            CollectionAssert.Contains(worn, "df_snapping_jaws");
            CollectionAssert.DoesNotContain(worn, "df_gripping_legs");

            // Unlocks do not matter (a fresh account has none), but the foreign-part cap does.
            match.TrySetLoadout(Guest, new[] { "df_speedy_wings", "df_hawk_eyes", "mo_bark_camo" }, out result);
            Assert.IsTrue(result.HasIssue(PartBuildIssueKind.TooManyForeign));
            CollectionAssert.DoesNotContain(Ids(match, Guest), "mo_bark_camo");

            Assert.AreEqual(ArenaDeny.WrongBuildMode, match.TryChoosePreset(Host, 0));
        }

        [Test]
        public void SwitchingModeResetsEveryBuildToTheNewModesStart()
        {
            var match = new ArenaMatch(new ArenaSettings(), 3);
            Join(match);
            match.TrySetBuildMode(ArenaBuildMode.Normalized);
            match.TrySetLoadout(Host, new[] { "df_speedy_wings" }, out _);
            match.TrySetBuildMode(ArenaBuildMode.Draft);
            CollectionAssert.AreEqual(Defaults(SpeciesId.Dragonfly), Ids(match, Host));
            match.TrySetBuildMode(ArenaBuildMode.Presets);
            Assert.AreEqual(0, PresetOf(match, Host, SpeciesId.Dragonfly));
        }

        [Test]
        public void TheDraftStillResetsToDefaultsOnRematch()
        {
            var match = new ArenaMatch(Draft(), 3);
            Join(match);
            match.TryStart();
            WinRound(match, Host);
            match.Tick(match.RoundResultSeconds);
            var offer = new List<string>();
            match.CopyOffer(Host, offer);
            match.TryPick(Host, offer[0]);
            CollectionAssert.Contains(Ids(match, Host), offer[0]);
            match.Rematch();
            CollectionAssert.AreEqual(Defaults(SpeciesId.Dragonfly), Ids(match, Host));
        }

        private static ArenaSettings Draft() =>
            new ArenaSettings(3, 90f, 15f, 4f, 2f, 3, 4, 9, ArenaTimeoutRule.HighestHealth, ArenaBuildMode.Draft);

        private static void Join(ArenaMatch match)
        {
            Assert.IsTrue(match.TryJoin(Host, SpeciesId.Dragonfly));
            Assert.IsTrue(match.TryJoin(Guest, SpeciesId.PrayingMantis));
        }

        private static void WinRound(ArenaMatch match, ulong winner)
        {
            match.Tick(match.SpawnProtectionSeconds + 0.01f);
            Assert.IsTrue(match.TryRecordKill(winner, winner == Host ? Guest : Host).Applied);
        }

        private static List<string> Ids(ArenaMatch match, ulong player)
        {
            var ids = new List<string>();
            Assert.IsTrue(match.CopyBuildIds(player, ids));
            return ids;
        }

        private static int PresetOf(ArenaMatch match, ulong player, SpeciesId species) => ArenaPresets.IndexOf(species, Ids(match, player));

        private static List<string> Defaults(SpeciesId species)
        {
            var ids = new List<string>();
            PartsEvolutionService.DefaultBuild(species).CopyPartIds(ids);
            return ids;
        }
    }
}
