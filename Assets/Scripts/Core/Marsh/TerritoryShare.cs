using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One fly area's part of the <see cref="TerritoryStock"/>: which of its slots the apex territory ties up. A slot counts
    /// while its fly lives there, grows back there, or was lent and is not home yet. One that grew
    /// back and only waits to be out of sight keeps its place, but one the marsh no longer needs gives it up, and must find
    /// room again to return, or a new home outside.
    /// </summary>
    public sealed class TerritoryShare
    {
        private readonly TerritoryStock stock;
        private bool[] lent = new bool[0];
        private bool[] counted = new bool[0];

        public TerritoryShare(TerritoryStock stock) => this.stock = stock;

        /// <summary>Starts over with this many slots, none tied up.</summary>
        public void Reset(int slots)
        {
            for (int i = 0; i < counted.Length; i++) Count(i, false);
            lent = new bool[slots];
            counted = new bool[slots];
        }

        public void Grow(int slots)
        {
            Array.Resize(ref lent, slots);
            Array.Resize(ref counted, slots);
        }

        /// <summary>Brings one slot's count up to date.</summary>
        /// <param name="inMarsh">Its fly is in the marsh.</param>
        /// <param name="regrown">Its fly is not eaten, whether or not it is in the marsh.</param>
        /// <param name="spare">The area has all the flies it needs without this slot.</param>
        /// <param name="anchor">Where it grows back, or last did.</param>
        /// <param name="livesHere">Its fly is in the marsh and roams the territory.</param>
        public void Track(int slot, bool inMarsh, bool regrown, bool spare, Vector3 anchor, bool livesHere)
        {
            if (inMarsh || !regrown) Count(slot, lent[slot] || livesHere || stock.Contains(anchor));
            else if (spare) Count(slot, false);
        }

        /// <summary>Whether the slot's regrown fly may return to the marsh now: one that would live in the territory needs room in the budget.</summary>
        public bool MayReturn(int slot, Vector3 position, Vector3 anchor) =>
            Others(slot) < TerritoryStock.FlyBudget || !(stock.Contains(position) || stock.Contains(anchor));

        /// <summary>
        /// Gives a regrown fly the full budget keeps out (<see cref="MayReturn"/>) a new home at <paramref name="spot"/>, so
        /// it does not wait for room that a camper may never leave. It has served its regrowth delay, so it is due at the next
        /// tick, under the usual area cap. False, and nothing changes, when the spot is in the territory too.
        /// </summary>
        public bool TryRehome(int slot, FoodRegrowth regrowth, float now, Vector3 spot)
        {
            if (stock.Contains(spot)) return false;
            return regrowth.Eat(slot, now - regrowth.TuningFor(FoodKind.Fly).MaxDelay, spot);
        }

        /// <summary>The slot's fly was sent to the territory.</summary>
        public void Lend(int slot, float now)
        {
            lent[slot] = true;
            Count(slot, true);
            stock.FlySent(this, now);
        }

        /// <summary>The slot's fly is back from a loan, or was called elsewhere.</summary>
        public void Return(int slot) => lent[slot] = false;

        /// <summary>
        /// Whether the slot's eaten fly grows back at its old home and not where it was caught: a lent one always, and any other
        /// caught in the territory when the rest of the budget is already used.
        /// </summary>
        public bool GoesHome(int slot, Vector3 caughtAt) =>
            lent[slot] || (Others(slot) >= TerritoryStock.FlyBudget && stock.Contains(caughtAt));

        // The slots tied up besides this one.
        private int Others(int slot) => stock.CommittedFlies - (counted[slot] ? 1 : 0);

        private void Count(int slot, bool now)
        {
            if (counted[slot] == now) return;
            counted[slot] = now;
            stock.CommittedFlies += now ? 1 : -1;
        }
    }
}
