using Unity.Netcode;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The combat lineage of a player's bugs. A lineage is played by one player at a time, so in a shared marsh
    /// it is that player's connection (client id + 1, never 0) and stays the same through every life and stage
    /// they play in the session. Offline the only player is lineage <see cref="Offline"/>. NPC backfill is 0.
    /// The save has no lineage id of its own, and two Multiplayer Play Mode windows share one save file, so an id
    /// stored there would make two test players one family who could never bite each other.
    /// </summary>
    public static class PlayerLineage
    {
        public const int Offline = 1;

        public static int Of(NetworkBehaviour bug)
        {
            if (bug == null || !bug.IsSpawned) return Offline;
            ulong id = bug.OwnerClientId + 1;
            return id > int.MaxValue ? int.MaxValue : (int)id;
        }
    }
}
