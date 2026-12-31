using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// A bug living in the shared marsh, player-controlled or (from Phase 3) an NPC. Shared prey and
    /// predators react to these through <see cref="MarshBugs"/> instead of walking connected players,
    /// so NPC bugs plug in without changing birds or flies.
    /// </summary>
    public interface IMarshBug
    {
        /// <summary>The bug's root transform, for distance checks and aiming.</summary>
        Transform Body { get; }
        SpeciesId Species { get; }
        /// <summary>True for a player's bug; false for an NPC.</summary>
        bool IsPlayerControlled { get; }
        /// <summary>
        /// The bug's family for combat: one stable non-zero id shared by all of a player's bugs, 0 for NPC backfill.
        /// Bugs that share a non-zero lineage cannot hurt each other.
        /// </summary>
        int LineageId { get; }
        /// <summary>True while prey should flee it and predators may hunt it.</summary>
        bool IsHuntable { get; }
        /// <summary>Current velocity, for predators leading their attack.</summary>
        Vector3 Velocity { get; }
        /// <summary>The parts behind its stats: its species' defaults, or its Arena build. Null for something with no body (a plant's strike).</summary>
        PartBuild Build { get; }
        /// <summary>True while a defence (Molt Husk) is stunning the predators hunting it.</summary>
        bool StunsPredators { get; }
    }
}
