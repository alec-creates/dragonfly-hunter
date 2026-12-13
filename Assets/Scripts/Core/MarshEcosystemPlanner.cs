using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How many NPCs of one species to add or remove.
    /// Slot <c>i</c> is <see cref="SpeciesId"/> <c>i</c>.
    /// After a non-negative current count, <c>current + SpawnCount - DespawnCount == TargetTotal</c>.
    /// Spawn and despawn are never both positive.
    /// </summary>
    public readonly struct NpcPopulationDirective
    {
        public readonly SpeciesId Species;
        public readonly int SpawnCount;
        public readonly int DespawnCount;
        /// <summary>NPC count to hold after this directive. Real players are not included.</summary>
        public readonly int TargetTotal;

        public NpcPopulationDirective(SpeciesId species, int spawnCount, int despawnCount, int targetTotal)
        {
            Species = species;
            SpawnCount = spawnCount;
            DespawnCount = despawnCount;
            TargetTotal = targetTotal;
        }
    }

    /// <summary>
    /// How full a marsh should feel. Construct with <c>new</c> or <see cref="CreateDefault"/>.
    /// Arrays passed in are copied so a later edit of the caller's buffer cannot change a live planner.
    /// Counts are indexed by <see cref="SpeciesId"/>.
    /// </summary>
    public sealed class MarshEcosystemConfig
    {
        public const int DefaultPlayerCap = 12;
        public const int DefaultDragonflyTarget = 6;
        public const int DefaultDragonflyFloor = 0;
        public const int DefaultMothTarget = 10;
        /// <summary>Prey stays in the water even when the player cap is full, so hunters still have targets.</summary>
        public const int DefaultMothFloor = 4;
        public const int DefaultMantisTarget = 4;
        public const int DefaultMantisFloor = 0;

        private readonly int playerCap;
        private readonly int[] targetTotals;
        private readonly int[] minimumNpcFloors;

        public MarshEcosystemConfig(int playerCap, int[] targetTotals, int[] minimumNpcFloors)
        {
            if (playerCap < 1)
                throw new ArgumentOutOfRangeException(nameof(playerCap), "Marsh player cap must be at least 1.");
            if (targetTotals == null) throw new ArgumentNullException(nameof(targetTotals));
            if (minimumNpcFloors == null) throw new ArgumentNullException(nameof(minimumNpcFloors));

            int count = SpeciesCatalog.Count;
            if (targetTotals.Length != count || minimumNpcFloors.Length != count)
                throw new ArgumentException("Population arrays need one entry per SpeciesId.");

            this.playerCap = playerCap;
            this.targetTotals = new int[count];
            this.minimumNpcFloors = new int[count];
            for (int i = 0; i < count; i++)
            {
                int target = targetTotals[i];
                int floor = minimumNpcFloors[i];
                if (target < 0 || floor < 0)
                    throw new ArgumentOutOfRangeException(nameof(targetTotals), "Population counts cannot be negative.");
                if (floor > target)
                    throw new ArgumentException("NPC floor cannot exceed the ecosystem target for " + (SpeciesId)i + ".");
                this.targetTotals[i] = target;
                this.minimumNpcFloors[i] = floor;
            }
        }

        public int PlayerCap => playerCap;

        public int TargetTotal(SpeciesId species) => targetTotals[Index(species)];

        public int MinimumNpcFloor(SpeciesId species) => minimumNpcFloors[Index(species)];

        /// <summary>
        /// Twelve player slots, matching the Phase 2 lobby cap.
        /// An empty marsh fills to the species targets. A full one keeps the moth floor and lets predator NPCs leave.
        /// </summary>
        public static MarshEcosystemConfig CreateDefault()
        {
            int count = SpeciesCatalog.Count;
            int[] targets = new int[count];
            int[] floors = new int[count];
            targets[(int)SpeciesId.Dragonfly] = DefaultDragonflyTarget;
            floors[(int)SpeciesId.Dragonfly] = DefaultDragonflyFloor;
            targets[(int)SpeciesId.Moth] = DefaultMothTarget;
            floors[(int)SpeciesId.Moth] = DefaultMothFloor;
            targets[(int)SpeciesId.PrayingMantis] = DefaultMantisTarget;
            floors[(int)SpeciesId.PrayingMantis] = DefaultMantisFloor;
            return new MarshEcosystemConfig(DefaultPlayerCap, targets, floors);
        }

        private static int Index(SpeciesId species)
        {
            int index = (int)species;
            if ((uint)index >= (uint)SpeciesCatalog.Count)
                throw new ArgumentOutOfRangeException(nameof(species));
            return index;
        }
    }

    /// <summary>
    /// Baseline movement for an NPC of one species. Built once from <see cref="FoodChain"/>.
    /// <see cref="AggroRadius"/> is the strike distance before stat multipliers.
    /// A species nothing can prey on keeps a zero flee radius; a species that hunts player bugs keeps a strike radius.
    /// </summary>
    public readonly struct NpcSpeciesProfile
    {
        public readonly SpeciesId Species;
        public readonly float PatrolSpeed;
        public readonly float FleeRadius;
        public readonly float AggroRadius;
        public readonly float RespawnCooldown;
        /// <summary>True when some player bug can prey on this species.</summary>
        public readonly bool IsThreatAware;
        /// <summary>True when this species can prey on some player bug.</summary>
        public readonly bool HuntsPlayerBugs;

        private static readonly NpcSpeciesProfile[] BySpecies;

        static NpcSpeciesProfile()
        {
            int count = SpeciesCatalog.Count;
            NpcSpeciesProfile[] built = new NpcSpeciesProfile[count];
            for (int i = 0; i < count; i++)
                built[i] = Build((SpeciesId)i);
            BySpecies = built;
        }

        private NpcSpeciesProfile(
            SpeciesId species,
            float patrolSpeed,
            float fleeRadius,
            float aggroRadius,
            float respawnCooldown,
            bool isThreatAware,
            bool huntsPlayerBugs)
        {
            Species = species;
            PatrolSpeed = patrolSpeed;
            FleeRadius = fleeRadius;
            AggroRadius = aggroRadius;
            RespawnCooldown = respawnCooldown;
            IsThreatAware = isThreatAware;
            HuntsPlayerBugs = huntsPlayerBugs;
        }

        public static NpcSpeciesProfile Get(SpeciesId species)
        {
            if (!TryGet(species, out NpcSpeciesProfile profile))
                throw new ArgumentOutOfRangeException(nameof(species));
            return profile;
        }

        public static bool TryGet(SpeciesId species, out NpcSpeciesProfile profile)
        {
            int index = (int)species;
            if ((uint)index >= (uint)BySpecies.Length)
            {
                profile = default;
                return false;
            }
            profile = BySpecies[index];
            return true;
        }

        private static NpcSpeciesProfile Build(SpeciesId species)
        {
            float patrol;
            float flee;
            float aggro;
            float respawn;
            switch (species)
            {
                case SpeciesId.Moth:
                    // Prey returns quickly so a thin lobby still has something to hunt.
                    patrol = 2.5f;
                    flee = 8f;
                    aggro = 0f;
                    respawn = 4f;
                    break;
                case SpeciesId.Dragonfly:
                    patrol = 5f;
                    flee = 6f;
                    aggro = 3f;
                    respawn = 12f;
                    break;
                case SpeciesId.PrayingMantis:
                    patrol = 1.25f;
                    flee = 0f;
                    aggro = MantisRules.LungeRange;
                    respawn = 18f;
                    break;
                default:
                    throw new InvalidOperationException("NPC profile missing for " + species + ".");
            }

            ScanFoodChain(species, out bool threatAware, out bool hunts);
            if (patrol <= 0f || respawn <= 0f)
                throw new InvalidOperationException("NPC profile for " + species + " needs patrol speed and a respawn cooldown.");
            if (threatAware && flee <= 0f)
                throw new InvalidOperationException(species + " can be prey but has no flee radius.");
            if (!threatAware && flee != 0f)
                throw new InvalidOperationException(species + " has a flee radius but nothing hunts it.");
            if (hunts && aggro <= 0f)
                throw new InvalidOperationException(species + " hunts player bugs but has no strike radius.");
            if (!hunts && aggro != 0f)
                throw new InvalidOperationException(species + " does not hunt player bugs but has a strike radius.");

            return new NpcSpeciesProfile(species, patrol, flee, aggro, respawn, threatAware, hunts);
        }

        private static void ScanFoodChain(SpeciesId self, out bool threatAware, out bool hunts)
        {
            threatAware = false;
            hunts = false;
            int count = SpeciesCatalog.Count;
            for (int i = 0; i < count; i++)
            {
                SpeciesId other = (SpeciesId)i;
                if (FoodChain.CanPreyOn(other, self)) threatAware = true;
                if (FoodChain.CanPreyOn(self, other)) hunts = true;
            }
        }
    }

    /// <summary>
    /// NPC backfill for one marsh. Construct with <c>new</c>. There is no singleton and no scene lookup.
    /// <see cref="Plan"/> only writes the caller buffer.
    /// Any real player, of any species, shrinks the NPC cast toward each species floor.
    /// Players of a species also replace that species' own NPCs, and the floor still holds
    /// so moths remain when the lobby is full.
    /// </summary>
    public sealed class MarshEcosystemPlanner
    {
        private readonly MarshEcosystemConfig config;

        public MarshEcosystemPlanner(MarshEcosystemConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            this.config = config;
        }

        public MarshEcosystemConfig Config => config;

        public void Plan(int[] playerCounts, int[] npcCounts, NpcPopulationDirective[] into)
        {
            if (playerCounts == null) throw new ArgumentNullException(nameof(playerCounts));
            if (npcCounts == null) throw new ArgumentNullException(nameof(npcCounts));
            if (into == null) throw new ArgumentNullException(nameof(into));
            Plan((ReadOnlySpan<int>)playerCounts, (ReadOnlySpan<int>)npcCounts, (Span<NpcPopulationDirective>)into);
        }

        public void Plan(ReadOnlySpan<int> playerCounts, ReadOnlySpan<int> npcCounts, Span<NpcPopulationDirective> into)
        {
            int count = SpeciesCatalog.Count;
            if (playerCounts.Length < count)
                throw new ArgumentException("Need one player count per SpeciesId.", nameof(playerCounts));
            if (npcCounts.Length < count)
                throw new ArgumentException("Need one NPC count per SpeciesId.", nameof(npcCounts));
            if (into.Length < count)
                throw new ArgumentException("Need one directive slot per SpeciesId.", nameof(into));

            int openSlots = OpenSlots(playerCounts, count);
            for (int i = 0; i < count; i++)
            {
                SpeciesId species = (SpeciesId)i;
                int playersHere = NonNegative(playerCounts[i]);
                int npcsHere = NonNegative(npcCounts[i]);
                int desired = DesiredNpcs(species, playersHere, openSlots);
                int spawn = desired > npcsHere ? desired - npcsHere : 0;
                int despawn = npcsHere > desired ? npcsHere - desired : 0;
                into[i] = new NpcPopulationDirective(species, spawn, despawn, desired);
            }
        }

        private int OpenSlots(ReadOnlySpan<int> playerCounts, int count)
        {
            long total = 0;
            for (int i = 0; i < count; i++)
            {
                int players = playerCounts[i];
                if (players > 0) total += players;
            }
            if (total >= config.PlayerCap) return 0;
            return config.PlayerCap - (int)total;
        }

        private int DesiredNpcs(SpeciesId species, int playersHere, int openSlots)
        {
            int floor = config.MinimumNpcFloor(species);
            int headroom = config.TargetTotal(species) - floor;
            int scaled = ScaleHeadroom(headroom, openSlots, config.PlayerCap);
            long desired = (long)floor + scaled - playersHere;
            if (desired < floor) desired = floor;
            if (desired > int.MaxValue) desired = int.MaxValue;
            return (int)desired;
        }

        /// <summary>
        /// Open slots over the player cap, rounded rather than truncated.
        /// A full cap yields zero headroom. An empty marsh yields the whole headroom.
        /// </summary>
        private static int ScaleHeadroom(int headroom, int openSlots, int playerCap)
        {
            return (int)(((long)headroom * openSlots + playerCap / 2) / playerCap);
        }

        private static int NonNegative(int count) => count > 0 ? count : 0;
    }
}
