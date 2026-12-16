using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class FoodRegrowthTests
    {
        private static readonly FoodRegrowthTuning Flowers = new FoodRegrowthTuning(60f, 120f, 0.8f, 10f, 3, 8f);
        private static readonly FoodRegrowthTuning Leaves = new FoodRegrowthTuning(60f, 120f, 0.6f, 10f, 4, 8f);
        private static readonly FoodRegrowthTuning Flies = new FoodRegrowthTuning(60f, 120f, 4f, 25f, 2, 8f);

        private static FoodRegrowth Planner(INpcRandom random) => new FoodRegrowth(Flowers, Leaves, Flies, random);

        [Test]
        public void DelayRollsBetweenTheTunedMinimumAndMaximum()
        {
            Assert.AreEqual(60f, Flowers.DelayFor(0f), 1e-4f);
            Assert.AreEqual(90f, Flowers.DelayFor(0.5f), 1e-4f);
            Assert.AreEqual(120f, Flowers.DelayFor(1f), 1e-4f);
            Assert.AreEqual(120f, Flowers.DelayFor(3f), 1e-4f, "Rolls clamp.");

            var bad = new FoodRegrowthTuning(-5f, -10f, -1f, 0f, 0);
            Assert.AreEqual(0f, bad.MinDelay);
            Assert.AreEqual(0f, bad.MaxDelay, "Max never below min.");
            Assert.AreEqual(1, bad.AreaCap, "A cap of at least one.");
            Assert.Greater(bad.AreaSize, 0f);
        }

        [Test]
        public void EatenFoodRegrowsOnlyOnceItsDelayIsUp()
        {
            FoodRegrowth planner = Planner(new FixedRandom(0.5f));
            int id = planner.Add(FoodKind.Nectar, new Vector3(5f, 1f, 5f));
            Assert.IsTrue(planner.IsAlive(id));

            Assert.IsTrue(planner.Eat(id, 10f));
            Assert.IsFalse(planner.IsAlive(id));
            Assert.AreEqual(90f, planner.SecondsUntilRegrow(id, 10f), 1e-3f, "Roll 0.5 between 60 and 120 s.");

            var regrown = new List<int>();
            Assert.AreEqual(0, planner.Tick(99.9f, regrown));
            Assert.IsFalse(planner.IsAlive(id));
            Assert.AreEqual(1, planner.Tick(100f, regrown));
            CollectionAssert.AreEqual(new[] { id }, regrown);
            Assert.IsTrue(planner.IsAlive(id));
        }

        [Test]
        public void EatingSomethingAlreadyEatenChangesNothing()
        {
            FoodRegrowth planner = Planner(new FixedRandom(0f));
            int id = planner.Add(FoodKind.Leaf, Vector3.zero);
            Assert.IsTrue(planner.Eat(id, 0f));
            Assert.IsFalse(planner.Eat(id, 30f), "A second eater gets nothing.");
            Assert.AreEqual(30f, planner.SecondsUntilRegrow(id, 30f), 1e-3f, "The first eat's timer stands.");
            Assert.IsFalse(planner.Eat(99, 0f), "Unknown ids are ignored.");
        }

        [Test]
        public void FoodGrowsBackNearWhereItWasAndNeverDrifts()
        {
            FoodRegrowth planner = Planner(new SeededNpcRandom(42));
            var home = new Vector3(3f, 0.8f, -7f);
            int id = planner.Add(FoodKind.Nectar, home);
            var regrown = new List<int>();
            float now = 0f;
            for (int cycle = 0; cycle < 40; cycle++)
            {
                Assert.IsTrue(planner.Eat(id, now));
                now += 121f;
                Assert.AreEqual(1, planner.Tick(now, regrown));
                Vector3 at = planner.PositionOf(id);
                Assert.AreEqual(home.y, at.y, 1e-4f, "Stays at its height.");
                Assert.LessOrEqual(new Vector2(at.x - home.x, at.z - home.z).magnitude, Flowers.Jitter + 1e-4f,
                    "Always within the jitter of its first spot, however many times it regrows.");
            }
        }

        [Test]
        public void ACaughtFlyGrowsBackNearWhereItWasCaught()
        {
            FoodRegrowth planner = Planner(new SeededNpcRandom(7));
            int id = planner.Add(FoodKind.Fly, new Vector3(0f, 4f, 0f));
            var caughtAt = new Vector3(20f, 3f, 30f);
            Assert.IsTrue(planner.Eat(id, 0f, caughtAt));
            planner.Tick(121f, null);
            Assert.IsTrue(planner.IsAlive(id));
            Vector3 at = planner.PositionOf(id);
            Assert.LessOrEqual(new Vector2(at.x - caughtAt.x, at.z - caughtAt.z).magnitude, Flies.Jitter + 1e-4f);
        }

        [Test]
        public void AFullAreaHoldsRegrowthUntilThereIsRoom()
        {
            FoodRegrowth planner = Planner(new FixedRandom(0f));
            // Four flowers in one 10 m area, cap 3: the authored four stand, but a fourth may not grow back while three live.
            int a = planner.Add(FoodKind.Nectar, new Vector3(1f, 1f, 1f));
            int b = planner.Add(FoodKind.Nectar, new Vector3(2f, 1f, 2f));
            int c = planner.Add(FoodKind.Nectar, new Vector3(3f, 1f, 3f));
            int d = planner.Add(FoodKind.Nectar, new Vector3(4f, 1f, 4f));
            Assert.AreEqual(4, planner.LiveInArea(FoodKind.Nectar, new Vector3(5f, 0f, 5f)));
            Assert.AreEqual(0, planner.LiveInArea(FoodKind.Leaf, new Vector3(5f, 0f, 5f)), "Caps count per kind.");

            planner.Eat(a, 0f);
            Assert.AreEqual(0, planner.Tick(60f, null), "Three still live in the area: it waits.");
            Assert.IsFalse(planner.IsAlive(a));
            Assert.AreEqual(8f, planner.SecondsUntilRegrow(a, 60f), 1e-3f, "It tries again after the retry wait.");

            planner.Eat(b, 60f);
            Assert.AreEqual(1, planner.Tick(68f, null), "Room now: the first one grows back.");
            Assert.IsTrue(planner.IsAlive(a));
            Assert.IsTrue(planner.IsAlive(c) && planner.IsAlive(d));
            Assert.AreEqual(3, planner.LiveInArea(FoodKind.Nectar, new Vector3(5f, 0f, 5f)));
        }

        [Test]
        public void ACappedFlyFallsBackToWhereItFirstAppeared()
        {
            FoodRegrowth planner = Planner(new FixedRandom(0f));
            var origin = new Vector3(-60f, 4f, -60f);
            int roamer = planner.Add(FoodKind.Fly, origin);
            int x = planner.Add(FoodKind.Fly, new Vector3(5f, 4f, 5f));
            int y = planner.Add(FoodKind.Fly, new Vector3(6f, 4f, 6f));

            // Caught in a crowded patch (cap 2, two flies there): it cannot grow back there.
            planner.Eat(roamer, 0f, new Vector3(7f, 4f, 7f));
            float now = 60f;
            for (int i = 0; i < FoodRegrowth.DeferralsBeforeOrigin; i++)
            {
                Assert.AreEqual(0, planner.Tick(now, null));
                now += 8f;
            }
            Assert.AreEqual(origin, planner.AnchorOf(roamer), "After a few capped tries it falls back to its first spot.");
            Assert.AreEqual(1, planner.Tick(now, null));
            Assert.LessOrEqual(Vector3.Distance(planner.PositionOf(roamer), origin), Flies.Jitter + 1e-4f);
            Assert.IsTrue(planner.IsAlive(x) && planner.IsAlive(y));
        }

        [Test]
        public void RoamingFoodCountsWhereItIsNow()
        {
            FoodRegrowth planner = Planner(new FixedRandom(0f));
            int fly = planner.Add(FoodKind.Fly, new Vector3(1f, 4f, 1f));
            Assert.AreEqual(1, planner.LiveInArea(FoodKind.Fly, new Vector3(2f, 4f, 2f)));
            planner.SetPosition(fly, new Vector3(100f, 4f, 100f));
            Assert.AreEqual(0, planner.LiveInArea(FoodKind.Fly, new Vector3(2f, 4f, 2f)));
            Assert.AreEqual(1, planner.LiveInArea(FoodKind.Fly, new Vector3(101f, 4f, 101f)));
        }

        [Test]
        public void SettingsDefaultToAMinuteOrTwoWithACapEverywhere()
        {
            var settings = ScriptableObject.CreateInstance<FoodRegrowthSettings>();
            try
            {
                foreach (FoodKind kind in new[] { FoodKind.Nectar, FoodKind.Leaf, FoodKind.Fly })
                {
                    FoodRegrowthTuning tuning = settings.TuningFor(kind);
                    Assert.AreEqual(60f, tuning.MinDelay, kind.ToString());
                    Assert.AreEqual(120f, tuning.MaxDelay, kind.ToString());
                    Assert.GreaterOrEqual(tuning.AreaCap, 1, kind.ToString());
                    Assert.Greater(tuning.GrowInSeconds, 0f, "Food grows in, it never pops.");
                    Assert.Greater(tuning.FadeOutSeconds, 0f, "Eaten food shrinks away, it never pops.");
                }
                // Above the flower's and leaf's own refill (20 and 25 s), which still run underneath.
                Assert.Greater(settings.TuningFor(FoodKind.Nectar).MinDelay, 25f);
                Assert.Greater(settings.TuningFor(FoodKind.Leaf).MinDelay, 25f);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        private sealed class FixedRandom : INpcRandom
        {
            private readonly float value;
            public FixedRandom(float value) => this.value = value;
            public float NextUnitFloat() => value;
        }
    }
}
