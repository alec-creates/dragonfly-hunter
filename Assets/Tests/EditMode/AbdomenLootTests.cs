using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class AbdomenLootTests
    {
        private static GeneSample Sample(string id = EvolutionCatalog.ChitinPlatingId)
        {
            Assert.IsTrue(GeneSample.TryCreate(id, "", 8, out GeneSample sample));
            return sample;
        }

        [Test]
        public void AnAbdomenHoldsTwoSamples()
        {
            var loot = new AbdomenLoot();
            Assert.AreEqual(2, AbdomenLoot.Capacity);
            Assert.AreEqual(LootCollectResult.Carried, loot.Collect(Sample()));
            Assert.AreEqual(LootCollectResult.Carried, loot.Collect(Sample(EvolutionCatalog.JetFinId)));
            Assert.IsTrue(loot.IsFull);
            Assert.AreEqual(2, loot.Count);
        }

        [Test]
        public void AThirdSampleOverflowsAndIsReportedForAPod()
        {
            var loot = new AbdomenLoot();
            loot.Collect(Sample());
            loot.Collect(Sample());
            GeneSample overflow = default;
            loot.Overflowed += s => overflow = s;

            Assert.AreEqual(LootCollectResult.Overflow, loot.Collect(Sample(EvolutionCatalog.TurboWingsId)));
            Assert.AreEqual(2, loot.Count);
            Assert.AreEqual(EvolutionCatalog.TurboWingsId, overflow.MutationId);
        }

        [Test]
        public void InvalidSamplesAreIgnored()
        {
            var loot = new AbdomenLoot();
            Assert.AreEqual(LootCollectResult.Invalid, loot.Collect(default));
            Assert.IsFalse(GeneSample.TryCreate("iridescent_wings", "", 5, out _), "ordinary mutations are not rare genes");
            Assert.IsFalse(GeneSample.TryCreate("no_such_gene", "", 5, out _));
            Assert.AreEqual(0, loot.Count);
        }

        [Test]
        public void WeightSlowsGentlyAsTheAbdomenFills()
        {
            Assert.AreEqual(1f, AbdomenLoot.SpeedFor(0));
            Assert.Less(AbdomenLoot.SpeedFor(1), AbdomenLoot.SpeedFor(0));
            Assert.Less(AbdomenLoot.SpeedFor(2), AbdomenLoot.SpeedFor(1));
            Assert.GreaterOrEqual(AbdomenLoot.SpeedFor(2), 0.85f, "full is a gentle slow-down, never a crawl");

            var loot = new AbdomenLoot();
            loot.Collect(Sample());
            Assert.AreEqual(AbdomenLoot.SpeedFor(1), loot.SpeedScale);
            Assert.AreEqual(0.5f, loot.Fill);
        }

        [Test]
        public void GlowIsZeroHalfAndFull()
        {
            Assert.AreEqual(0f, AbdomenLoot.GlowFor(0));
            Assert.AreEqual(0.5f, AbdomenLoot.GlowFor(1));
            Assert.AreEqual(1f, AbdomenLoot.GlowFor(2));
            Assert.AreEqual(1f, AbdomenLoot.GlowFor(5), "clamped at full");

            var loot = new AbdomenLoot();
            Assert.AreEqual(0f, loot.Glow);
            loot.Collect(Sample());
            loot.Collect(Sample());
            Assert.AreEqual(1f, loot.Glow);
        }

        [Test]
        public void TakeAllEmptiesInPickupOrder()
        {
            var loot = new AbdomenLoot();
            loot.Collect(Sample(EvolutionCatalog.JetFinId));
            loot.Collect(Sample(EvolutionCatalog.LuminousSightId));
            int changes = 0;
            loot.Changed += () => changes++;

            var into = new List<GeneSample>();
            Assert.AreEqual(2, loot.TakeAll(into));
            Assert.AreEqual(EvolutionCatalog.JetFinId, into[0].MutationId);
            Assert.AreEqual(EvolutionCatalog.LuminousSightId, into[1].MutationId);
            Assert.IsTrue(loot.IsEmpty);
            Assert.AreEqual(1, changes);
            Assert.AreEqual(0, loot.TakeAll(into));
        }

        [Test]
        public void ASampleNamesItsGeneAndSource()
        {
            GeneSample sample = Sample();
            Assert.AreEqual(EvolutionCatalog.GetMutation(EvolutionCatalog.ChitinPlatingId).Name, sample.GeneName);
            Assert.IsNotEmpty(sample.SpeciesName);
            Assert.AreEqual(8, sample.BonusEp);
        }
    }
}
