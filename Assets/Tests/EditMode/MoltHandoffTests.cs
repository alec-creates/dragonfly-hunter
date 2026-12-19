using System;
using System.Collections.Generic;
using System.IO;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class MoltHandoffTests
    {
        private string root;
        private CreatureBuildStore store;

        private static readonly string[] DefaultSlots = Array.Empty<string>();

        // Indexed by SpeciesId: every species at a level that unlocks the parts used here.
        private static UnlockClaim Claim() => new UnlockClaim(new[] { 4, 4, 4 });

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "dh-molt-handoff-" + Guid.NewGuid().ToString("N"));
            store = new CreatureBuildStore(root);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        private static CreatureBlueprint Lineage(string name = "Ember Hawk")
        {
            CreatureBlueprint b = CreatureTemplate.Create(SpeciesId.Dragonfly);
            b.Name = name;
            b.BodyBaseColor = new Color32(180, 40, 20, 255);
            b.BodyAccentColor = new Color32(250, 210, 60, 255);
            b.BodyPatternId = "df_iridescent_veins";
            Assert.IsTrue(b.AddAttachment(new PartAttachment("df_speedy_wings", 0.6f, 75f, true)));
            Assert.IsTrue(b.AddAttachment(new PartAttachment("df_hawk_eyes", 0.92f, 45f, true)));
            Assert.IsTrue(b.AddAttachment(new PartAttachment("df_basket_legs", 0.7f, 120f, true)));
            return b;
        }

        private static List<string> Ids(PartBuild build)
        {
            var ids = new List<string>();
            build.CopyPartIds(ids);
            return ids;
        }

        /// <summary>What hatching does: the pick is the worn pointer, and the run's build is resolved from it (GameSession.LocalBuild).</summary>
        private MoltHandoff Hatch(SpeciesId species, out string problem)
        {
            PartBuild build = BlueprintRunLoadout.ResolveWorn(store, species, DefaultSlots, Claim());
            return MoltHandoff.Capture(store, species, build, out problem);
        }

        [Test]
        public void TheSelectedBlueprintSurvivesTheMoltHandoffIntact()
        {
            CreatureBlueprint picked = Lineage();
            string key = store.Save(picked);
            Assert.IsTrue(BlueprintRunLoadout.Select(store, SpeciesId.Dragonfly, key));
            Assert.IsTrue(BlueprintPayload.TryEncode(picked, out string expected, out _));

            MoltHandoff handoff = Hatch(SpeciesId.Dragonfly, out string problem);

            Assert.AreEqual("", problem);
            Assert.IsTrue(handoff.HasBlueprint);
            Assert.AreEqual(SpeciesId.Dragonfly, handoff.Species);
            Assert.AreEqual(expected, handoff.Payload, "the payload is the saved blueprint's");

            // The host's side of the molt (MarshPlayerSpawner.Spawn): validate the payload and check the build.
            string replicated = BlueprintPayload.Validate(handoff.Payload, SpeciesId.Dragonfly, out string refused);
            Assert.AreEqual("", refused);
            Assert.AreEqual(handoff.Payload, replicated, "the host stamps exactly what the juvenile carried");

            Assert.IsTrue(BlueprintPayload.TryDecode(replicated, out CreatureBlueprint adult, out _));
            Assert.AreEqual(picked.Species, adult.Species);
            Assert.AreEqual(picked.BodyBaseColor, adult.BodyBaseColor);
            Assert.AreEqual(picked.BodyAccentColor, adult.BodyAccentColor);
            Assert.AreEqual(picked.BodyPatternId, adult.BodyPatternId);
            Assert.AreEqual(picked.Attachments.Count, adult.Attachments.Count);
            for (int i = 0; i < picked.Attachments.Count; i++)
                Assert.AreEqual(picked.Attachments[i].PartId, adult.Attachments[i].PartId);
            Assert.AreEqual(picked.Spine.PegCount, adult.Spine.PegCount);

            LoadoutVerdict verdict = LoadoutCheck.Check(SpeciesId.Dragonfly, new List<string>(handoff.BuildIds), UnlockClaim.Parse(Claim().Write()));
            Assert.IsTrue(verdict.IsClean, verdict.Describe("test"));
            CollectionAssert.AreEqual(Ids(handoff.Build), Ids(verdict.Build), "the host keeps every part, so stats match on every machine");
            CollectionAssert.AreEqual(Ids(BlueprintRunLoadout.Resolve(SpeciesId.Dragonfly, picked, DefaultSlots, Claim())), Ids(handoff.Build));
        }

        [Test]
        public void TheJuvenileIsTintedInTheBlueprintsBodyColours()
        {
            CreatureBlueprint picked = Lineage();
            Assert.IsTrue(BlueprintRunLoadout.Select(store, SpeciesId.Dragonfly, store.Save(picked)));

            MoltHandoff handoff = Hatch(SpeciesId.Dragonfly, out _);

            Assert.IsTrue(JuvenileTint.TryUnpack(handoff.Tint, out Color32 baseColor, out Color32 accentColor));
            Assert.AreEqual(picked.BodyBaseColor, baseColor);
            Assert.AreEqual(picked.BodyAccentColor, accentColor);
        }

        [Test]
        public void TheDefaultModelSendsNoBlueprintAndKeepsTheSpeciesColours()
        {
            store.Save(Lineage());

            MoltHandoff handoff = Hatch(SpeciesId.Dragonfly, out string problem);

            Assert.AreEqual("", problem);
            Assert.IsFalse(handoff.HasBlueprint);
            Assert.AreEqual("", handoff.Payload);
            Assert.IsNull(handoff.Blueprint);
            Assert.AreEqual(JuvenileTint.None, handoff.Tint);
            CollectionAssert.AreEqual(Ids(PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly)), Ids(handoff.Build));
            Assert.AreEqual("", BlueprintPayload.Validate(handoff.Payload, SpeciesId.Dragonfly, out _));
        }

        [Test]
        public void AnotherSpeciesBlueprintIsNeverCarriedIntoTheMolt()
        {
            CreatureBlueprint moth = CreatureTemplate.Create(SpeciesId.Moth);
            moth.Name = "Dusty";
            string key = store.Save(moth);
            store.SetWorn(SpeciesId.Dragonfly, key);

            MoltHandoff handoff = Hatch(SpeciesId.Dragonfly, out _);

            Assert.IsFalse(handoff.HasBlueprint);
            Assert.AreEqual(JuvenileTint.None, handoff.Tint);
        }

        [Test]
        public void AHandoffIsReadAgainWhenTheRunLoadoutChanges()
        {
            string key = store.Save(Lineage());
            PartBuild build = BlueprintRunLoadout.ResolveWorn(store, SpeciesId.Dragonfly, DefaultSlots, Claim());
            MoltHandoff handoff = MoltHandoff.Capture(store, SpeciesId.Dragonfly, build, out _);
            Assert.IsTrue(handoff.Matches(SpeciesId.Dragonfly, build));
            Assert.IsFalse(handoff.HasBlueprint, "picked after hatching started");

            // Picking a build refreshes GameSession.LocalBuild, a new object: the handoff no longer matches and is re-read.
            Assert.IsTrue(BlueprintRunLoadout.Select(store, SpeciesId.Dragonfly, key));
            PartBuild picked = BlueprintRunLoadout.ResolveWorn(store, SpeciesId.Dragonfly, DefaultSlots, Claim());
            Assert.IsFalse(handoff.Matches(SpeciesId.Dragonfly, picked));
            Assert.IsFalse(handoff.Matches(SpeciesId.Moth, build));

            MoltHandoff fresh = MoltHandoff.Capture(store, SpeciesId.Dragonfly, picked, out _);
            Assert.IsTrue(fresh.HasBlueprint);
            Assert.IsTrue(fresh.Matches(SpeciesId.Dragonfly, picked));
        }

        [Test]
        public void CapturingNeverRewritesTheSavedBlueprint()
        {
            string key = store.Save(Lineage());
            Assert.IsTrue(BlueprintRunLoadout.Select(store, SpeciesId.Dragonfly, key));
            byte[] before = File.ReadAllBytes(store.PathFor(key));

            Hatch(SpeciesId.Dragonfly, out _);
            Hatch(SpeciesId.Dragonfly, out _);

            CollectionAssert.AreEqual(before, File.ReadAllBytes(store.PathFor(key)));
        }
    }
}
