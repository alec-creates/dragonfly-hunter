using DragonflyHunter.Core;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// One player as every machine sees them in the Arena, from the host's last state message: their scoreboard row
    /// (<see cref="ArenaStanding"/>), display name, worn build and, during the pick phase, their offer.
    /// </summary>
    public sealed class ArenaPlayerView
    {
        public ulong Id;
        public string Name = "";
        public SpeciesId Species;
        public int RoundWins;
        public int Kills;
        public int Deaths;
        public bool IsAlive;
        public float Health;
        public float SpawnProtection;
        public bool HasPicked;
        public bool LostLastRound;
        public bool WantsRematch;
        /// <summary>Part ids in slot order.</summary>
        public string[] Build = System.Array.Empty<string>();
        /// <summary>Offered part ids while the pick phase is open, otherwise empty.</summary>
        public string[] Offer = System.Array.Empty<string>();
    }
}
