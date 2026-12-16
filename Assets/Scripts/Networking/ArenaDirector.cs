using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The Arena scene's match host and network glue. Online play goes through the same Lobby + Relay sessions as the marsh
    /// (<see cref="SessionService"/> with the arena session type). The host owns the one <see cref="ArenaMatch"/>: it hears
    /// lobby choices and picks from clients by named message, ticks the match, referees every bite through
    /// <see cref="MarshStrikes.Referee"/> (the match's shield and elimination gate before damage, a kill when a bite eats),
    /// reports each bug's health for timeouts, and spawns every player's bug at a spread spawn point when a round starts,
    /// wearing their match build, removing it when it is eliminated and clearing the floor between rounds. The match's
    /// events are host-local, so the host sends the whole state (<see cref="ArenaView"/>) to everyone several times a
    /// second and on every change, plus kill feed lines. Every machine, the host included, draws from that view.
    /// Nothing here saves, scores a life, or touches the marsh lineage: <see cref="GameSession.InArena"/> is set while the
    /// scene is loaded. Without a bug (eliminated, between rounds) the camera rests on the overview point.
    /// </summary>
    public sealed class ArenaDirector : MonoBehaviour, IStrikeReferee
    {
        private const string StateMessage = "arena-state";
        private const string CommandMessage = "arena-cmd";
        private const string FeedMessage = "arena-feed";
        private const string SpawnMessage = "arena-spawn";
        private const int FeedLines = 5;
        private const float FeedSeconds = 6f;

        private enum Command : byte { Join = 1, Pick = 2, RematchVote = 3, Preset = 4, Loadout = 5 }

        [SerializeField] private ArenaSettings settings = new ArenaSettings();
        [Tooltip("Where bugs start each round, spread round the arena. Players take them in scoreboard order.")]
        [SerializeField] private Transform[] spawnPoints = new Transform[0];
        [Tooltip("Where the camera rests while this player has no bug.")]
        [SerializeField] private Transform overview;
        [SerializeField] private string address = "127.0.0.1";
        [SerializeField] private ushort port = 7777;

        private readonly UgsSignIn signIn = new UgsSignIn();
        private readonly SessionService sessions =
            new SessionService(ArenaSessionConfig.SessionType, ArenaSessionConfig.NamePrefix, ArenaSessionConfig.MaxPlayers);
        private readonly List<ArenaFeedLine> feed = new List<ArenaFeedLine>(FeedLines);
        private readonly List<PlayerCombat> bugs = new List<PlayerCombat>(8);
        private NetworkObject localBody;
        private bool spawnPosePending;
        private Vector3 spawnPosition;
        private float spawnYaw;
        private PlayerCombat localBug;

        // Host only.
        private ArenaMatch match;
        private readonly Dictionary<ulong, string> names = new Dictionary<ulong, string>();
        private readonly HashSet<ulong> rematchVotes = new HashSet<ulong>();
        private readonly HashSet<ulong> shieldsSynced = new HashSet<ulong>();
        private readonly List<ArenaStanding> standings = new List<ArenaStanding>(8);
        private readonly List<string> scratch = new List<string>(8);
        private readonly List<(ulong client, float at)> leaving = new List<(ulong, float)>();
        private int nextPlayerNumber = 1;
        private float nextStateAt;
        private bool stateDirty;
        private float clearFloorAt = -1f;

        private NetworkManager manager;
        private GameObject dragonflyPrefab;
        private GameObject mothPrefab;
        private GameObject mantisPrefab;
        private string version;
        private bool handlersRegistered;
        private bool wasActive;
        private bool wasHost;
        private bool leavingOnPurpose;
        private PartBuild lastLocalBuild;

        /// <summary>The match as this machine knows it.</summary>
        public ArenaView View { get; } = new ArenaView();

        /// <summary>Recent kill feed lines, oldest first, already faded out after a few seconds.</summary>
        public IReadOnlyList<ArenaFeedLine> Feed => feed;

        public UgsSignIn SignIn => signIn;
        public SessionService Sessions => sessions;
        /// <summary>Why the last connection ended or failed, for the connect screen.</summary>
        public string Message { get; private set; } = "";

        public bool IsConnected => manager != null && manager.IsListening && (manager.IsServer || manager.IsConnectedClient);
        public bool IsConnecting => sessions.IsBusy || (manager != null && manager.IsListening && !IsConnected);
        public bool IsHost => manager != null && manager.IsListening && manager.IsServer;
        public ulong LocalId => manager != null ? manager.LocalClientId : 0;
        public bool InRoster => IsConnected && View.Find(LocalId) != null;
        public ArenaPlayerView Me => IsConnected ? View.Find(LocalId) : null;

        /// <summary>The session's join code, when it has one.</summary>
        public string JoinCode => sessions.Current != null ? sessions.Current.Code : "";

        /// <summary>The local player's bug this round, or null.</summary>
        public PlayerCombat LocalBug => localBug;

        /// <summary>Every player bug in the arena now, refreshed each frame.</summary>
        public IReadOnlyList<PlayerCombat> Bugs => bugs;

        // ---------- Life cycle ----------

        private void Awake()
        {
            GameSession.Instance.EnterArena();
            version = Application.version;
        }

        private void Start()
        {
            // NetworkManager survives scene loads, so returning to this scene (or coming from the marsh) brings a second copy.
            NetworkManager[] managers = FindObjectsByType<NetworkManager>();
            for (int i = 0; i < managers.Length; i++)
                if (managers[i] != NetworkManager.Singleton) Destroy(managers[i].gameObject);
            manager = NetworkManager.Singleton;
            if (manager != null)
            {
                dragonflyPrefab = manager.NetworkConfig.PlayerPrefab;
                mothPrefab = FindPrefab<NetworkMoth>(manager);
                mantisPrefab = FindPrefab<NetworkMantis>(manager);
                manager.NetworkConfig.ConnectionApproval = true;
                manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(version);
                manager.ConnectionApprovalCallback = Approve;
                manager.OnServerStarted += OnServerStarted;
                manager.OnServerStopped += OnServerStopped;
                manager.OnClientDisconnectCallback += OnClientDisconnected;
            }
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _ = signIn.SignInAsync();
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(MarshStrikes.Referee, this)) MarshStrikes.Referee = null;
            if (GameSession.Exists) GameSession.Instance.LeaveArena();
            if (manager != null)
            {
                manager.OnServerStarted -= OnServerStarted;
                manager.OnServerStopped -= OnServerStopped;
                manager.OnClientDisconnectCallback -= OnClientDisconnected;
                if (manager.ConnectionApprovalCallback == Approve) manager.ConnectionApprovalCallback = null;
                UnregisterHandlers();
            }
            if (sessions.InSession)
            {
                _ = sessions.LeaveAsync();
                return;
            }
            if (manager != null && manager.IsListening) manager.Shutdown();
        }

        private void Update()
        {
            bool active = manager != null && manager.IsListening;
            if (active && !handlersRegistered) RegisterHandlers();
            if (wasActive && !active) EndedSession();
            if (active) wasHost = manager.IsServer;
            wasActive = active;

            if (match != null && IsHost) HostTick();
            FindBugs();
            FollowLocalBuild();
            TrimFeed();
        }

        private void LateUpdate()
        {
            // The chase camera lets go when its bug is removed; rest on the overview until the next round's bug.
            if (overview == null || LocalBug != null) return;
            Camera view = Camera.main;
            if (view == null) return;
            float t = 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime);
            view.transform.SetPositionAndRotation(
                Vector3.Lerp(view.transform.position, overview.position, t),
                Quaternion.Slerp(view.transform.rotation, overview.rotation, t));
        }

        // ---------- Connecting (connect screen) ----------

        public void QuickMatch() => _ = Online(sessions.QuickPlayAsync());

        public void HostOnline(bool isPrivate) => _ = Online(sessions.HostAsync(isPrivate));

        public void JoinByCode(string code)
        {
            if (!string.IsNullOrWhiteSpace(code)) _ = Online(sessions.JoinByCodeAsync(code));
        }

        /// <summary>Local test without Multiplayer Services: host or join on <see cref="address"/>:<see cref="port"/>.</summary>
        public bool StartLocal(bool host)
        {
            if (manager == null || manager.IsListening) return false;
            if (manager.TryGetComponent(out UnityTransport transport)) transport.SetConnectionData(address, port);
            Message = "";
            bool started = host ? manager.StartHost() : manager.StartClient();
            if (!started) Message = host ? "Could not host on port " + port : "Could not start the client";
            return started;
        }

        public string LocalAddress => address + ":" + port;

        private async Task Online(Task<bool> start)
        {
            Message = "";
            await start;
        }

        /// <summary>Leaves the arena session and goes back to the Main Menu.</summary>
        public void LeaveToMenu() => _ = LeaveToMenuAsync();

        private async Task LeaveToMenuAsync()
        {
            leavingOnPurpose = true;
            if (manager != null && manager.IsServer)
            {
                var clients = manager.ConnectedClientsIds;
                for (int i = clients.Count - 1; i >= 0; i--)
                    if (clients[i] != NetworkManager.ServerClientId) manager.DisconnectClient(clients[i], "The host closed the arena.");
            }
            if (sessions.InSession) await sessions.LeaveAsync();
            else if (manager != null && manager.IsListening) manager.Shutdown();
            SceneManager.LoadScene(GameSession.MenuScene);
        }

        private void EndedSession()
        {
            string reason = manager != null ? manager.DisconnectReason : "";
            if (sessions.InSession) _ = sessions.LeaveAsync();
            if (!leavingOnPurpose)
            {
                Message = !string.IsNullOrEmpty(reason) ? reason
                    : wasHost ? "You closed the arena."
                    : sessions.ClosedByHost ? "The host closed the arena."
                    : "Lost the connection to the arena.";
            }
            leavingOnPurpose = false;
            handlersRegistered = false;
            View.Clear();
            feed.Clear();
            lastLocalBuild = null;
            GameSession.Instance.SetArenaBuild(null);
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            string theirs = request.Payload != null && request.Payload.Length > 0 ? Encoding.UTF8.GetString(request.Payload) : "unknown";
            if (theirs != version)
            {
                response.Approved = false;
                response.Reason = "This arena runs game version " + version + " and you have " + theirs + ". Update to join.";
                return;
            }
            bool room = manager.ConnectedClientsIds.Count < ArenaSessionConfig.MaxPlayers;
            response.Approved = room;
            if (!room) response.Reason = "This arena is full.";
        }

        // ---------- Lobby, picks and rematch (any machine) ----------

        /// <summary>Joins the match as <paramref name="species"/>, or changes species while still in the lobby.</summary>
        public void ChooseSpecies(SpeciesId species) => SendCommand(Command.Join, (int)species, "");

        /// <summary>Host: starts round 1 once at least two players have joined.</summary>
        public bool StartMatch()
        {
            if (match == null || !match.TryStart()) return false;
            rematchVotes.Clear();
            stateDirty = true;
            return true;
        }

        public bool CanStart => match != null && match.Phase == ArenaPhase.Waiting && match.PlayerCount >= ArenaMatch.MinPlayers;

        public void Pick(string partId) => SendCommand(Command.Pick, 0, partId ?? "");

        /// <summary>Host: how players get their parts (draft, presets or normalized builds). Lobby and match end only.</summary>
        public bool SetBuildMode(ArenaBuildMode mode)
        {
            if (match == null || match.TrySetBuildMode(mode) != ArenaDeny.None) return false;
            stateDirty = true;
            return true;
        }

        /// <summary>Presets mode: wear preset <paramref name="index"/> of this player's species.</summary>
        public void ChoosePreset(int index) => SendCommand(Command.Preset, index, "");

        /// <summary>Normalized mode: ask for this build; the host applies the marsh rules and sends back what it kept.</summary>
        public void SetLoadout(IReadOnlyList<string> partIds) =>
            SendCommand(Command.Loadout, 0, partIds == null ? "" : string.Join(PartBuildSync.Separator.ToString(), partIds));

        /// <summary>
        /// A client asks for a rematch; the host starts it for everyone still here. Draft builds go back to the defaults;
        /// a preset or normalized build stays (and can be changed on the results card first).
        /// </summary>
        public void Rematch()
        {
            if (!IsHost)
            {
                SendCommand(Command.RematchVote, 0, "");
                return;
            }
            if (match == null || match.Phase != ArenaPhase.Ended) return;
            match.Rematch();
            rematchVotes.Clear();
            match.TryStart();
            stateDirty = true;
        }

        private void SendCommand(Command command, int number, string text)
        {
            if (!IsConnected) return;
            if (manager.IsServer)
            {
                HandleCommand(manager.LocalClientId, command, number, text);
                return;
            }
            using var writer = new FastBufferWriter(64 + text.Length * 2, Allocator.Temp, 1024);
            writer.WriteValueSafe((byte)command);
            writer.WriteValueSafe(number);
            writer.WriteValueSafe(text);
            manager.CustomMessagingManager.SendNamedMessage(CommandMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.Reliable);
        }

        private void OnCommand(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte command);
            reader.ReadValueSafe(out int number);
            reader.ReadValueSafe(out string text);
            HandleCommand(sender, (Command)command, number, text);
        }

        /// <summary>Host: a player's lobby choice, pick, or rematch vote.</summary>
        private void HandleCommand(ulong client, Command command, int number, string text)
        {
            if (match == null) return;
            switch (command)
            {
                case Command.Join:
                    var species = (SpeciesId)number;
                    if (!IsArenaSpecies(species)) return;
                    if (!names.ContainsKey(client)) names[client] = "Player " + nextPlayerNumber++;
                    if (!match.TryJoin(client, species)) match.TrySetSpecies(client, species);
                    break;
                case Command.Pick:
                    match.TryPick(client, text);
                    break;
                case Command.RematchVote:
                    if (match.Phase == ArenaPhase.Ended) rematchVotes.Add(client);
                    break;
                case Command.Preset:
                    match.TryChoosePreset(client, number);
                    break;
                case Command.Loadout:
                    if (match.TrySetLoadout(client, PartBuildSync.Split(text), out PartBuildResult result) == ArenaDeny.None && !result.IsValid)
                        Debug.Log("Arena: " + NameFor(client) + "'s build broke the marsh rules; kept the defaults for " + Issues(result));
                    break;
            }
            stateDirty = true;
        }

        private static string Issues(PartBuildResult result)
        {
            var text = new StringBuilder();
            for (int i = 0; i < result.Issues.Count; i++)
                text.Append(i > 0 ? ", " : "").Append(result.Issues[i].PartId).Append(" (").Append(result.Issues[i].Kind).Append(')');
            return text.ToString();
        }

        /// <summary>Species that can fight here: a networked adult body with a bite. The dragonfly, the moth and the mantis.</summary>
        public static bool IsArenaSpecies(SpeciesId species) =>
            (species == SpeciesId.Dragonfly || species == SpeciesId.Moth || species == SpeciesId.PrayingMantis)
            && MarshStrikes.AdultBites(species);

        /// <summary>The registered network prefab carrying <typeparamref name="T"/>: the moth body is not the player prefab.</summary>
        private static GameObject FindPrefab<T>(NetworkManager networkManager) where T : Component
        {
            if (networkManager == null) return null;
            // The flat list is only filled once the session starts, so look in the prefab lists as well.
            var prefabs = networkManager.NetworkConfig.Prefabs.Prefabs;
            for (int i = 0; i < prefabs.Count; i++)
            {
                GameObject prefab = prefabs[i].Prefab;
                if (prefab != null && prefab.GetComponent<T>() != null) return prefab;
            }
            foreach (NetworkPrefabsList list in networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists)
            {
                if (list == null) continue;
                foreach (NetworkPrefab entry in list.PrefabList)
                    if (entry.Prefab != null && entry.Prefab.GetComponent<T>() != null) return entry.Prefab;
            }
            return null;
        }

        private GameObject PrefabFor(SpeciesId species)
        {
            if (species == SpeciesId.PrayingMantis)
            {
                if (mantisPrefab == null) mantisPrefab = FindPrefab<NetworkMantis>(manager);
                if (mantisPrefab != null) return mantisPrefab;
                Debug.LogWarning("Arena: no NetworkMantis prefab is registered; run Dragonfly Hunter > Build Network Mantis Prefab. Spawning a dragonfly body.");
                return dragonflyPrefab;
            }
            if (species != SpeciesId.Moth) return dragonflyPrefab;
            if (mothPrefab == null) mothPrefab = FindPrefab<NetworkMoth>(manager);
            if (mothPrefab == null) Debug.LogWarning("Arena: no NetworkMoth prefab is registered; rebuild the Marsh Run scene. Spawning a dragonfly body.");
            return mothPrefab != null ? mothPrefab : dragonflyPrefab;
        }

        // ---------- Host ----------

        private void OnServerStarted()
        {
            match = new ArenaMatch(settings, System.Environment.TickCount);
            match.RoundStarted += OnRoundStarted;
            match.Eliminated += OnEliminated;
            match.RoundEnded += OnRoundEnded;
            match.PickPhaseStarted += OnPickPhaseStarted;
            match.MatchEnded += OnMatchEnded;
            names.Clear();
            rematchVotes.Clear();
            nextPlayerNumber = 1;
            MarshStrikes.Referee = this;
            stateDirty = true;
        }

        private void OnServerStopped(bool wasHostToo)
        {
            if (ReferenceEquals(MarshStrikes.Referee, this)) MarshStrikes.Referee = null;
            match = null;
            leaving.Clear();
            shieldsSynced.Clear();
            clearFloorAt = -1f;
        }

        private void OnClientDisconnected(ulong client)
        {
            if (match == null || manager == null || !manager.IsServer || client == manager.LocalClientId) return;
            match.TryLeave(client);
            names.Remove(client);
            rematchVotes.Remove(client);
            stateDirty = true;
        }

        private void HostTick()
        {
            ReportHealth();
            match.Tick(Time.deltaTime);
            SyncRoundShields();
            RemoveLeavers();
            if (clearFloorAt >= 0f && Time.unscaledTime >= clearFloorAt)
            {
                clearFloorAt = -1f;
                DespawnAll();
            }

            if (!stateDirty && Time.unscaledTime < nextStateAt) return;
            stateDirty = false;
            nextStateAt = Time.unscaledTime + ArenaSessionConfig.StateInterval;
            BroadcastState();
        }

        private void ReportHealth()
        {
            if (match.Phase != ArenaPhase.Fighting) return;
            foreach (NetworkClient client in manager.ConnectedClientsList)
            {
                NetworkObject body = client.PlayerObject;
                if (body == null || !body.TryGetComponent(out PlayerCombat combat) || !combat.Vitals.Hatched) continue;
                float max = combat.Vitals.MaxVitality;
                if (max > 0f) match.ReportHealth(client.ClientId, combat.Vitals.Vitality / max);
            }
        }

        /// <summary>
        /// A bug's combat vitals hatch with the marsh's longer spawn shield; the match's round-start shield is the one that
        /// counts here, so each fresh bug gets the match's remaining shield once.
        /// </summary>
        private void SyncRoundShields()
        {
            foreach (NetworkClient client in manager.ConnectedClientsList)
            {
                NetworkObject body = client.PlayerObject;
                if (body == null || shieldsSynced.Contains(body.NetworkObjectId)) continue;
                if (!body.TryGetComponent(out PlayerCombat combat) || !combat.Vitals.Hatched) continue;
                float shield = match.TryGetPlayer(client.ClientId, out ArenaStanding standing) ? standing.SpawnProtectionRemaining : 0f;
                combat.Vitals.Set(combat.Vitals.State.WithSpawnProtection(shield));
                shieldsSynced.Add(body.NetworkObjectId);
            }
        }

        private void OnRoundStarted(int round)
        {
            clearFloorAt = -1f;
            leaving.Clear();
            SpawnAll();
            AddFeed(round == 1 ? "Round 1. Fight!" : "Round " + round + ". Fight!");
            stateDirty = true;
        }

        private void OnEliminated(ArenaKillResult result)
        {
            string victim = NameFor(result.VictimId);
            if (result.KillCredited) AddFeed(NameFor(result.AttackerId) + " got " + victim);
            else AddFeed(victim + " is out");
            leaving.Add((result.VictimId, Time.unscaledTime + ArenaSessionConfig.BodyLingerSeconds));
            stateDirty = true;
        }

        private void OnRoundEnded(ArenaRoundResult result)
        {
            AddFeed(result.HasWinner
                ? NameFor(result.WinnerId) + " wins round " + result.Round + (result.ByTimeout ? " on health" : "")
                : "Round " + result.Round + " is a draw");
            stateDirty = true;
        }

        private void OnPickPhaseStarted(int nextRound)
        {
            DespawnAll();
            stateDirty = true;
        }

        private void OnMatchEnded(ArenaMatchOutcome outcome)
        {
            AddFeed(outcome.HasWinner ? NameFor(outcome.WinnerId) + " wins the match!" : "The match is a draw");
            clearFloorAt = Time.unscaledTime + 1.5f;
            stateDirty = true;
        }

        private string NameFor(ulong client) => names.TryGetValue(client, out string name) ? name : "Player";

        private void SpawnAll()
        {
            if (dragonflyPrefab == null) return;
            match.CopyStandings(standings);
            for (int i = 0; i < standings.Count; i++)
            {
                ulong client = standings[i].PlayerId;
                if (!manager.ConnectedClients.TryGetValue(client, out NetworkClient connected)) continue;
                if (connected.PlayerObject != null && connected.PlayerObject.IsSpawned) connected.PlayerObject.Despawn(true);

                Transform point = spawnPoints.Length > 0 ? spawnPoints[i % spawnPoints.Length] : transform;
                SpeciesId species = standings[i].Species;
                GameObject instance = Instantiate(PrefabFor(species), point.position, Quaternion.Euler(0f, point.eulerAngles.y, 0f));
                match.CopyBuildIds(client, scratch);
                string build = string.Join(PartBuildSync.Separator.ToString(), scratch);
                // Free for all: no family immunity, so each bug is its own family (its connection), even two
                // copies of one save on the same PC.
                if (instance.TryGetComponent(out NetworkDragonfly bug))
                {
                    bug.SetSpecies(species);
                    bug.SetLineage(0);
                    bug.SetBuild(build);
                }
                else if (instance.TryGetComponent(out NetworkMoth moth))
                {
                    moth.SetLineage(0);
                    moth.SetBuild(build);
                }
                else if (instance.TryGetComponent(out NetworkMantis mantis))
                {
                    mantis.SetLineage(0);
                    mantis.SetBuild(build);
                }
                instance.GetComponent<NetworkObject>().SpawnAsPlayerObject(client, true);
                SendSpawnPose(client, point.position, point.eulerAngles.y);
            }
        }

        private void RemoveLeavers()
        {
            for (int i = leaving.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime < leaving[i].at) continue;
                Despawn(leaving[i].client);
                leaving.RemoveAt(i);
            }
        }

        private void DespawnAll()
        {
            leaving.Clear();
            foreach (NetworkClient client in manager.ConnectedClientsList) Despawn(client.ClientId);
            shieldsSynced.Clear();
        }

        private void Despawn(ulong clientId)
        {
            if (!manager.ConnectedClients.TryGetValue(clientId, out NetworkClient client)) return;
            NetworkObject body = client.PlayerObject;
            if (body != null && body.IsSpawned) body.Despawn(true);
        }

        // ---------- Referee (host) ----------

        public bool MayStrike(ICombatBug attacker, ICombatBug defender, out StrikeOutcome refused)
        {
            refused = StrikeOutcome.Invalid;
            if (match == null) return true;
            if (!(attacker is NetworkBehaviour a) || !(defender is NetworkBehaviour d)) return false;
            ArenaStrikeAuthorization authorization = match.TryAuthorizeStrike(a.OwnerClientId, d.OwnerClientId);
            if (authorization.Allowed) return true;
            refused = authorization.Deny == ArenaDeny.Participation ? authorization.Block : StrikeOutcome.Invalid;
            return false;
        }

        public void Eaten(ICombatBug attacker, ICombatBug defender)
        {
            if (match == null || !(attacker is NetworkBehaviour a) || !(defender is NetworkBehaviour d)) return;
            match.TryRecordKill(a.OwnerClientId, d.OwnerClientId);
        }

        // ---------- State and feed ----------

        private void BroadcastState()
        {
            using var writer = new FastBufferWriter(1024, Allocator.Temp, 32768);
            ArenaView.Write(writer, match, names, rematchVotes, standings, scratch);
            using (var local = new FastBufferReader(writer, Allocator.Temp)) View.Read(local);

            var clients = manager.ConnectedClientsIds;
            for (int i = 0; i < clients.Count; i++)
            {
                if (clients[i] == manager.LocalClientId) continue;
                manager.CustomMessagingManager.SendNamedMessage(StateMessage, clients[i], writer, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        private void OnState(ulong sender, FastBufferReader reader) => View.Read(reader);

        private void AddFeed(string line)
        {
            ShowFeed(line);
            using var writer = new FastBufferWriter(64 + line.Length * 2, Allocator.Temp, 2048);
            writer.WriteValueSafe(line);
            var clients = manager.ConnectedClientsIds;
            for (int i = 0; i < clients.Count; i++)
            {
                if (clients[i] == manager.LocalClientId) continue;
                manager.CustomMessagingManager.SendNamedMessage(FeedMessage, clients[i], writer, NetworkDelivery.ReliableSequenced);
            }
        }

        private void OnFeed(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out string line);
            ShowFeed(line);
        }

        private void ShowFeed(string line)
        {
            if (feed.Count >= FeedLines) feed.RemoveAt(0);
            feed.Add(new ArenaFeedLine(line, Time.unscaledTime));
        }

        private void TrimFeed()
        {
            while (feed.Count > 0 && Time.unscaledTime - feed[0].Time > FeedSeconds) feed.RemoveAt(0);
        }

        private void RegisterHandlers()
        {
            CustomMessagingManager messages = manager.CustomMessagingManager;
            if (messages == null) return;
            messages.RegisterNamedMessageHandler(StateMessage, OnState);
            messages.RegisterNamedMessageHandler(FeedMessage, OnFeed);
            messages.RegisterNamedMessageHandler(CommandMessage, OnCommand);
            messages.RegisterNamedMessageHandler(SpawnMessage, OnSpawnPose);
            handlersRegistered = true;
        }

        private void UnregisterHandlers()
        {
            if (!handlersRegistered) return;
            CustomMessagingManager messages = manager.CustomMessagingManager;
            if (messages != null)
            {
                messages.UnregisterNamedMessageHandler(StateMessage);
                messages.UnregisterNamedMessageHandler(FeedMessage);
                messages.UnregisterNamedMessageHandler(CommandMessage);
                messages.UnregisterNamedMessageHandler(SpawnMessage);
            }
            handlersRegistered = false;
        }

        /// <summary>
        /// The owner flies its own bug, and its physics body starts where the prefab was saved, not where the host
        /// spawned it. So the host tells each owner its spawn point, and the owner puts its bug there.
        /// </summary>
        private void SendSpawnPose(ulong client, Vector3 position, float yaw)
        {
            if (client == manager.LocalClientId)
            {
                OnSpawnPose(position, yaw);
                return;
            }
            using var writer = new FastBufferWriter(32, Allocator.Temp);
            writer.WriteValueSafe(position);
            writer.WriteValueSafe(yaw);
            manager.CustomMessagingManager.SendNamedMessage(SpawnMessage, client, writer, NetworkDelivery.ReliableSequenced);
        }

        private void OnSpawnPose(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out Vector3 position);
            reader.ReadValueSafe(out float yaw);
            OnSpawnPose(position, yaw);
        }

        private void OnSpawnPose(Vector3 position, float yaw)
        {
            spawnPosition = position;
            spawnYaw = yaw;
            spawnPosePending = true;
        }

        private void PlaceLocalBug()
        {
            if (!spawnPosePending || localBody == null) return;
            bool dragonfly = localBody.TryGetComponent(out DragonflyController controller);
            bool moth = localBody.TryGetComponent(out MothController mothController);
            bool mantis = localBody.TryGetComponent(out MantisController mantisController);
            if (!dragonfly && !moth && !mantis) return;
            spawnPosePending = false;
            Quaternion facing = Quaternion.Euler(0f, spawnYaw, 0f);
            // The host moves a mantis: its owner only turns its look to the spawn facing.
            if (!mantis || mantisController.Simulates) localBody.transform.SetPositionAndRotation(spawnPosition, facing);
            if (dragonfly) controller.ResetForNewLife(spawnPosition, facing);
            else if (moth) mothController.ResetForNewLife(spawnPosition, facing);
            else mantisController.ResetForNewLife(spawnPosition, facing);
        }

        private void FindBugs()
        {
            bugs.Clear();
            NetworkObject body = IsConnected && manager.SpawnManager != null ? manager.SpawnManager.GetLocalPlayerObject() : null;
            if (body != localBody)
            {
                localBody = body;
                localBug = body != null ? body.GetComponent<PlayerCombat>() : null;
            }
            PlaceLocalBug();
            if (!IsConnected || manager.SpawnManager == null) return;
            foreach (NetworkObject spawned in manager.SpawnManager.SpawnedObjectsList)
                if (spawned != null && spawned.TryGetComponent(out PlayerCombat bug)) bugs.Add(bug);
        }

        /// <summary>The local bug's stats and abilities follow the build the host put on it this round.</summary>
        private void FollowLocalBuild()
        {
            if (localBody == null || !localBody.TryGetComponent(out IPartBuildCarrier carrier)) return;
            PartBuild build = carrier.Build;
            if (build == lastLocalBuild) return;
            lastLocalBuild = build;
            GameSession.Instance.SetArenaBuild(build);
        }
    }
}
