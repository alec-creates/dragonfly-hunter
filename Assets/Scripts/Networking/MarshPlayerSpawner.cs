using DragonflyHunter.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Spawns a player's bug only after they pick a species, instead of NGO's automatic player prefab.
    /// Connection approval admits up to <see cref="MarshSessionConfig.MaxPlayers"/> and never creates a player
    /// object; the client then asks the host for its species with a named message, and the host spawns
    /// the matching prefab as that client's player object. Plain C#: the connect panel owns one.
    /// </summary>
    public sealed class MarshPlayerSpawner
    {
        private const string SpawnMessage = "marsh-spawn";

        private readonly NetworkManager manager;
        private readonly GameObject dragonflyPrefab;
        private bool handlerRegistered;

        public MarshPlayerSpawner(NetworkManager manager)
        {
            this.manager = manager;
            // The scene's NetworkManager keeps the dragonfly as its player prefab so it stays registered
            // as a network prefab; approval below stops NGO from spawning it automatically.
            dragonflyPrefab = manager.NetworkConfig.PlayerPrefab;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.ConnectionApprovalCallback = Approve;
            manager.OnServerStarted += RegisterHandler;
            manager.OnServerStopped += UnregisterHandler;
        }

        /// <summary>True for species that have a marsh body. Moth and Praying Mantis arrive later.</summary>
        public bool IsPlayable(SpeciesId species) => PrefabFor(species) != null;

        /// <summary>True once this machine's player bug is in the marsh.</summary>
        public bool HasLocalBug => manager.IsListening && manager.SpawnManager != null && manager.SpawnManager.GetLocalPlayerObject() != null;

        /// <summary>Asks the host to spawn (or swap) this machine's bug as the given species.</summary>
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

        private GameObject PrefabFor(SpeciesId species) => species == SpeciesId.Dragonfly ? dragonflyPrefab : null;

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool room = manager.ConnectedClientsIds.Count < MarshSessionConfig.MaxPlayers;
            response.Approved = room;
            response.CreatePlayerObject = false;
            if (!room) response.Reason = "The marsh is full";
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

        /// <summary>Host only. Picking the same species again keeps the current bug, which respawns itself in place.</summary>
        private void Spawn(ulong clientId, SpeciesId species)
        {
            GameObject prefab = PrefabFor(species);
            if (prefab == null || !manager.ConnectedClients.TryGetValue(clientId, out NetworkClient client)) return;

            NetworkObject current = client.PlayerObject;
            if (current != null)
            {
                if (current.TryGetComponent(out NetworkDragonfly existing) && existing.Species == species) return;
                current.Despawn(true);
            }

            GameObject instance = Object.Instantiate(prefab);
            if (instance.TryGetComponent(out NetworkDragonfly bug)) bug.SetSpecies(species);
            instance.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId, true);
        }
    }
}
