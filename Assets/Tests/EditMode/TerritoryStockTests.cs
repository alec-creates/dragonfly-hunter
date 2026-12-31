using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class TerritoryStockTests
    {
        private const int Areas = 3;
        private static readonly Vector3 Middle = new Vector3(0f, 4f, 0f);

        private static TerritoryStock NewStock() => new TerritoryStock(new Rect(-34f, -104f, 68f, 208f));

        private static FoodRegrowth NewArea(int index, int flies)
        {
            var tuning = new FoodRegrowthTuning(60f, 120f, 4f, 25f, 4);
            var area = new FoodRegrowth(tuning, tuning, tuning, new SeededNpcRandom(index + 1));
            for (int i = 0; i < flies; i++) area.Add(FoodKind.Fly, new Vector3(i * 8f - 24f, 4f, 60f + index * 15f));
            return area;
        }

        [Test]
        public void ACrownedCamperIsFed_WithoutEmptyingTheRestOfTheMarsh()
        {
            TerritoryStock stock = NewStock();
            int perArea = PreySupply.FliesPerArea(1);
            var areas = new FoodRegrowth[Areas];
            var shares = new TerritoryShare[Areas];
            // Kept apart from the shares' own count: sent to the middle and not seen elsewhere since.
            var away = new bool[Areas, perArea];
            for (int a = 0; a < Areas; a++)
            {
                areas[a] = NewArea(a, perArea);
                shares[a] = new TerritoryShare(stock);
                shares[a].Reset(perArea);
            }

            Assert.IsFalse(stock.WantsFly(shares[0], 0f, 0), "Nothing is sent before a bug wears the crown.");
            int eaten = 0;
            var here = new List<(int area, int slot)>();
            for (float now = 0f; now <= 780f; now += 0.5f)
            {
                // The crown falls after ten minutes; the longest regrowth is two.
                stock.IsHeld = now <= 600f;
                here.Clear();
                int free = 0;
                for (int a = 0; a < Areas; a++)
                {
                    areas[a].Tick(now, null);
                    for (int i = 0; i < perArea; i++)
                    {
                        bool alive = areas[a].IsAlive(i);
                        bool inside = stock.Contains(alive ? areas[a].PositionOf(i) : areas[a].AnchorOf(i));
                        if (alive && !inside)
                        {
                            away[a, i] = false;
                            shares[a].Return(i);
                        }
                        shares[a].Track(i, alive, alive, false, areas[a].AnchorOf(i), alive && inside);
                        if (!inside && !away[a, i]) free++;
                        if (alive && inside) here.Add((a, i));
                    }
                }
                Assert.GreaterOrEqual(free, 14, $"At {now} s too little of the marsh's 21 flies is left for everywhere else.");
                if (now == 780f) Assert.AreEqual(Areas * perArea, free, "Every fly sent there goes home once the crown has fallen.");

                for (int a = 0; a < Areas; a++)
                {
                    if (!stock.WantsFly(shares[a], now, here.Count)) continue;
                    int spare = -1;
                    for (int i = 0; i < perArea && spare < 0; i++)
                    {
                        if (areas[a].IsAlive(i) && !stock.Contains(areas[a].PositionOf(i))) spare = i;
                    }
                    if (spare < 0) continue;
                    areas[a].SetPosition(spare, Middle);
                    away[a, spare] = true;
                    shares[a].Lend(spare, now);
                    here.Add((a, spare));
                }

                // A fly every four seconds, as fast as a good hunter catches them.
                if (here.Count == 0 || now % 4f != 0f) continue;
                (int area, int slot) = here[0];
                if (shares[area].GoesHome(slot, Middle)) areas[area].Eat(slot, now);
                else areas[area].Eat(slot, now, Middle);
                eaten++;
            }

            Assert.GreaterOrEqual(eaten, 30, "The camper still finds something to eat.");
        }

        [Test]
        public void FliesNoLongerNeeded_DoNotHoldTheBudget_NorReturnPastIt()
        {
            TerritoryStock stock = NewStock();
            int flies = TerritoryStock.FlyBudget;
            FoodRegrowth area = NewArea(0, flies);
            var share = new TerritoryShare(stock);
            share.Reset(flies);
            // One lent, the others caught in the circle: all grow back, but some dragonflies have left and none is needed.
            share.Lend(0, 0f);
            area.Eat(0, 0f);
            for (int i = 1; i < flies; i++) area.Eat(i, 0f, Middle);
            for (int i = 0; i < flies; i++) share.Track(i, false, false, false, area.AnchorOf(i), false);
            for (int i = 0; i < flies; i++) share.Track(i, false, true, false, area.AnchorOf(i), false);
            Assert.AreEqual(flies, stock.CommittedFlies, "Flies that wait to be out of sight keep their places.");

            for (int i = 0; i < flies; i++) share.Track(i, false, true, true, area.AnchorOf(i), false);
            Assert.AreEqual(0, stock.CommittedFlies, "Flies nobody needs give theirs up.");

            var other = new TerritoryShare(stock);
            other.Reset(flies);
            for (int i = 0; i < flies; i++) other.Lend(i, 0f);
            Assert.IsFalse(share.MayReturn(1, Middle, Middle), "A full circle takes none of them back.");
        }

        [Test]
        public void AFlyKeptOutByAFullCircle_ComesBackElsewhere_WithoutWaitingForRoom()
        {
            TerritoryStock stock = NewStock();
            FoodRegrowth area = NewArea(0, 1);
            var share = new TerritoryShare(stock);
            share.Reset(1);
            area.Eat(0, 0f, Middle);
            const float Regrown = 200f;
            area.Tick(Regrown, null);
            var camped = new TerritoryShare(stock);
            camped.Reset(TerritoryStock.FlyBudget);
            for (int i = 0; i < TerritoryStock.FlyBudget; i++) camped.Lend(i, Regrown);
            Assert.IsFalse(share.MayReturn(0, area.PositionOf(0), area.AnchorOf(0)), "The circle is full and stays full.");

            Assert.IsFalse(share.TryRehome(0, area, Regrown, Middle), "Another spot in the circle is no help.");
            Assert.IsTrue(share.TryRehome(0, area, Regrown, new Vector3(0f, 4f, 60f)));
            area.Tick(Regrown + 0.5f, null);
            share.Track(0, false, area.IsAlive(0), false, area.AnchorOf(0), false);

            Assert.IsTrue(area.IsAlive(0), "It has already waited its regrowth delay.");
            Assert.IsTrue(share.MayReturn(0, area.PositionOf(0), area.AnchorOf(0)), "It returns while the circle is still full.");
            Assert.AreEqual(TerritoryStock.FlyBudget, stock.CommittedFlies, "It takes no place in the budget.");
        }
    }
}
