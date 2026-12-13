using System.Text;
using DragonflyHunter.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Spawns a player's bug only after they pick a species, instead of NGO's automatic player prefab.
    /// Connection approval admits up to <see cref="MarshSessionConfig.MaxPlayers"/> players on the host's game
    /// version (sent as the connection payload) and never creates a player object; the client then asks the host for its species with a named message, and the host spawns
    /// the matching prefab as that client's player object. Every new life after a death is a fresh spawn
    /// from here, so Phase 3 can pick a juvenile body and its habitat (pond, grass, reeds) in one place:
    /// <see cref="PrefabFor"/> and <see cref="SpawnPosition"/>. Plain C#: the connect panel owns one.
    /// </summary>
    public sealed class MarshPlayerSpawner
    {
        private const string SpawnMessage = "marsh-spawn";

        private readonly NetworkManager manager;
        private readonly GameObject dragonflyPrefab;
        private readonly string version;
        private bool handlerRegistered;

        public MarshPlayerSpawner(NetworkManager manager)
        {
            this.manager = manager;
            // The scene's NetworkManager keeps the dragonfly as its player prefab so it stays registered
            // as a network prefab; approval below stops NGO from spawning it automatically.
            dragonflyPrefab = manager.NetworkConfig.PlayerPrefab;
            manager.NetworkConfig.ConnectionApproval = true;
            // Quick Play and the browser already skip other versions; this also covers join codes.
            version = Application.version;
            manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(version);
            manager.ConnectionApprovalCallback = Approve;
            manager.OnServerStarted += RegisterHandler;
            manager.OnServerStopped += UnregisterHandler;
        }

        /// <summary>True for species that have a marsh body. Moth and Praying Mantis arrive later.</summary>
        public bool IsPlayable(SpeciesId species) => PrefabFor(species) != null;

        /// <summary>True once this machine's player bug is in the marsh.</summary>
        public bool HasLocalBug => LocalBugId != ulong.MaxValue;

        /// <summary>Network id of this machine's player bug, or ulong.MaxValue when it has none.</summary>
        public ulong LocalBugId
        {
            get
            {
                if (!manager.IsListening || manager.SpawnManager == null) return ulong.MaxValue;
                NetworkObject player = manager.SpawnManager.GetLocalPlayerObject();
                return player != null ? player.NetworkObjectId : ulong.MaxValue;
            }
        }

        /// <summary>Asks the host to spawn this machine's bug as the given species, replacing any bug it already has.</summary>
        public void RequestSpawn(SpeciesId species)
        {
            if (!manager.IsListening) return;
            if (manager.IsServer)
            {
                Spawn(manager.LocalClientId, species);
                return;
            }

            using var writer = new FastBufferWriter(sizeof(int), Allocator.Temp);
            writer.WriteValueSafe((int)species);
            manager.CustomMessagingManager.SendNamedMessage(SpawnMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.Reliable);
        }

        /// <summary>Stops listening to the NetworkManager, which outlives the scene this spawner belongs to.</summary>
        public void Dispose()
        {
            UnregisterHandler(false);
            manager.OnServerStarted -= RegisterHandler;
            manager.OnServerStopped -= UnregisterHandler;
            if (manager.ConnectionApprovalCallback == Approve) manager.ConnectionApprovalCallback = null;
        }

        /// <summary>The body a new life starts in. Adult Dragonfly only for now; Phase 3 returns each species' juvenile.</summary>
        private GameObject PrefabFor(SpeciesId species) => species == SpeciesId.Dragonfly ? dragonflyPrefab : null;

        /// <summary>
        /// Where a new life appears: the prefab's marsh spawn, spread sideways per player. Client ids count up
        /// and are never reused, so they wrap to keep spawns in the marsh. Phase 3 picks the species' habitat here.
        /// </summary>
        private static Vector3 SpawnPosition(ulong clientId, SpeciesId species, GameObject prefab)
        {
            ulong slot = clientId % (ulong)MarshSessionConfig.MaxPlayers;
            return prefab.transform.position + Vector3.right * (MarshSessionConfig.SpawnSpacing * slot);
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            string theirs = request.Payload != null && request.Payload.Length > 0 ? Encoding.UTF8.GetString(request.Payload) : "unknown";
            if (theirs != version)
            {
                response.Approved = false;
                response.Reason = "This marsh runs game version " + version + " and you have " + theirs + ". Update to join.";
                return;
            }
            bool room = manager.ConnectedClientsIds.Count < MarshSessionConfig.MaxPlayers;
            response.Approved = room;
            if (!room) response.Reason = "This marsh is full (" + MarshSessionConfig.MaxPlayers + "/" + MarshSessionConfig.MaxPlayers + ").";
        }

        private void RegisterHandler()
        {
            if (handlerRegistered) return;
            manager.CustomMessagingManager.RegisterNamedMessageHandler(SpawnMessage, OnSpawnRequest);
            handlerRegistered = true;
        }

        private void UnregisterHandler(bool wasHost)
        {
            if (!handlerRegistered) return;
            manager.CustomMessagingManager?.UnregisterNamedMessageHandler(SpawnMessage);
            handlerRegistered = false;
        }

        private void OnSpawnRequest(ulong senderId, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int species);
            Spawn(senderId, (SpeciesId)species);
        }

        /// <summary>Host only. A new life is always a fresh body: the old one (a dead bug) is despawned first.</summary>
        private void Spawn(ulong clientId, SpeciesId species)
        {
            GameObject prefab = PrefabFor(species);
            if (prefab == null || !manager.ConnectedClients.TryGetValue(clientId, out NetworkClient client)) return;

            NetworkObject current = client.PlayerObject;
            if (current != null) current.Despawn(true);

            GameObject instance = Object.Instantiate(prefab, SpawnPosition(clientId, species, prefab), prefab.transform.rotation);
            if (instance.TryGetComponent(out NetworkDragonfly bug)) bug.SetSpecies(species);
            instance.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId, true);
        }
    }
}
