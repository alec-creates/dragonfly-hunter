using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class TerritoryStockTests
    {
        private const int Areas = 3;

        [Test]
        public void ACrownedCamperIsFed_WithoutEmptyingTheRestOfTheMarsh()
        {
            var stock = new TerritoryStock(new Rect(-34f, -104f, 68f, 208f));
            var middle = new Vector3(stock.Middle.x, 4f, stock.Middle.y);
            int perArea = PreySupply.FliesPerArea(1);
            var tuning = new FoodRegrowthTuning(60f, 120f, 4f, 25f, 4);
            var areas = new FoodRegrowth[Areas];
            var borrowed = new bool[Areas, perArea];
            for (int a = 0; a < Areas; a++)
            {
                areas[a] = new FoodRegrowth(tuning, tuning, tuning, new SeededNpcRandom(a + 1));
                for (int i = 0; i < perArea; i++) areas[a].Add(FoodKind.Fly, new Vector3(i * 8f - 24f, 4f, 60f + a * 15f));
            }

            Assert.IsFalse(stock.WantsFly(areas[0], 0f, 0), "Nothing is sent before a bug wears the crown.");
            int eaten = 0;
            var here = new List<(int area, int slot)>();
            for (float now = 0f; now <= 780f; now += 0.5f)
            {
                // The crown falls after ten minutes; the longest regrowth is two.
                stock.IsHeld = now <= 600f;
                here.Clear();
                stock.CommittedFlies = 0;
                for (int a = 0; a < Areas; a++)
                {
                    areas[a].Tick(now, null);
                    for (int i = 0; i < perArea; i++)
                    {
                        bool alive = areas[a].IsAlive(i);
                        bool inside = stock.Contains(alive ? areas[a].PositionOf(i) : areas[a].AnchorOf(i));
                        if (alive && !inside) borrowed[a, i] = false;
                        if (inside || borrowed[a, i]) stock.CommittedFlies++;
                        if (alive && inside) here.Add((a, i));
                    }
                }
                Assert.LessOrEqual(stock.CommittedFlies, TerritoryStock.FlyBudget, $"At {now} s the territory ties up too many flies.");

                for (int a = 0; a < Areas; a++)
                {
                    if (!stock.WantsFly(areas[a], now, here.Count)) continue;
                    int spare = -1;
                    for (int i = 0; i < perArea && spare < 0; i++)
                    {
                        if (areas[a].IsAlive(i) && !stock.Contains(areas[a].PositionOf(i))) spare = i;
                    }
                    if (spare < 0) continue;
                    areas[a].SetPosition(spare, middle);
                    borrowed[a, spare] = true;
                    stock.FlySent(areas[a], now);
                    stock.CommittedFlies++;
                    here.Add((a, spare));
                }

                // A fly every four seconds, as fast as a good hunter catches them.
                if (here.Count == 0 || now % 4f != 0f) continue;
                (int area, int slot) = here[0];
                if (stock.GoesHome(middle, borrowed[area, slot], true)) areas[area].Eat(slot, now);
                else areas[area].Eat(slot, now, middle);
                eaten++;
            }

            Assert.GreaterOrEqual(eaten, 30, "The camper still finds something to eat.");
            Assert.AreEqual(0, stock.CommittedFlies, "Every fly sent there goes home once the crown has fallen.");
        }
    }
}
