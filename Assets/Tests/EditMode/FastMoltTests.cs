using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class FastMoltTests
    {
        private static FastMoltOffer Roll(int seed = 7) => FastMoltOffer.Roll(new System.Random(seed));

        [Test]
        public void TheSnapOffersThreeDifferentEmergencePerks()
        {
            FastMoltOffer offer = Roll();
            Assert.AreEqual(FastMoltOffer.Choices, offer.PerkIds.Count);
            var seen = new HashSet<string>();
            foreach (string id in offer.PerkIds)
            {
                MidRunPerks.Definition perk = MidRunPerks.Get(id);
                Assert.IsNotNull(perk, id);
                Assert.AreEqual(MidRunPerks.Slot.Emergence, perk.Slot, id);
                Assert.IsTrue(seen.Add(id), "offered twice: " + id);
            }
            Assert.IsTrue(offer.IsOpen);
            Assert.AreEqual(FastMoltOffer.Outcome.Pending, offer.Result);
            Assert.AreEqual("", offer.ChosenPerkId);
        }

        [Test]
        public void TheSameSeedRollsTheSameOrder()
        {
            CollectionAssert.AreEqual(Roll(42).PerkIds, Roll(42).PerkIds);
        }

        [Test]
        public void ShufflingWithASeedKeepsEveryPerkOfTheSlot()
        {
            var ids = new List<string>();
            MidRunPerks.FillOffer(MidRunPerks.Slot.Emergence, ids, new System.Random(3));
            int emergence = 0;
            foreach (MidRunPerks.Definition perk in MidRunPerks.All)
                if (perk.Slot == MidRunPerks.Slot.Emergence) emergence++;
            Assert.AreEqual(emergence, ids.Count);
        }

        [Test]
        public void PickingACardChoosesThatPerkAndClosesTheSnap()
        {
            for (int index = 0; index < FastMoltOffer.Choices; index++)
            {
                FastMoltOffer offer = Roll();
                string expected = offer.PerkIds[index];
                Assert.IsTrue(offer.Pick(index));
                Assert.AreEqual(FastMoltOffer.Outcome.Picked, offer.Result);
                Assert.IsFalse(offer.IsOpen);
                Assert.AreEqual(expected, offer.ChosenPerkId);
                Assert.AreSame(MidRunPerks.Get(expected), offer.ChosenPerk);
            }
        }

        [Test]
        public void OutOfRangePicksAreRefused()
        {
            FastMoltOffer offer = Roll();
            Assert.IsFalse(offer.Pick(-1));
            Assert.IsFalse(offer.Pick(FastMoltOffer.Choices));
            Assert.IsTrue(offer.IsOpen);
        }

        [Test]
        public void ASnapResolvesOnlyOnce()
        {
            FastMoltOffer offer = Roll();
            Assert.IsTrue(offer.Pick(1));
            Assert.IsFalse(offer.Pick(0));
            Assert.IsFalse(offer.Skip());
            Assert.IsFalse(offer.Tick(60f));
            Assert.AreEqual(FastMoltOffer.Outcome.Picked, offer.Result);
        }

        [Test]
        public void SkippingResolvesWithNoPerk()
        {
            FastMoltOffer offer = Roll();
            Assert.IsTrue(offer.Skip());
            Assert.AreEqual(FastMoltOffer.Outcome.Skipped, offer.Result);
            Assert.AreEqual("", offer.ChosenPerkId);
            Assert.IsNull(offer.ChosenPerk);

            var lineage = new LineageData { EmergencePerkId = "stale" };
            Assert.IsTrue(offer.ApplyTo(lineage));
            Assert.IsTrue(lineage.EmergenceChosen);
            Assert.AreEqual("", lineage.EmergencePerkId);
        }

        [Test]
        public void TheSnapTimesOutAfterTenSeconds()
        {
            FastMoltOffer offer = Roll();
            Assert.AreEqual(10f, offer.Timer.Duration);
            Assert.AreEqual(10, offer.Timer.SecondsLeft);

            for (int i = 0; i < 99; i++) Assert.IsFalse(offer.Tick(0.1f), "timed out early at step " + i);
            Assert.IsTrue(offer.IsOpen);
            Assert.AreEqual(1, offer.Timer.SecondsLeft);

            Assert.IsTrue(offer.Tick(0.1f));
            Assert.AreEqual(FastMoltOffer.Outcome.TimedOut, offer.Result);
            Assert.AreEqual(0f, offer.Timer.Remaining);
            Assert.AreEqual(0f, offer.Timer.FractionLeft);
            Assert.IsFalse(offer.Tick(0.1f), "times out only once");

            var lineage = new LineageData();
            Assert.IsTrue(offer.ApplyTo(lineage));
            Assert.IsTrue(lineage.EmergenceChosen, "a timed-out snap is not offered again");
            Assert.AreEqual("", lineage.EmergencePerkId);
        }

        [Test]
        public void TheTimerIgnoresBadSteps()
        {
            var timer = new FastMoltTimer();
            Assert.IsFalse(timer.Tick(-5f));
            Assert.IsFalse(timer.Tick(float.NaN));
            Assert.IsFalse(timer.Tick(float.PositiveInfinity));
            Assert.AreEqual(FastMoltTimer.DefaultSeconds, timer.Remaining);
            Assert.IsTrue(timer.Tick(25f), "one long frame runs it out");
            Assert.IsTrue(timer.IsExpired);
        }

        [Test]
        public void ABadDurationFallsBackToTenSeconds()
        {
            Assert.AreEqual(FastMoltTimer.DefaultSeconds, new FastMoltTimer(0f).Duration);
            Assert.AreEqual(FastMoltTimer.DefaultSeconds, new FastMoltTimer(float.NaN).Duration);
        }

        [Test]
        public void AnOpenSnapLeavesTheLineageAlone()
        {
            var lineage = new LineageData();
            Assert.IsFalse(Roll().ApplyTo(lineage));
            Assert.IsFalse(lineage.EmergenceChosen);
            Assert.AreEqual("", lineage.EmergencePerkId ?? "");
        }

        [Test]
        public void ThePickedPerksModifiersApplyToTheAdultOnly()
        {
            FastMoltOffer offer = Roll();
            Assert.IsTrue(offer.Pick(0));
            var lineage = new LineageData();
            Assert.IsTrue(offer.ApplyTo(lineage));
            Assert.IsTrue(lineage.EmergenceChosen);
            Assert.AreEqual(offer.ChosenPerkId, lineage.EmergencePerkId);

            MidRunPerks.Definition perk = offer.ChosenPerk;
            Assert.IsNotEmpty(perk.Modifiers);
            foreach (StatModifier modifier in perk.Modifiers)
            {
                // Traits.Get folds exactly this bonus into the adult's multiplier (1 + bonus).
                Assert.AreEqual(modifier.Bonus, MidRunPerks.StatBonus(lineage, modifier.Stat, true), 1e-5f, modifier.Stat.ToString());
                Assert.AreEqual(0f, MidRunPerks.StatBonus(lineage, modifier.Stat, false), 1e-5f, "juveniles ignore emergence perks");
            }
        }

        [Test]
        public void SnatchBasketWidensTheAdultCatch()
        {
            var lineage = new LineageData();
            FastMoltOffer offer = Roll();
            int index = IndexOf(offer, "snatch_basket");
            Assert.GreaterOrEqual(index, 0);
            Assert.IsTrue(offer.Pick(index));
            offer.ApplyTo(lineage);
            Assert.AreEqual(0.3f, MidRunPerks.StatBonus(lineage, Stat.CatchRadius, true), 1e-5f);
            Assert.AreEqual(0.3f, MidRunPerks.StatBonus(lineage, Stat.FoodPerFly, true), 1e-5f);
            Assert.AreEqual(0f, MidRunPerks.StatBonus(lineage, Stat.FlySpeed, true), 1e-5f);
        }

        [Test]
        public void ASkippedSnapAddsNoAdultBonus()
        {
            var lineage = new LineageData();
            FastMoltOffer offer = Roll();
            offer.Skip();
            offer.ApplyTo(lineage);
            foreach (MidRunPerks.Definition perk in MidRunPerks.All)
                foreach (StatModifier modifier in perk.Modifiers)
                    if (perk.Slot == MidRunPerks.Slot.Emergence)
                        Assert.AreEqual(0f, MidRunPerks.StatBonus(lineage, modifier.Stat, true), 1e-5f);
        }

        private static int IndexOf(FastMoltOffer offer, string id)
        {
            for (int i = 0; i < offer.PerkIds.Count; i++)
                if (offer.PerkIds[i] == id) return i;
            return -1;
        }
    }
}
