using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How much of the marsh's prey may gather in the apex territory beyond its ordinary turn as a hotspot. One per
    /// generated marsh, shared by every spawner, and only used where the world is decided. Extra prey comes only while a
    /// bug wears the crown. A fly sent here is borrowed: once eaten it grows back at its own home, and it counts against
    /// <see cref="FlyBudget"/> until it has. So a crowned bug can feed for a defense, and the rest of the marsh keeps its flies.
    /// </summary>
    public sealed class TerritoryStock
    {
        /// <summary>Flies are sent only while fewer than this many live here.</summary>
        public const int FliesWanted = 3;
        /// <summary>
        /// The most fly slots, of all areas together, tied up here at once: living here, growing back here, or borrowed and
        /// not yet back home. A third of a lone player's marsh.
        /// </summary>
        public const int FlyBudget = 7;
        /// <summary>Seconds between two flies sent here, whichever area sends them.</summary>
        public const float FlySeconds = 5f;
        /// <summary>Moths kept here for a mantis, and how many when the marsh is down to its fewest moths.</summary>
        public const int MothsWanted = 2;
        public const int MothsWantedAtFloor = 1;
        /// <summary>Seconds between two moths sent here.</summary>
        public const float MothSeconds = 15f;

        private readonly Rect playable;
        private float nextFly;
        private float nextMoth;
        private object lastSender;

        public TerritoryStock(Rect playable) => this.playable = playable;

        /// <summary>The territory's middle, world X/Z.</summary>
        public Vector2 Middle => ApexTerritory.CenterOf(playable);

        /// <summary>A bug wears the crown, as this machine sees it.</summary>
        public bool IsHeld { get; set; }

        /// <summary>Fly slots tied up here, summed over the areas. Each area adds its own changes.</summary>
        public int CommittedFlies { get; set; }

        public bool Contains(Vector3 position) => ApexTerritory.Contains(playable, position);

        /// <summary>
        /// Whether the area <paramref name="sender"/> may send a fly now. The area that sent the last one waits a turn longer,
        /// so the others go first and one side of the marsh does not pay for all of them.
        /// </summary>
        public bool WantsFly(object sender, float now, int livingHere) =>
            IsHeld && now >= nextFly + (ReferenceEquals(sender, lastSender) ? FlySeconds : 0f)
            && livingHere < FliesWanted && CommittedFlies < FlyBudget;

        public void FlySent(object sender, float now)
        {
            lastSender = sender;
            nextFly = now + FlySeconds;
        }

        /// <summary>
        /// Whether an eaten fly grows back at its old home and not where it was caught: a borrowed one always, and one that was
        /// only passing through (its slot is not <paramref name="committed"/>) when the budget is full.
        /// </summary>
        public bool GoesHome(Vector3 caughtAt, bool borrowed, bool committed) =>
            borrowed || (!committed && CommittedFlies >= FlyBudget && Contains(caughtAt));

        /// <param name="mothTarget">How many NPC moths the whole marsh should have now.</param>
        public bool WantsMoth(float now, int livingHere, int mothTarget) =>
            IsHeld && now >= nextMoth
            && livingHere < (mothTarget <= MarshEcosystemConfig.DefaultMothFloor ? MothsWantedAtFloor : MothsWanted);

        public void MothSent(float now) => nextMoth = now + MothSeconds;
    }
}
