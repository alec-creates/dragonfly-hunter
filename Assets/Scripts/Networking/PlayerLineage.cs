using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;
#if UNITY_EDITOR
using Unity.Multiplayer.PlayMode;
#endif

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The combat lineage of a player's bugs: one id for every life and stage of a lineage, so family can't bite
    /// family. The local player's id is the save's <see cref="LineageData.LineageId"/> (minted by
    /// <see cref="LineageIdentity"/> on load, and a fresh one when a death starts a new lineage). In a shared marsh
    /// each owner sends its id with its spawn request and the host stamps it on the networked bug before spawning,
    /// so every machine sees the same family. NPC backfill is 0 (unaffiliated).
    /// Multiplayer Play Mode's virtual players share the main Editor's lineage.json, so a virtual player mixes its
    /// own folder name into the save id; otherwise both windows would be one family and could never bite each other.
    /// </summary>
    public static class PlayerLineage
    {
        /// <summary>Fallback when there is no save yet (a scene played without a GameSession).</summary>
        public const int Offline = 1;

        /// <summary>This machine's lineage id: the save id, made distinct per Multiplayer Play Mode virtual player.</summary>
        public static int Local
        {
            get
            {
                int saved = GameSession.Exists ? GameSession.Instance.Lineage.LineageId : 0;
                if (saved <= 0) return Offline;
                int salt = VirtualPlayerSalt();
                if (salt == 0) return saved;
                int mixed = (saved ^ salt) & int.MaxValue;
                return mixed == 0 || mixed == saved ? (saved % (int.MaxValue - 1)) + 1 : mixed;
            }
        }

        /// <summary>
        /// The stand-in for a networked bug whose owner has not sent an id: its connection (client id + 1).
        /// Offline that is <see cref="Local"/>.
        /// </summary>
        public static int Of(NetworkBehaviour bug)
        {
            if (bug == null || !bug.IsSpawned) return Local;
            ulong id = bug.OwnerClientId + 1;
            return id > int.MaxValue ? int.MaxValue : (int)id;
        }

        /// <summary>The id a networked bug reports: the one its owner sent with the spawn request, or the stand-in.</summary>
        public static int Resolve(int sent, NetworkBehaviour bug) => sent > 0 ? sent : Of(bug);

        /// <summary>Non-zero only in a Multiplayer Play Mode virtual player: a stable hash of its Library/VP folder.</summary>
        private static int VirtualPlayerSalt()
        {
#if UNITY_EDITOR
            if (CurrentPlayer.IsMainEditor) return 0;
            string folder = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(Application.dataPath));
            unchecked
            {
                // FNV-1a: string.GetHashCode is not stable between runs.
                int hash = (int)2166136261;
                for (int i = 0; i < folder.Length; i++) hash = (hash ^ folder[i]) * 16777619;
                return hash == 0 ? 0x2c1b3c6d : hash;
            }
#else
            return 0;
#endif
        }
    }
}
