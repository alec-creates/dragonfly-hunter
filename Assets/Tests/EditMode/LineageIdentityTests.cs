using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class LineageIdentityTests
    {
        [Test]
        public void AMissingIdIsMintedAndARealIdIsKeptAcrossTheLife()
        {
            LineageData lineage = new LineageData
            {
                Generation = 4,
                EvolutionPoints = 12,
                Species = (int)SpeciesId.Dragonfly,
                SpeciesChosen = true,
            };
            lineage.Mutations.Add("reed-ambush");
            Assert.AreEqual(0, lineage.LineageId);

            Assert.IsTrue(LineageIdentity.Ensure(lineage, new Sequence(8)));
            Assert.AreEqual(8, lineage.LineageId);
            Assert.AreEqual(4, lineage.Generation);
            Assert.AreEqual(12, lineage.EvolutionPoints);
            Assert.AreEqual("reed-ambush", lineage.Mutations[0]);

            Assert.IsFalse(LineageIdentity.Ensure(lineage, new Sequence(3)));
            Assert.AreEqual(8, lineage.LineageId);

            lineage.ChooseSpecies(SpeciesId.Moth);
            lineage.Generation++;
            Assert.AreEqual(8, lineage.LineageId);
            Assert.AreEqual(5, lineage.Generation);
            Assert.AreEqual((int)SpeciesId.Moth, lineage.Species);
            Assert.IsTrue(lineage.SpeciesChosen);
        }

        [Test]
        public void StartNewReplacesTheIdAndLeavesTheRestOfTheLineage()
        {
            LineageData lineage = new LineageData { EvolutionPoints = 6, SpeciesChosen = true };
            lineage.LineageId = 8;
            lineage.Mutations.Add("kept");

            int next = LineageIdentity.StartNew(lineage, new Sequence(8, 9));

            Assert.AreEqual(9, next);
            Assert.AreEqual(9, lineage.LineageId);
            Assert.AreEqual(6, lineage.EvolutionPoints);
            Assert.IsTrue(lineage.SpeciesChosen);
            Assert.AreEqual("kept", lineage.Mutations[0]);
            Assert.IsFalse(LineageIdentity.Ensure(lineage, new Sequence(1)));
        }

        [Test]
        public void TwoFreshLineagesTakeDistinctIdsFromTheSource()
        {
            Sequence source = new Sequence(2, 3);
            LineageData first = new LineageData();
            LineageData second = new LineageData { EvolutionPoints = 4 };

            LineageIdentity.StartNew(first, source);
            LineageIdentity.StartNew(second, source);

            Assert.AreEqual(2, first.LineageId);
            Assert.AreEqual(3, second.LineageId);
            Assert.AreEqual(4, second.EvolutionPoints);
        }

        [Test]
        public void NonPositiveAndNegativeIdsAreMissingAndABrokenSourceThrows()
        {
            LineageData skipped = new LineageData { LineageId = -5 };
            Assert.IsTrue(LineageIdentity.Ensure(skipped, new Sequence(0, -3, 15)));
            Assert.AreEqual(15, skipped.LineageId);

            LineageData stuck = new LineageData { LineageId = 4 };
            Assert.Throws<InvalidOperationException>(() => LineageIdentity.StartNew(stuck, new Repeat(4)));
            Assert.AreEqual(4, stuck.LineageId);

            LineageData blank = new LineageData();
            Assert.Throws<InvalidOperationException>(() => LineageIdentity.Ensure(blank, new Repeat(0)));
            Assert.AreEqual(0, blank.LineageId);

            Assert.Throws<ArgumentNullException>(() => LineageIdentity.Ensure(null));
            Assert.Throws<ArgumentNullException>(() => LineageIdentity.StartNew(null));
        }

        [Test]
        public void CreateIdStaysPositive()
        {
            int first = LineageIdentity.CreateId();
            bool differed = false;
            Assert.Greater(first, 0);
            for (int i = 0; i < 24; i++)
            {
                int id = LineageIdentity.CreateId();
                Assert.Greater(id, 0);
                if (id != first) differed = true;
            }

            Assert.IsTrue(differed);
        }

        private sealed class Sequence : ILineageIdSource
        {
            private readonly int[] ids;
            private int index;

            public Sequence(params int[] ids)
            {
                this.ids = ids;
            }

            public int NextId()
            {
                int id = ids[index];
                if (index < ids.Length - 1) index++;
                return id;
            }
        }

        private sealed class Repeat : ILineageIdSource
        {
            private readonly int id;

            public Repeat(int id)
            {
                this.id = id;
            }

            public int NextId() => id;
        }
    }
}
