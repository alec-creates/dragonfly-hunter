using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class NpcAiFoodWebTests
    {
        // Rows are hunters, columns are targets, both in NpcBugKind order: Fly, Moth, Dragonfly, PrayingMantis.
        private static readonly bool[,] Expected =
        {
            { false, false, false, false },
            { false, false, false, false },
            { true, true, false, false },
            { true, true, true, false },
        };

        [Test]
        public void KindCountMatchesTheEnum()
        {
            Assert.AreEqual(Enum.GetValues(typeof(NpcBugKind)).Length, NpcFoodWeb.KindCount);
        }

        [Test]
        public void WhoHuntsWhomMatrix()
        {
            for (int hunter = 0; hunter < NpcFoodWeb.KindCount; hunter++)
            {
                for (int target = 0; target < NpcFoodWeb.KindCount; target++)
                {
                    Assert.AreEqual(
                        Expected[hunter, target],
                        NpcFoodWeb.CanHunt((NpcBugKind)hunter, (NpcBugKind)target),
                        (NpcBugKind)hunter + " hunting " + (NpcBugKind)target);
                }
            }
        }

        [Test]
        public void ThreatIsTheMatrixTransposed()
        {
            for (int self = 0; self < NpcFoodWeb.KindCount; self++)
            {
                for (int other = 0; other < NpcFoodWeb.KindCount; other++)
                    Assert.AreEqual(Expected[other, self], NpcFoodWeb.IsThreat((NpcBugKind)self, (NpcBugKind)other));
            }
        }

        [Test]
        public void SpeciesPairsAgreeWithFoodChain()
        {
            for (int hunter = 0; hunter < NpcFoodWeb.KindCount; hunter++)
            {
                for (int target = 0; target < NpcFoodWeb.KindCount; target++)
                {
                    if (!NpcFoodWeb.TryGetSpecies((NpcBugKind)hunter, out SpeciesId hunterSpecies)) continue;
                    if (!NpcFoodWeb.TryGetSpecies((NpcBugKind)target, out SpeciesId targetSpecies)) continue;
                    Assert.AreEqual(
                        FoodChain.CanPreyOn(hunterSpecies, targetSpecies),
                        NpcFoodWeb.CanHunt((NpcBugKind)hunter, (NpcBugKind)target));
                }
            }
        }

        [Test]
        public void FlyHasNoSpeciesAndEverySpeciesRoundTrips()
        {
            Assert.IsFalse(NpcFoodWeb.TryGetSpecies(NpcBugKind.Fly, out _));
            foreach (SpeciesDefinition definition in SpeciesCatalog.All)
            {
                NpcBugKind kind = NpcFoodWeb.KindOf(definition.Id);
                Assert.IsTrue(NpcFoodWeb.TryGetSpecies(kind, out SpeciesId back));
                Assert.AreEqual(definition.Id, back);
            }
        }

        [Test]
        public void OnlyTheMantisRequiresAnAmbush()
        {
            Assert.IsFalse(NpcFoodWeb.RequiresAmbush(NpcBugKind.Fly));
            Assert.IsFalse(NpcFoodWeb.RequiresAmbush(NpcBugKind.Moth));
            Assert.IsFalse(NpcFoodWeb.RequiresAmbush(NpcBugKind.Dragonfly));
            Assert.IsTrue(NpcFoodWeb.RequiresAmbush(NpcBugKind.PrayingMantis));
        }

        [Test]
        public void HasPreyIsTrueForPredatorsOnly()
        {
            Assert.IsFalse(NpcFoodWeb.HasPrey(NpcBugKind.Fly));
            Assert.IsFalse(NpcFoodWeb.HasPrey(NpcBugKind.Moth));
            Assert.IsTrue(NpcFoodWeb.HasPrey(NpcBugKind.Dragonfly));
            Assert.IsTrue(NpcFoodWeb.HasPrey(NpcBugKind.PrayingMantis));
        }
    }
}
