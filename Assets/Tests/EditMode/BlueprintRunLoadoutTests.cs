using System;
using System.Collections.Generic;
using System.IO;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class BlueprintRunLoadoutTests
    {
        private string root;
        private CreatureBuildStore store;

        // Indexed by SpeciesId: Dragonfly, Moth, PrayingMantis.
        private static UnlockClaim Claim(int dragonfly, int moth = 0, int mantis = 0) => new UnlockClaim(new[] { dragonfly, moth, mantis });

        private static readonly string[] DefaultSlots = Array.Empty<string>();

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "dh-run-loadout-" + Guid.NewGuid().ToString("N"));
            store = new CreatureBuildStore(root);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        private static CreatureBlueprint Speedster(string name = "Speedster")
        {
            CreatureBlueprint b = CreatureTemplate.Create(SpeciesId.Dragonfly);
            b.Name = name;
            b.BodyPatternId = "df_iridescent_veins";
            Assert.IsTrue(b.AddAttachment(new PartAttachment("df_speedy_wings", 0.6f, 75f, true)));
            Assert.IsTrue(b.AddAttachment(new PartAttachment("df_hawk_eyes", 0.92f, 45f, true)));
            Assert.IsTrue(b.AddAttachment(new PartAttachment("df_snapping_jaws", 0.98f, 180f, false)));
            Assert.IsTrue(b.AddAttachment(new PartAttachment("df_basket_legs", 0.7f, 120f, true)));
            return b;
        }

        private static List<string> Ids(PartBuild build)
        {
            var ids = new List<string>();
            build.CopyPartIds(ids);
            return ids;
        }

        private static void AssertSameStats(PartBuild expected, PartBuild actual)
        {
            CollectionAssert.AreEqual(Ids(expected), Ids(actual));
            Assert.AreEqual(expected.Abilities, actual.Abilities);
            Assert.AreEqual(expected.Drawbacks, actual.Drawbacks);
            Assert.AreEqual(expected.ExtraEggs, actual.ExtraEggs);
            Assert.AreEqual(expected.TotalComplexity, actual.TotalComplexity);
            foreach (Stat stat in Enum.GetValues(typeof(Stat)))
                Assert.AreEqual(expected.StatMultiplier(stat), actual.StatMultiplier(stat), 1e-6f, stat.ToString());
        }

        /// <summary>What the host does with a spawn request (MarshPlayerSpawner.Spawn): split the wire ids, parse the claim, check.</summary>
        private static LoadoutVerdict HostCheck(SpeciesId species, PartBuild sent, UnlockClaim claim) =>
            LoadoutCheck.Check(species, string.Join(",", Ids(sent)).Split(','), UnlockClaim.Parse(claim.Write()));

        /// <summary>What every other machine resolves for display (PartBuildSync.Validate): the checked ids, all trusted.</summary>
        private static PartBuild ClientView(SpeciesId species, PartBuild replicated)
        {
            List<string> ids = Ids(replicated);
            var trusted = new AccountProgressionData();
            trusted.UnlockedPartIds.AddRange(ids);
            return new PartsEvolutionService(trusted).Resolve(species, ids).Build;
        }

        private static byte[] Snapshot(string path) => File.ReadAllBytes(path);

        // ---------- Selection and persistence ----------

        [Test]
        public void Options_ListDefaultFirstThenOnlyThisSpeciesBuilds()
        {
            store.Save(Speedster("Zip"));
            store.Save(Speedster("Arrow"));
            CreatureBlueprint moth = CreatureTemplate.Create(SpeciesId.Moth);
            moth.Name = "Dusty";
            store.Save(moth);
            File.WriteAllText(Path.Combine(root, "Broken.json"), "{ not json");

            List<BlueprintLoadoutOption> options = BlueprintRunLoadout.Options(store, SpeciesId.Dragonfly, DefaultSlots, Claim(1));

            Assert.AreEqual(3, options.Count);
            Assert.IsTrue(options[0].IsDefault);
            Assert.AreEqual(BlueprintRunLoadout.DefaultName, options[0].Name);
            Assert.AreEqual("Arrow", options[1].Key);
            Assert.AreEqual("Zip", options[2].Key);
            Assert.AreEqual(7, options[1].PartCount, "mirrored pairs count both copies");
            CollectionAssert.AreEqual(Ids(PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly)), Ids(options[0].Build));
        }

        [Test]
        public void Select_RemembersTheLastPickPerSpecies()
        {
            store.Save(Speedster());
            CreatureBlueprint mantis = CreatureTemplate.Create(SpeciesId.PrayingMantis);
            mantis.Name = "Reed Ghost";
            store.Save(mantis);

            Assert.AreEqual("", BlueprintRunLoadout.SelectedKey(store, SpeciesId.Dragonfly));
            Assert.IsTrue(BlueprintRunLoadout.Select(store, SpeciesId.Dragonfly, "Speedster"));
            Assert.IsTrue(BlueprintRunLoadout.Select(store, SpeciesId.PrayingMantis, "Reed Ghost"));

            // A fresh store on the same folder is a restart: the picks are still there, one per species.
            var reopened = new CreatureBuildStore(root);
            Assert.AreEqual("Speedster", BlueprintRunLoadout.SelectedKey(reopened, SpeciesId.Dragonfly));
            Assert.AreEqual("Reed Ghost", BlueprintRunLoadout.SelectedKey(reopened, SpeciesId.PrayingMantis));
            Assert.AreEqual("", BlueprintRunLoadout.SelectedKey(reopened, SpeciesId.Moth));

            Assert.IsTrue(BlueprintRunLoadout.Select(reopened, SpeciesId.Dragonfly, ""));
            Assert.AreEqual("", BlueprintRunLoadout.SelectedKey(reopened, SpeciesId.Dragonfly));
            Assert.AreEqual("Reed Ghost", BlueprintRunLoadout.SelectedKey(reopened, SpeciesId.PrayingMantis));
        }

        [Test]
        public void Select_RefusesMissingAndOtherSpeciesBuildsAndKeepsThePreviousPick()
        {
            store.Save(Speedster());
            CreatureBlueprint moth = CreatureTemplate.Create(SpeciesId.Moth);
            moth.Name = "Dusty";
            store.Save(moth);
            Assert.IsTrue(BlueprintRunLoadout.Select(store, SpeciesId.Dragonfly, "Speedster"));

            Assert.IsFalse(BlueprintRunLoadout.Select(store, SpeciesId.Dragonfly, "Nobody"));
            Assert.IsFalse(BlueprintRunLoadout.Select(store, SpeciesId.Dragonfly, "Dusty"));
            Assert.AreEqual("Speedster", BlueprintRunLoadout.SelectedKey(store, SpeciesId.Dragonfly));
        }

        [Test]
        public void PickingPlayingAndDying_NeverChangeTheSavedBlueprintFile()
        {
            store.Save(Speedster());
            string path = store.PathFor("Speedster");
            byte[] before = Snapshot(path);
            DateTime written = File.GetLastWriteTimeUtc(path);
            int filesBefore = Directory.GetFiles(root, "*" + CreatureBuildStore.Extension).Length;

            UnlockClaim claim = Claim(PartsEvolutionRules.MaxLevel);
            Assert.IsTrue(BlueprintRunLoadout.Select(store, SpeciesId.Dragonfly, "Speedster"));
            // A life: the build is read for stats, sent to the host and checked, the lineage dies and a new one starts.
            var lineage = new LineageData();
            lineage.ChooseSpecies(SpeciesId.Dragonfly);
            PartBuild life = BlueprintRunLoadout.ResolveWorn(store, SpeciesId.Dragonfly, DefaultSlots, claim);
            Assert.IsTrue(BlueprintRunLoadout.TryLoadWearable(store, SpeciesId.Dragonfly, out _, out string payload, out _));
            Assert.AreEqual(payload, BlueprintPayload.Validate(payload, SpeciesId.Dragonfly, out _));
            PartsEvolutionService.SaveLoadout(lineage, life);
            var nextLineage = new LineageData();
            nextLineage.ChooseSpecies(SpeciesId.Dragonfly);
            PartBuild nextLife = BlueprintRunLoadout.ResolveWorn(store, SpeciesId.Dragonfly, DefaultSlots, claim);
            BlueprintRunLoadout.Options(store, SpeciesId.Dragonfly, DefaultSlots, claim);

            CollectionAssert.AreEqual(before, Snapshot(path));
            Assert.AreEqual(written, File.GetLastWriteTimeUtc(path));
            Assert.AreEqual(filesBefore, Directory.GetFiles(root, "*" + CreatureBuildStore.Extension).Length);
            Assert.AreEqual("Speedster", BlueprintRunLoadout.SelectedKey(store, SpeciesId.Dragonfly), "the pick outlives the death");
            AssertSameStats(life, nextLife);
        }

        [Test]
        public void ADeletedPickFallsBackToTheDefaultModelAndSlotBuild()
        {
            store.Save(Speedster());
            Assert.IsTrue(BlueprintRunLoadout.Select(store, SpeciesId.Dragonfly, "Speedster"));
            store.Delete("Speedster");

            Assert.AreEqual("", BlueprintRunLoadout.SelectedKey(store, SpeciesId.Dragonfly));
            string[] slots = { "df_hawk_eyes" };
            PartBuild build = BlueprintRunLoadout.ResolveWorn(store, SpeciesId.Dragonfly, slots, Claim(PartsEvolutionRules.MaxLevel));
            Assert.AreEqual("df_hawk_eyes", build.PartAt(PartSlot.Eyes).Id);
            Assert.AreEqual("df_clear_wings", build.PartAt(PartSlot.Wings).Id);
        }

        // ---------- Stat parity ----------

        [Test]
        public void WornBlueprint_DrivesTheLocalBuild()
        {
            store.Save(Speedster());
            BlueprintRunLoadout.Select(store, SpeciesId.Dragonfly, "Speedster");
            string[] slots = { "df_razor_wings" };

            PartBuild build = BlueprintRunLoadout.ResolveWorn(store, SpeciesId.Dragonfly, slots, Claim(PartsEvolutionRules.MaxLevel));
            PartBuild mapped = BlueprintLoadout.Check(Speedster(), SpeciesId.Dragonfly, Claim(PartsEvolutionRules.MaxLevel)).Build;

            AssertSameStats(mapped, build);
            Assert.AreEqual("df_speedy_wings", build.PartAt(PartSlot.Wings).Id, "the blueprint wins over the slot build");
        }

        [TestCase(PartsEvolutionRules.MaxLevel)]
        [TestCase(2)]
        [TestCase(1)]
        [TestCase(0)]
        public void LocalAndReplicatedBuilds_MatchForAWornBlueprint(int level)
        {
            store.Save(Speedster());
            BlueprintRunLoadout.Select(store, SpeciesId.Dragonfly, "Speedster");
            UnlockClaim claim = Claim(level);

            PartBuild local = BlueprintRunLoadout.ResolveWorn(store, SpeciesId.Dragonfly, DefaultSlots, claim);
            LoadoutVerdict host = HostCheck(SpeciesId.Dragonfly, local, claim);

            Assert.IsTrue(host.IsClean, "the host strips nothing the owner already plays with");
            AssertSameStats(local, host.Build);
            AssertSameStats(local, ClientView(SpeciesId.Dragonfly, host.Build));
        }

        [Test]
        public void LocalAndReplicatedBuilds_MatchForTheSlotBuildToo()
        {
            // A slot build that asks for more than this level allows: the owner already plays the stripped build.
            string[] slots = { "df_razor_wings", "df_snapping_jaws", "df_hawk_eyes", "mo_silent_wings" };
            UnlockClaim claim = Claim(1, 1);

            PartBuild local = BlueprintRunLoadout.ResolveWorn(store, SpeciesId.Dragonfly, slots, claim);
            LoadoutVerdict host = HostCheck(SpeciesId.Dragonfly, local, claim);

            Assert.IsTrue(host.IsClean);
            AssertSameStats(local, host.Build);
            AssertSameStats(local, ClientView(SpeciesId.Dragonfly, host.Build));
        }

        [Test]
        public void LocalAndReplicatedBuilds_MatchForEverySpeciesAndPartMix()
        {
            UnlockClaim claim = Claim(PartsEvolutionRules.MaxLevel, PartsEvolutionRules.MaxLevel, PartsEvolutionRules.MaxLevel);
            foreach (SpeciesDefinition species in SpeciesCatalog.All)
            {
                CreatureBlueprint b = CreatureTemplate.Create(species.Id);
                b.Name = "Mix " + species.Id;
                // Every placeable part once, so the mapper's per-slot pick and the budget both come into play.
                float t = 0.05f;
                foreach (CatalogPart part in PartCatalog.All)
                {
                    if (part.Slot == PartSlot.Coloration) continue;
                    b.AddAttachment(new PartAttachment(part.Id, t, 90f, true));
                    t = Mathf.Repeat(t + 0.031f, 0.95f);
                }
                store.Save(b);
                Assert.IsTrue(BlueprintRunLoadout.Select(store, species.Id, b.Name));

                PartBuild local = BlueprintRunLoadout.ResolveWorn(store, species.Id, DefaultSlots, claim);
                LoadoutVerdict host = HostCheck(species.Id, local, claim);
                Assert.IsTrue(host.IsClean, species.Name);
                AssertSameStats(local, host.Build);
                AssertSameStats(local, ClientView(species.Id, host.Build));
            }
        }
    }
}
