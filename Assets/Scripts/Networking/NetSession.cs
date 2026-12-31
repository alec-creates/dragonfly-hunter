using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>Who simulates the shared marsh right now.</summary>
    public enum WorldRole
    {
        /// <summary>No network session: everything runs locally, as in single-player.</summary>
        Offline,
        /// <summary>Host or server: this machine runs prey and predators and spawns them for everyone.</summary>
        Authority,
        /// <summary>Client: prey and predators arrive from the host and are only displayed here.</summary>
        Remote,
    }

    /// <summary>
    /// Read-only questions about the current Netcode session. Gameplay asks these instead of
    /// touching <see cref="NetworkManager"/> directly, so single-player keeps working when no
    /// NetworkManager exists or no session has started.
    /// </summary>
    public static class NetSession
    {
        public static bool IsActive
        {
            get
            {
                NetworkManager manager = NetworkManager.Singleton;
                return manager != null && manager.IsListening;
            }
        }

        private static bool solo;

        // Domain reload is off in this project, so statics outlive a play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => solo = false;

        /// <summary>
        /// The session is the private host an offline mantis is played on: nobody can join it, so it may pause and it keeps
        /// the offline clocks. <see cref="NetworkConnectUI"/> says when it starts and ends one.
        /// </summary>
        public static bool IsSolo
        {
            get => solo && IsActive;
            internal set => solo = value;
        }

        /// <summary>In a session other players are in or can join. Its world never pauses.</summary>
        public static bool IsShared => IsActive && !solo;

        public static WorldRole Role
        {
            get
            {
                NetworkManager manager = NetworkManager.Singleton;
                if (manager == null || !manager.IsListening) return WorldRole.Offline;
                return manager.IsServer ? WorldRole.Authority : WorldRole.Remote;
            }
        }

        /// <summary>True offline and on the host: this machine decides what prey and predators do.</summary>
        public static bool HasWorldAuthority => Role != WorldRole.Remote;

        /// <summary>True when the object belongs to this machine's player, or when there is no session.</summary>
        public static bool IsLocallyOwned(Component component)
        {
            if (!IsActive) return true;
            return component.TryGetComponent(out NetworkObject networkObject) && networkObject.IsOwner;
        }

        /// <summary>Spawns a freshly instantiated object for every client when this machine is the host.</summary>
        public static void SpawnIfAuthority(GameObject instance)
        {
            if (Role != WorldRole.Authority) return;
            if (instance.TryGetComponent(out NetworkObject networkObject)) networkObject.Spawn(true);
            else Debug.LogWarning($"{instance.name} has no NetworkObject, so clients will not see it.", instance);
        }

        /// <summary>Removes a spawned or local object the right way for the current session.</summary>
        public static void Remove(GameObject instance)
        {
            if (instance == null) return;
            if (instance.TryGetComponent(out NetworkObject networkObject) && networkObject.IsSpawned)
            {
                if (Role == WorldRole.Authority) networkObject.Despawn(true);
                return; // a client never destroys a spawned object; the host's despawn does it
            }
            Object.Destroy(instance);
        }
    }
}
