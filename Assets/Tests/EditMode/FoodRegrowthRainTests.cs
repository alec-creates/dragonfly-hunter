using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class FoodRegrowthRainTests
    {
        private static readonly FoodRegrowthTuning Delay60 = new FoodRegrowthTuning(60f, 60f, 0f, 10f, 3, 8f);

        private static FoodRegrowth Planner() => new FoodRegrowth(Delay60, Delay60, Delay60, new HalfRandom());

        [Test]
        public void RainHurriesEatenNectarWhileItFalls()
        {
            FoodRegrowth planner = Planner();
            int id = planner.Add(FoodKind.Nectar, Vector3.zero);
            var regrown = new List<int>();
            planner.Eat(id, 0f);
            planner.Tick(0f, regrown);

            // Twice as fast for 20 seconds counts as 40: 20 seconds of the 60 are left.
            planner.NectarRegrowRate = 2f;
            planner.Tick(20f, regrown);
            Assert.AreEqual(20f, planner.SecondsUntilRegrow(id, 20f), 1e-3f);

            planner.NectarRegrowRate = 1f;
            Assert.AreEqual(0, planner.Tick(39.9f, regrown));
            Assert.AreEqual(1, planner.Tick(40f, regrown));
        }

        [Test]
        public void RainLeavesLeavesAndFliesAlone()
        {
            FoodRegrowth planner = Planner();
            int leaf = planner.Add(FoodKind.Leaf, Vector3.zero);
            int fly = planner.Add(FoodKind.Fly, new Vector3(30f, 0f, 30f));
            var regrown = new List<int>();
            planner.Eat(leaf, 0f);
            planner.Eat(fly, 0f);
            planner.Tick(0f, regrown);
            planner.NectarRegrowRate = 3f;
            planner.Tick(30f, regrown);
            Assert.AreEqual(30f, planner.SecondsUntilRegrow(leaf, 30f), 1e-3f);
            Assert.AreEqual(30f, planner.SecondsUntilRegrow(fly, 30f), 1e-3f);
        }

        [Test]
        public void RateNeverSlowsRegrowth()
        {
            FoodRegrowth planner = Planner();
            planner.NectarRegrowRate = 0.2f;
            Assert.AreEqual(1f, planner.NectarRegrowRate);
            int id = planner.Add(FoodKind.Nectar, Vector3.zero);
            var regrown = new List<int>();
            planner.Eat(id, 0f);
            planner.Tick(0f, regrown);
            Assert.AreEqual(1, planner.Tick(60f, regrown));
        }

        [Test]
        public void TheFirstTickAfterAPauseDoesNotCountTimeTwice()
        {
            FoodRegrowth planner = Planner();
            int id = planner.Add(FoodKind.Nectar, Vector3.zero);
            var regrown = new List<int>();
            planner.Eat(id, 0f);
            planner.NectarRegrowRate = 2f;
            // No earlier tick: nothing to hurry yet.
            planner.Tick(10f, regrown);
            Assert.AreEqual(50f, planner.SecondsUntilRegrow(id, 10f), 1e-3f);
        }

        private sealed class HalfRandom : INpcRandom
        {
            public float NextUnitFloat() => 0.5f;
        }
    }
}
