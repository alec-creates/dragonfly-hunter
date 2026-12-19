using System;
using System.Collections.Generic;
using System.IO;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>Abandon Run from the pause menu: where it is offered, and what it keeps and drops.</summary>
    public class RunAbandonTests
    {
        private string root;

        [SetUp]
        public void SetUp() => root = Path.Combine(Path.GetTempPath(), "dh-abandon-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        private static SaveData MidRunSave()
        {
            var save = new SaveData { GeneticMemory = 4, BestGeneration = 3 };
            save.Lineage.Generation = 3;
            save.Lineage.EvolutionPoints = 40;
            save.Lineage.ChooseSpecies(SpeciesId.PrayingMantis);
            save.Lineage.PartLoadouts.Add(new SpeciesLoadoutRecord { Species = (int)SpeciesId.PrayingMantis, PartIds = new List<string> { "mt_reed_claws" } });
            save.UnlockedGenes.Add(EvolutionCatalog.ChitinPlatingId);
            save.Account.EcoPoints = 120;
            return save;
        }

        [Test]
        public void IsOfferedOnlyInTheMarshAndNeverInTheArena()
        {
            Assert.IsTrue(RunAbandon.IsOffered(GameSession.AdultScene, false));
            Assert.IsFalse(RunAbandon.IsOffered(GameSession.AdultScene, true), "The Arena keeps Leave Arena only.");
            Assert.IsFalse(RunAbandon.IsOffered(GameSession.ArenaScene, false));
            Assert.IsFalse(RunAbandon.IsOffered(GameSession.NymphScene, false), "The nymph sandbox has no run to abandon.");
            Assert.IsFalse(RunAbandon.IsOffered(GameSession.MenuScene, false));
        }

        [Test]
        public void CannotAbandonALifeThatIsAlreadyOver()
        {
            Assert.IsTrue(RunAbandon.CanAbandon(GameSession.AdultScene, false, false, false));
            Assert.IsFalse(RunAbandon.CanAbandon(GameSession.AdultScene, false, true, false), "Already dead.");
            Assert.IsFalse(RunAbandon.CanAbandon(GameSession.AdultScene, false, false, true), "Eggs already laid.");
            Assert.IsFalse(RunAbandon.CanAbandon(GameSession.AdultScene, true, false, false), "In the Arena.");
        }

        [Test]
        public void DropsUnbankedSamplesWithoutTouchingBankedGenes()
        {
            SaveData save = MidRunSave();
            var abdomen = new AbdomenLoot();
            Assert.IsTrue(GeneSample.TryCreate(EvolutionCatalog.ChitinPlatingId, "", 8, out GeneSample sample));
            Assert.AreEqual(LootCollectResult.Carried, abdomen.Collect(sample));

            Assert.AreEqual(1, RunAbandon.DropUnbankedSamples(abdomen));
            Assert.IsTrue(abdomen.IsEmpty);
            Assert.AreEqual(0, RunAbandon.DropUnbankedSamples(abdomen), "Nothing left to drop.");
            Assert.AreEqual(0, RunAbandon.DropUnbankedSamples(null));
            CollectionAssert.AreEqual(new[] { EvolutionCatalog.ChitinPlatingId }, save.UnlockedGenes);
        }

        [Test]
        public void EndingTheLineageKeepsBankedGenesAccountAndLoadoutsAndNeedsASpeciesAgain()
        {
            SaveData save = MidRunSave();
            List<SpeciesLoadoutRecord> loadouts = save.Lineage.PartLoadouts;

            LineageData fallen = LineageEnd.Apply(save, GameSession.MemoryPerGeneration, GameSession.MaxStartingBonus, out int memory);

            Assert.AreEqual(3, fallen.Generation);
            Assert.AreEqual(SpeciesId.PrayingMantis, fallen.SpeciesId);
            Assert.AreEqual(2 * GameSession.MemoryPerGeneration + 4, memory, "Two generations finished plus a tenth of 40 EP.");
            Assert.AreEqual(4 + memory, save.GeneticMemory);

            CollectionAssert.AreEqual(new[] { EvolutionCatalog.ChitinPlatingId }, save.UnlockedGenes, "Banked genes stay.");
            Assert.AreEqual(120, save.Account.EcoPoints);
            Assert.AreEqual(3, save.BestGeneration);
            Assert.AreSame(loadouts, save.Lineage.PartLoadouts, "Per-species part loadouts carry into the new lineage.");

            Assert.AreEqual(1, save.Lineage.Generation, "The run state is cleared: a fresh generation-1 lineage.");
            Assert.IsFalse(save.Lineage.SpeciesChosen, "So Species Select opens for it instead of a locked-in larva.");
            Assert.AreEqual(Math.Min(save.GeneticMemory, GameSession.MaxStartingBonus), save.Lineage.EvolutionPoints);
        }

        [Test]
        public void AbandoningLeavesSavedBlueprintsAndTheWornPickAlone()
        {
            var store = new CreatureBuildStore(root);
            CreatureBlueprint mantis = CreatureTemplate.Create(SpeciesId.PrayingMantis);
            mantis.Name = "Reed Ghost";
            store.Save(mantis);
            Assert.IsTrue(BlueprintRunLoadout.Select(store, SpeciesId.PrayingMantis, "Reed Ghost"));
            string[] before = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            Array.Sort(before);
            var contents = new string[before.Length];
            for (int i = 0; i < before.Length; i++) contents[i] = File.ReadAllText(before[i]);

            SaveData save = MidRunSave();
            RunAbandon.DropUnbankedSamples(new AbdomenLoot());
            LineageEnd.Apply(save, GameSession.MemoryPerGeneration, GameSession.MaxStartingBonus, out _);

            string[] after = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            Array.Sort(after);
            CollectionAssert.AreEqual(before, after);
            for (int i = 0; i < after.Length; i++) Assert.AreEqual(contents[i], File.ReadAllText(after[i]), after[i]);
            var reopened = new CreatureBuildStore(root);
            Assert.AreEqual("Reed Ghost", BlueprintRunLoadout.SelectedKey(reopened, SpeciesId.PrayingMantis));
        }

        [Test]
        public void AbandonFromPauseOpensTheRecapThenSpeciesSelect()
        {
            var flow = new ScreenFlow();
            flow.ShowMainMenu();
            Assert.IsTrue(flow.Play(false, false));
            Assert.IsTrue(flow.OpenPause());

            Assert.IsTrue(flow.ShowRecap(), "The abandoned life's recap replaces the pause menu.");
            Assert.AreEqual(MenuScreen.Recap, flow.Current);
            Assert.IsFalse(flow.InPause);

            Assert.IsTrue(flow.ContinueRecap());
            Assert.IsTrue(flow.ShowSpeciesSelect(), "The new lineage picks its species and loadout.");
            Assert.AreEqual(MenuScreen.SpeciesSelect, flow.Current);
        }

        [Test]
        public void PlayFromTheMenuAlwaysOpensSpeciesSelectWhenNoRecapIsPending()
        {
            var flow = new ScreenFlow();
            flow.ShowMainMenu();
            Assert.IsTrue(flow.Play(false, true));
            Assert.AreEqual(MenuScreen.SpeciesSelect, flow.Current);
            Assert.IsTrue(flow.HoldsGameplay, "The juvenile holds still until a loadout is picked.");
        }
    }
}
