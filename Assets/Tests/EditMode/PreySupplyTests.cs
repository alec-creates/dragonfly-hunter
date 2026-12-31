using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class PreySupplyTests
    {
        // The shipped fly regrowth: 60 to 120 seconds, 4 m of jitter, at most 4 in each 25 m square, 8 s between retries.
        private static readonly FoodRegrowthTuning Fly = new FoodRegrowthTuning(60f, 120f, 4f, 25f, 4, 8f, 0f, 0f);
        private const float MeanDelay = 90f;

        [Test]
        public void EveryDragonflyCanEatItsNeedForAsLongAsItLives()
        {
            for (int dragonflies = 1; dragonflies <= MarshEcosystemConfig.DefaultPlayerCap; dragonflies++)
                Assert.GreaterOrEqual(EatenPerMinuteEach(dragonflies), PreySupply.NeedPerMinute, dragonflies + " dragonflies");
        }

        /// <summary>
        /// Flies each dragonfly gets a minute, over ten minutes after the first five have used up the opening stock. Each
        /// tries for one of the living flies as often as the slack allows and goes without when there is none.
        /// </summary>
        private static float EatenPerMinuteEach(int dragonflies)
        {
            const float Dt = 0.5f;
            const float Settle = 300f;
            const float End = 900f;
            var random = new SeededNpcRandom(dragonflies * 131);
            float rate = PreySupply.RegrowRate(dragonflies, MeanDelay);
            int perArea = PreySupply.FliesPerArea(dragonflies);
            var areas = new FoodRegrowth[PreySupply.FlyAreas];
            for (int a = 0; a < areas.Length; a++)
            {
                areas[a] = new FoodRegrowth(Fly, Fly, Fly, random);
                for (int i = 0; i < perArea; i++)
                    areas[a].Add(FoodKind.Fly, new Vector3(Mathf.Lerp(-32f, 32f, random.NextUnitFloat()), 4f, a * 55f + Mathf.Lerp(-90f, -40f, random.NextUnitFloat())));
            }

            int eaten = 0;
            float tries = 0f;
            for (float now = 0f; now < End; now += Dt)
            {
                foreach (FoodRegrowth area in areas) area.Tick(now * rate, null);
                tries += dragonflies * PreySupply.NeedPerMinute * PreySupply.Slack / 60f * Dt;
                for (; tries >= 1f; tries--)
                {
                    int first = (int)(random.NextUnitFloat() * perArea * areas.Length);
                    for (int k = 0; k < perArea * areas.Length; k++)
                    {
                        int pick = (first + k) % (perArea * areas.Length);
                        FoodRegrowth area = areas[pick / perArea];
                        int id = pick % perArea;
                        if (!area.IsAlive(id)) continue;
                        area.Eat(id, now * rate, area.PositionOf(id));
                        if (now >= Settle) eaten++;
                        break;
                    }
                }
            }
            return eaten / ((End - Settle) / 60f) / dragonflies;
        }

        [Test]
        public void TheFlyCountGrowsWithDragonfliesAndStopsAtTheCap()
        {
            Assert.AreEqual(PreySupply.BaseFliesPerArea, PreySupply.FliesPerArea(0), "an empty marsh is stocked for one");
            Assert.AreEqual(PreySupply.BaseFliesPerArea, PreySupply.FliesPerArea(1));
            Assert.Greater(PreySupply.FliesPerArea(2), PreySupply.FliesPerArea(1));
            Assert.AreEqual(PreySupply.MaxFliesPerArea, PreySupply.FliesPerArea(12));
            Assert.AreEqual(PreySupply.MaxFliesPerArea, PreySupply.FliesPerArea(500));
        }

        [Test]
        public void RegrowthIsOnlyEverHurried()
        {
            Assert.AreEqual(1f, PreySupply.RegrowRate(1, 10f), "already quick enough");
            Assert.AreEqual(1f, PreySupply.RegrowRate(1, 0f));
        }
    }
}
