using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class GenePodTests
    {
        private static GeneSample Sample(string id = EvolutionCatalog.ChitinPlatingId)
        {
            Assert.IsTrue(GeneSample.TryCreate(id, "", 8, out GeneSample sample));
            return sample;
        }

        [Test]
        public void APodCanBeTakenOnlyOnce()
        {
            var ledger = new GenePodLedger();
            int id = ledger.Add(Sample(), Vector3.zero);
            Assert.Greater(id, 0);
            Assert.IsTrue(ledger.TryTake(id, out GenePodRecord first));
            Assert.AreEqual(EvolutionCatalog.ChitinPlatingId, first.Sample.MutationId);
            Assert.IsFalse(ledger.TryTake(id, out _), "a second grab of the same pod gets nothing");
            Assert.AreEqual(0, ledger.Count);
        }

        [Test]
        public void PodsGetDistinctIdsAndMirrorsIgnoreRepeats()
        {
            var host = new GenePodLedger();
            int a = host.Add(Sample(), Vector3.zero);
            int b = host.Add(Sample(), Vector3.one);
            Assert.AreNotEqual(a, b);
            Assert.AreEqual(0, host.Add(default, Vector3.zero));

            var mirror = new GenePodLedger();
            Assert.IsTrue(mirror.Put(a, Sample(), Vector3.zero));
            Assert.IsFalse(mirror.Put(a, Sample(), Vector3.zero));
            Assert.IsTrue(mirror.Remove(a));
            Assert.IsFalse(mirror.Contains(a));
        }

        [Test]
        public void PickupFindsTheNearestPodInReach()
        {
            var ledger = new GenePodLedger();
            ledger.Add(Sample(EvolutionCatalog.JetFinId), new Vector3(1.5f, 0f, 0f));
            int near = ledger.Add(Sample(EvolutionCatalog.TurboWingsId), new Vector3(0.5f, 0f, 0f));
            ledger.Add(Sample(), new Vector3(30f, 0f, 0f));

            Assert.IsTrue(ledger.TryFindNearest(Vector3.zero, GenePodRules.PickupRadius, out GenePodRecord pod));
            Assert.AreEqual(near, pod.Id);
            Assert.IsFalse(ledger.TryFindNearest(new Vector3(15f, 0f, 0f), GenePodRules.PickupRadius, out _));
        }

        [Test]
        public void PickingUpFillsTheAbdomenAndAFullOneLeavesThePod()
        {
            var ledger = new GenePodLedger();
            var abdomen = new AbdomenLoot();
            int id = ledger.Add(Sample(), Vector3.zero);
            Assert.IsTrue(abdomen.HasRoom);
            Assert.IsTrue(ledger.TryTake(id, out GenePodRecord pod));
            Assert.AreEqual(LootCollectResult.Carried, abdomen.Collect(pod.Sample));

            abdomen.Collect(Sample());
            ledger.Add(Sample(), Vector3.zero);
            Assert.IsFalse(abdomen.HasRoom, "a full bug can't take more, so the pod stays for someone else");
            Assert.AreEqual(1, ledger.Count);
        }

        [Test]
        public void DeathDropsEveryCarriedSampleAsSeparatePods()
        {
            var abdomen = new AbdomenLoot();
            abdomen.Collect(Sample(EvolutionCatalog.JetFinId));
            abdomen.Collect(Sample(EvolutionCatalog.LuminousSightId));

            var dropped = new List<GeneSample>();
            int count = abdomen.TakeAll(dropped);
            var ledger = new GenePodLedger();
            var origin = new Vector3(10f, 2f, -4f);
            var spots = new List<Vector3>();
            for (int i = 0; i < count; i++)
            {
                Vector3 at = GenePodRules.DropPosition(origin, i, count);
                spots.Add(at);
                ledger.Add(dropped[i], at);
            }

            Assert.IsTrue(abdomen.IsEmpty, "nothing unbanked survives death");
            Assert.AreEqual(2, ledger.Count);
            Assert.AreNotEqual(spots[0], spots[1]);
            foreach (Vector3 at in spots)
                Assert.LessOrEqual(Vector3.Distance(at, origin), GenePodRules.SpreadRadius + 1e-4f);
        }

        [Test]
        public void ALonePodDropsWhereTheBugDied()
        {
            var origin = new Vector3(3f, 1f, 7f);
            Assert.AreEqual(origin, GenePodRules.DropPosition(origin, 0, 1));
        }
    }
}
