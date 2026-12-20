using System.Text;
using DragonflyHunter.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Spawns a player's shared bug only when the player asks, instead of NGO's automatic player prefab.
    /// Connection approval admits up to <see cref="MarshSessionConfig.MaxPlayers"/> players on the host's game
    /// version (sent as the connection payload) and never creates a player object. In the live marsh a new life
    /// starts as a local juvenile, so a client asks for its adult when it molts (at its emergence point) and asks
    /// for it to be removed when its next life starts. Every juvenile is seen by the others (<see cref="JuvenileCatalog"/>:
    /// the dragonfly nymph, the moth larva and the mantis nymph), so a new life asks for its shared copy, a
    /// <see cref="NetworkJuvenile"/> stamped with the species, as the player object until the molt replaces it. All of these go through one
    /// named message to the host, which owns every spawn; <see cref="PrefabFor"/> picks the body. A spawn request carries the
    /// player's parts build as ids and the species levels it claims (<see cref="UnlockClaim"/>); the host checks both
    /// with Core's <see cref="LoadoutCheck"/>, logs anything it strips, and stamps the checked build on the bug, which
    /// replicates it to everyone. Rejoining sends the saved build again, so it is kept. An adult request is made from the
    /// life's <see cref="MoltHandoff"/>, so it also carries the Adult Blueprint the player picked for that species (a
    /// <see cref="BlueprintPayload"/>, or empty for the default model) next to that build: the host validates it, swaps anything it refuses
    /// for the default model, and stamps the re-encoded payload on the bug, which replicates it next to the build.
    /// Stats come from the build ids alone. When a blueprint is worn, the owner's ids already are its parts mapped and
    /// checked exactly as the host checks them (<see cref="BlueprintRunLoadout.Resolve"/>, via
    /// <see cref="GameSession.LocalBuild"/>), so the host's check keeps every part and all machines play the same stats.
    /// Plain C#: the connect panel owns one.
    /// </summary>
    public sealed class MarshPlayerSpawner
    {
        private const string SpawnMessage = "marsh-spawn";
        private const int RemoveRequest = -1;
        private const int RequestBytes = sizeof(int) * 4 + sizeof(float) * 4;
        private const int MaxRequestBytes = 4096;

        private readonly NetworkManager manager;
        private readonly GameObject dragonflyPrefab;
        private readonly GameObject mothPrefab;
        private GameObject mantisPrefab;
        private GameObject juvenilePrefab;
        private readonly string version;
        private bool handlerRegistered;

        public MarshPlayerSpawner(NetworkManager manager, GameObject mothPrefab = null)
        {
            this.manager = manager;
            this.mothPrefab = mothPrefab;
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

        /// <summary>True for species whose adult has a shared marsh body: the Dragonfly, the Moth and the Praying Mantis.</summary>
        public bool IsPlayable(SpeciesId species) => PrefabFor(species, LifeStageId.Adult) != null;

        /// <summary>True when other players see this species' juvenile, so it gets a shared body too (every juvenile).</summary>
        public bool HasSharedJuvenile(SpeciesId species) =>
            JuvenileCatalog.IsSharedOnline(species) && PrefabFor(species, JuvenileCatalog.Get(species).Stage) != null;

        /// <summary>True once this machine's player bug is in the marsh.</summary>
        public bool HasLocalBug => LocalBugId != ulong.MaxValue;

        /// <summary>True while this machine's player bug is a shared juvenile rather than an adult.</summary>
        public bool LocalBugIsJuvenile
        {
            get
            {
                if (!manager.IsListening || manager.SpawnManager == null) return false;
                NetworkObject player = manager.SpawnManager.GetLocalPlayerObject();
                return player != null && player.GetComponent<NetworkJuvenile>() != null;
            }
        }

        /// <summary>The species of this machine's shared juvenile, or null while its player bug is an adult or missing.</summary>
        public SpeciesId? LocalJuvenileSpecies
        {
            get
            {
                if (!manager.IsListening || manager.SpawnManager == null) return null;
                NetworkObject player = manager.SpawnManager.GetLocalPlayerObject();
                return player != null && player.TryGetComponent(out NetworkJuvenile juvenile) ? juvenile.Species : (SpeciesId?)null;
            }
        }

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

        /// <summary>
        /// Asks the host to spawn this machine's adult at this pose, replacing any bug it already has (its shared juvenile).
        /// Called when the local juvenile molts, or on joining a marsh as an adult. <paramref name="handoff"/> is what the
        /// juvenile carries into the molt: its species, checked build and picked Adult Blueprint.
        /// </summary>
        public void RequestSpawn(MoltHandoff handoff, Vector3 position, Quaternion rotation) =>
            Send((int)handoff.Species, LifeStageId.Adult, position, rotation.eulerAngles.y, PlayerLineage.Local,
                PartBuildSync.Write(handoff.Build), LocalClaim(), handoff.Payload, LocalQuirk());

        /// <summary>Asks the host for the shared copy of this machine's juvenile (<see cref="HasSharedJuvenile"/>) at this pose.</summary>
        public void RequestJuvenile(SpeciesId species, Vector3 position, Quaternion rotation)
        {
            JuvenileDefinition juvenile = JuvenileCatalog.Get(species);
            if (juvenile == null) return;
            Send((int)species, juvenile.Stage, position, rotation.eulerAngles.y, PlayerLineage.Local, "", "", "", -1);
        }

        /// <summary>Asks the host to remove this machine's bug: a new life starts as a local juvenile.</summary>
        public void RequestRemove() => Send(RemoveRequest, LifeStageId.Adult, Vector3.zero, 0f, 0, "", "", "", -1);

        // This life's hatch quirk as its index in HatchQuirk.All (-1 none), so the host hatches the adult's vitality to match.
        private static int LocalQuirk() => GameSession.Exists ? HatchQuirk.IndexOf(GameSession.Instance.HatchQuirk) : -1;

        private static string LocalClaim() => GameSession.Exists ? UnlockClaim.From(GameSession.Instance.Parts).Write() : "";

        // lineage: the sender's save lineage id (PlayerLineage.Local), stamped on the bug so every machine sees one family.
        private void Send(int request, LifeStageId stage, Vector3 position, float yaw, int lineage, string buildIds, string claim, string blueprint, int quirk)
        {
            if (!manager.IsListening) return;
            if (manager.IsServer)
            {
                Handle(manager.LocalClientId, request, stage, position, yaw, lineage, buildIds, claim, blueprint, quirk);
                return;
            }

            // A blueprint is Base64 (ASCII), so it travels one byte per character; anything longer is the default model.
            if (blueprint.Length > BlueprintPayload.MaxEncodedChars) blueprint = "";
            int textBytes = (buildIds.Length + claim.Length) * 2 + blueprint.Length + sizeof(int) * 3;
            using var writer = new FastBufferWriter(RequestBytes + textBytes, Allocator.Temp, MaxRequestBytes);
            writer.WriteValueSafe(request);
            writer.WriteValueSafe((int)stage);
            writer.WriteValueSafe(position);
            writer.WriteValueSafe(yaw);
            writer.WriteValueSafe(lineage);
            writer.WriteValueSafe(buildIds);
            writer.WriteValueSafe(claim);
            writer.WriteValueSafe(blueprint, true);
            writer.WriteValueSafe(quirk);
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

        /// <summary>
        /// The shared body for a species at a stage: every adult, and the juveniles others can see (one
        /// <see cref="NetworkJuvenile"/> prefab for every species). The mantis and juvenile bodies are found among the
        /// registered network prefabs.
        /// </summary>
        private GameObject PrefabFor(SpeciesId species, LifeStageId stage)
        {
            if (stage != LifeStageId.Adult)
            {
                JuvenileDefinition juvenile = JuvenileCatalog.Get(species);
                if (juvenile == null || !juvenile.SharedOnline || juvenile.Stage != stage) return null;
                if (juvenilePrefab == null) juvenilePrefab = NetworkPrefabLookup.Find<NetworkJuvenile>(manager);
                return juvenilePrefab;
            }
            switch (species)
            {
                case SpeciesId.Dragonfly: return dragonflyPrefab;
                case SpeciesId.Moth: return mothPrefab;
                case SpeciesId.PrayingMantis:
                    if (mantisPrefab == null) mantisPrefab = NetworkPrefabLookup.Find<NetworkMantis>(manager);
                    return mantisPrefab;
                default: return null;
            }
        }

        /// <summary>
        /// A spawn point the host trusts: the requested one when it is a real position, otherwise one of the generated
        /// marsh's player starts (or, without one, the prefab's marsh spawn spread sideways per player). Client ids
        /// count up and are never reused, so they wrap.
        /// </summary>
        private static Vector3 SpawnPosition(ulong clientId, Vector3 requested, GameObject prefab)
        {
            if (IsFinite(requested) && requested.sqrMagnitude > 0.0001f) return requested;
            MarshSpawner marsh = Object.FindAnyObjectByType<MarshSpawner>();
            if (marsh != null && marsh.Layout != null) return MarshLayoutQueries.PlayerStart(marsh.Layout, clientId, MarshSpawner.AdultStartHeight);
            ulong slot = clientId % (ulong)MarshSessionConfig.MaxPlayers;
            return prefab.transform.position + Vector3.right * (MarshSessionConfig.SpawnSpacing * slot);
        }

        private static bool IsFinite(Vector3 v) => !float.IsNaN(v.x + v.y + v.z) && !float.IsInfinity(v.x + v.y + v.z);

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
            reader.ReadValueSafe(out int request);
            reader.ReadValueSafe(out int stage);
            reader.ReadValueSafe(out Vector3 position);
            reader.ReadValueSafe(out float yaw);
            reader.ReadValueSafe(out int lineage);
            reader.ReadValueSafe(out string buildIds);
            reader.ReadValueSafe(out string claim);
            reader.ReadValueSafe(out string blueprint, true);
            reader.ReadValueSafe(out int quirk);
            Handle(senderId, request, (LifeStageId)stage, position, yaw, lineage, buildIds, claim, blueprint, quirk);
        }

        private void Handle(ulong clientId, int request, LifeStageId stage, Vector3 position, float yaw, int lineage, string buildIds, string claim, string blueprint, int quirk)
        {
            if (request == RemoveRequest) Remove(clientId);
            else if (stage == LifeStageId.Adult) Spawn(clientId, (SpeciesId)request, position, yaw, lineage, buildIds, claim, blueprint, quirk);
            else SpawnJuvenile(clientId, (SpeciesId)request, stage, position, yaw);
        }

        /// <summary>Host only: the player's shared bug goes away while their next juvenile grows.</summary>
        private void Remove(ulong clientId)
        {
            if (!manager.ConnectedClients.TryGetValue(clientId, out NetworkClient client)) return;
            NetworkObject current = client.PlayerObject;
            if (current != null && current.IsSpawned) current.Despawn(true);
        }

        /// <summary>Host only. A new adult is always a fresh body: any old one (a dead bug) is despawned first.</summary>
        private void Spawn(ulong clientId, SpeciesId species, Vector3 position, float yaw, int lineage, string buildIds, string claim, string blueprint, int quirk)
        {
            GameObject prefab = PrefabFor(species, LifeStageId.Adult);
            if (prefab == null || !manager.ConnectedClients.TryGetValue(clientId, out NetworkClient client)) return;

            LoadoutVerdict verdict = LoadoutCheck.Check(species, PartBuildSync.Split(buildIds), UnlockClaim.Parse(claim));
            if (!verdict.IsClean) Debug.LogWarning("Dragonfly Hunter: " + verdict.Describe("client " + clientId));
            string checkedIds = PartBuildSync.Write(verdict.Build);
            string checkedBlueprint = BlueprintPayload.Validate(blueprint, species, out string blueprintProblem);
            if (blueprintProblem.Length > 0) Debug.LogWarning("Dragonfly Hunter: client " + clientId + "'s creature: " + blueprintProblem);

            NetworkObject current = client.PlayerObject;
            if (current != null) current.Despawn(true);

            float facing = float.IsNaN(yaw) || float.IsInfinity(yaw) ? 0f : yaw;
            GameObject instance = Object.Instantiate(prefab, SpawnPosition(clientId, position, prefab), Quaternion.Euler(0f, facing, 0f));
            if (instance.TryGetComponent(out NetworkDragonfly bug))
            {
                bug.SetSpecies(species);
                bug.SetLineage(lineage);
                bug.SetBuild(checkedIds);
                bug.SetBlueprint(checkedBlueprint);
            }
            if (instance.TryGetComponent(out NetworkMoth moth))
            {
                moth.SetLineage(lineage);
                moth.SetBuild(checkedIds);
                moth.SetBlueprint(checkedBlueprint);
            }
            if (instance.TryGetComponent(out NetworkMantis mantis))
            {
                mantis.SetLineage(lineage);
                mantis.SetBuild(checkedIds);
                mantis.SetBlueprint(checkedBlueprint);
                // The host walks every mantis, so it keeps each one inside the marsh's glass.
                MarshSpawner marsh = Object.FindAnyObjectByType<MarshSpawner>();
                if (marsh != null && marsh.Layout != null) mantis.Controller.SetArenaHalfSize(marsh.Layout.PlayableBounds.size * 0.5f);
            }
            // An unknown index (a newer or tampered client) hatches at plain vitality.
            HatchQuirk hatchQuirk = HatchQuirk.At(quirk);
            if (instance.TryGetComponent(out PlayerCombat combat)) combat.SetHatchVitality(hatchQuirk != null ? hatchQuirk.VitalityScale : 1f);
            instance.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId, true);
        }

        /// <summary>Host only: the shared copy of a juvenile, stamped with its species, as the player object until its molt.</summary>
        private void SpawnJuvenile(ulong clientId, SpeciesId species, LifeStageId stage, Vector3 position, float yaw)
        {
            GameObject prefab = PrefabFor(species, stage);
            if (prefab == null || !manager.ConnectedClients.TryGetValue(clientId, out NetworkClient client)) return;
            NetworkObject current = client.PlayerObject;
            if (current != null) current.Despawn(true);
            float facing = float.IsNaN(yaw) || float.IsInfinity(yaw) ? 0f : yaw;
            GameObject instance = Object.Instantiate(prefab, SpawnPosition(clientId, position, prefab), Quaternion.Euler(0f, facing, 0f));
            if (instance.TryGetComponent(out NetworkJuvenile juvenile)) juvenile.SetSpecies(species);
            instance.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId, true);
        }
    }
}
