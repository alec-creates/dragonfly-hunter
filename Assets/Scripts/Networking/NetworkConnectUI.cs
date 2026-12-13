using System.Collections.ObjectModel;
using System.Threading.Tasks;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Multiplayer;
using Unity.Services.Vivox;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// IMGUI marsh menu. Signs in to Unity Gaming Services in the background, then offers online marshes
    /// over Relay: Quick Play, a browser of open marshes, hosting (public or private), joining by code,
    /// and leaving. Direct Host / Join on a local address stays as an Editor-only test fallback.
    /// Without a session the scene's own dragonfly plays as in single-player. When a session starts
    /// that dragonfly (and anything else listed in offlineOnly) is switched off and the networked
    /// player prefab takes over; when the session ends it comes back and the camera and HUD return to it.
    /// Species Select opens on joining a marsh and when a new lineage starts after a death; the host
    /// spawns the picked species through <see cref="MarshPlayerSpawner"/>. Online marshes also carry proximity
    /// voice through <see cref="ProximityVoice"/>.
    /// </summary>
    public class NetworkConnectUI : MonoBehaviour
    {
        [SerializeField] private string address = "127.0.0.1";
        [SerializeField] private ushort port = 7777;
        [Tooltip("The single-player dragonfly that flies when no session is running.")]
        [SerializeField] private DragonflyController offlineDragonfly;
        [Tooltip("Scene objects that belong to the offline dragonfly, such as its lead marker.")]
        [SerializeField] private GameObject[] offlineOnly;

        private const float PanelWidth = 260f;
        private const float SpeciesPanelWidth = 840f;
        private const float SpeciesPanelHeight = 400f;

        private readonly UgsSignIn signIn = new UgsSignIn();
        private readonly SessionService sessions = new SessionService();
        private readonly SpeciesSelectPanel speciesPanel = new SpeciesSelectPanel();
        private readonly ProximityVoice voice = new ProximityVoice();
        private MarshPlayerSpawner spawner;
        private bool spawnRequested;
        private ulong replacingBugId = ulong.MaxValue;
        private bool wasActive;
        private bool wasHost;
        private bool leavingOnPurpose;
        private bool canRejoin;
        private bool browsing;
        private string status = "";
        private string joinCode = "";
        private string joinLabel;
        private Vector2 browseScroll;
        private GUIStyle box;
        private GUIStyle talkingTag;
        private Vector2 voiceScroll;

        private void Start()
        {
            joinLabel = "Local test: join " + address + ":" + port;

            // NetworkManager survives scene loads, so returning to this scene brings a second copy. Keep the first.
            NetworkManager[] managers = FindObjectsByType<NetworkManager>();
            for (int i = 0; i < managers.Length; i++)
            {
                if (managers[i] != NetworkManager.Singleton) Destroy(managers[i].gameObject);
            }
            if (NetworkManager.Singleton != null) spawner = new MarshPlayerSpawner(NetworkManager.Singleton);

            voice.LoadSettings();
            _ = signIn.SignInAsync();
        }

        private void Update()
        {
            bool active = NetSession.IsActive;
            if (active != wasActive && GameSession.Exists) GameSession.Instance.InSharedWorld = active;
            if (wasActive && !active) EndedSession();
            if (active && NetworkManager.Singleton != null) wasHost = NetworkManager.Singleton.IsHost;
            wasActive = active;
            KeepSpeciesOnRestart();
            TickVoice();
            // Done once a bug exists that is not the dead one being replaced.
            if (spawnRequested && spawner != null && spawner.HasLocalBug && spawner.LocalBugId != replacingBugId)
            {
                spawnRequested = false;
                replacingBugId = ulong.MaxValue;
            }
        }

        private void OnDestroy()
        {
            // Death and hatching respawn in the marsh during a session, so this only runs when the player
            // really leaves (or the session already ended). Never strand anyone in a half-closed session.
            if (GameSession.Exists) GameSession.Instance.InSharedWorld = false;
            spawner?.Dispose();
            voice.Dispose();
            if (sessions.InSession)
            {
                Leave();
                return;
            }
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager.IsListening) manager.Shutdown();
        }

        private void OnGUI()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null) return;

            GUI.depth = -60; // above the run screens, so Species Select sits over the death summary
            DrawTalkingTags(manager);
            DrawSpeciesSelect(manager);

            box ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14 };
            float height = browsing && !manager.IsListening ? 420f : 460f;
            GUILayout.BeginArea(new Rect(Screen.width - PanelWidth - 10f, 10f, PanelWidth, height), box);
            GUILayout.Label(StatusLine(manager));
            GUILayout.Label(signIn.Status);
            if (signIn.State == UgsSignIn.SignInState.Failed && GUILayout.Button("Retry sign-in")) _ = signIn.SignInAsync();

            if (manager.IsListening) DrawInSession(manager);
            else if (browsing) DrawBrowser();
            else DrawOffline(manager);

            string message = !string.IsNullOrEmpty(sessions.Message) ? sessions.Message : status;
            if (!string.IsNullOrEmpty(message)) GUILayout.Label(message);
            GUILayout.EndArea();
        }

        private void DrawOffline(NetworkManager manager)
        {
            GUI.enabled = signIn.IsSignedIn && !sessions.IsBusy && !sessions.InSession;
            if (canRejoin && sessions.LastJoinedId != null && GUILayout.Button("Rejoin last marsh"))
                _ = Online(sessions.JoinByIdAsync(sessions.LastJoinedId));
            if (GUILayout.Button("Quick Play")) _ = Online(sessions.QuickPlayAsync());
            if (GUILayout.Button("Browse marshes"))
            {
                browsing = true;
                _ = sessions.RefreshBrowseAsync();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Host public")) _ = Online(sessions.HostAsync(isPrivate: false));
            if (GUILayout.Button("Host private")) _ = Online(sessions.HostAsync(isPrivate: true));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            joinCode = GUILayout.TextField(joinCode, 12, GUILayout.Width(110f));
            bool canJoinCode = GUI.enabled && joinCode.Trim().Length > 0;
            GUI.enabled = canJoinCode;
            if (GUILayout.Button("Join code")) _ = Online(sessions.JoinByCodeAsync(joinCode));
            GUILayout.EndHorizontal();
            GUI.enabled = true;
            if (sessions.IsBusy) GUILayout.Label("Connecting...");

#if UNITY_EDITOR
            GUILayout.Space(6f);
            if (GUILayout.Button("Local test: host")) BeginLocal(manager, host: true);
            if (GUILayout.Button(joinLabel)) BeginLocal(manager, host: false);
#endif
        }

        private void DrawBrowser()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Back")) browsing = false;
            GUI.enabled = sessions.CanRefreshBrowse;
            if (GUILayout.Button("Refresh")) _ = sessions.RefreshBrowseAsync();
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            browseScroll = GUILayout.BeginScrollView(browseScroll, GUILayout.Height(250f));
            var results = sessions.BrowseResults;
            for (int i = 0; i < results.Count; i++)
            {
                ISessionInfo info = results[i];
                int players = info.MaxPlayers - info.AvailableSlots;
                GUILayout.BeginHorizontal();
                GUILayout.Label(info.Name + "  " + players + "/" + info.MaxPlayers, GUILayout.Width(170f));
                GUI.enabled = !sessions.IsBusy && info.AvailableSlots > 0;
                if (GUILayout.Button("Join")) _ = Online(sessions.JoinByIdAsync(info.Id));
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }

        private void DrawInSession(NetworkManager manager)
        {
            ISession session = sessions.Current;
            if (session == null)
            {
                // A local test session started without Multiplayer Services.
                if (GUILayout.Button("Disconnect")) manager.Shutdown();
                return;
            }

            GUILayout.Label(session.Name + "  " + session.PlayerCount + "/" + session.MaxPlayers + " players");
            if (!string.IsNullOrEmpty(session.Code)) GUILayout.Label("Join code: " + session.Code);
            if (GUILayout.Button(session.IsHost ? "Close marsh" : "Leave marsh")) Leave();
#if UNITY_EDITOR
            // Cuts the network link without leaving, the way a dropped Wi-Fi connection would.
            if (!session.IsHost && GUILayout.Button("Test: drop connection")) manager.Shutdown();
#endif
            DrawVoice();
        }

        private void DrawVoice()
        {
            GUILayout.Space(4f);
            GUILayout.Label(voice.Status);
            if (voice.State == ProximityVoice.VoiceState.Failed)
            {
                if (GUILayout.Button("Retry voice")) voice.Retry();
                return;
            }
            if (voice.State != ProximityVoice.VoiceState.InChannel) return;
            int speaking = voice.OthersSpeaking();
            if (speaking > 0) GUILayout.Label(speaking == 1 ? "1 player talking nearby" : speaking + " players talking nearby");
            bool openMic = GUILayout.Toggle(voice.OpenMic, "Open mic (no push-to-talk)");
            if (openMic != voice.OpenMic) voice.SetOpenMic(openMic);
            bool muteOthers = GUILayout.Toggle(voice.MuteOthers, "Mute other players");
            if (muteOthers != voice.MuteOthers) voice.SetMuteOthers(muteOthers);
            DrawVoicePlayers();
        }

        /// <summary>Everyone else in voice, by the short id their own panel shows, with a mute toggle each.</summary>
        private void DrawVoicePlayers()
        {
            ReadOnlyCollection<VivoxParticipant> people = voice.Participants;
            if (people == null || people.Count <= 1) return;
            voiceScroll = GUILayout.BeginScrollView(voiceScroll, GUILayout.Height(90f));
            for (int i = 0; i < people.Count; i++)
            {
                VivoxParticipant person = people[i];
                if (person.IsSelf) continue;
                bool muted = voice.IsMuted(person.PlayerId);
                string talking = person.SpeechDetected && !muted ? "  (talking)" : "";
                bool mute = GUILayout.Toggle(muted, "Mute " + UgsSignIn.ShortId(person.PlayerId) + talking);
                if (mute != muted) voice.SetMuted(person, mute);
            }
            GUILayout.EndScrollView();
        }

        /// <summary>A small "talking" tag over each other player's bug while their voice comes through.</summary>
        private void DrawTalkingTags(NetworkManager manager)
        {
            if (Event.current.type != EventType.Repaint || voice.State != ProximityVoice.VoiceState.InChannel) return;
            if (!manager.IsListening) return;
            Camera view = Camera.main;
            if (view == null) return;
            talkingTag ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 12, fontStyle = FontStyle.Bold };

            foreach (NetworkObject spawned in manager.SpawnManager.SpawnedObjectsList)
            {
                if (spawned.IsOwner || !spawned.TryGetComponent(out NetworkDragonfly bug)) continue;
                if (!voice.IsSpeaking(bug.ServicesPlayerId)) continue;
                Vector3 screen = view.WorldToScreenPoint(bug.Body.position + Vector3.up * TalkingTagHeight);
                if (screen.z <= 0f) continue; // behind the camera
                GUI.Box(new Rect(screen.x - 40f, Screen.height - screen.y - 12f, 80f, 24f), "talking", talkingTag);
            }
        }

        private const float TalkingTagHeight = 0.8f;

        /// <summary>Voice follows the online session and speaks from the local bug.</summary>
        private void TickVoice()
        {
            NetworkManager manager = NetworkManager.Singleton;
            ISession session = sessions.Current;
            string sessionId = session != null && manager != null && manager.IsConnectedClient ? session.Id : null;
            Transform speaker = null;
            if (sessionId != null)
            {
                NetworkObject player = manager.SpawnManager.GetLocalPlayerObject();
                if (player != null) speaker = player.transform;
            }
            Camera view = Camera.main;
            voice.Tick(sessionId, speaker, view != null ? view.transform : null);
        }

        /// <summary>
        /// Opens when this machine is in a marsh with no bug yet (just joined) or its bug died. Picking the same
        /// species after a death starts the new lineage in place; another species asks the host for a new body.
        /// </summary>
        private void DrawSpeciesSelect(NetworkManager manager)
        {
            if (spawner == null || !manager.IsListening || !manager.IsConnectedClient || !GameSession.Exists) return;
            GameSession session = GameSession.Instance;
            if (session.IsTransitioning) return;

            bool joining = !spawner.HasLocalBug;
            bool dead = !joining && RunState.Instance != null && RunState.Instance.IsDead;
            if (!joining && !dead && !spawnRequested) return;

            float top = joining ? Screen.height * 0.18f : Screen.height * 0.45f;
            var area = new Rect((Screen.width - SpeciesPanelWidth) / 2f, top, SpeciesPanelWidth, SpeciesPanelHeight);
            if (spawnRequested)
            {
                GUI.Box(new Rect(area.x, area.y, area.width, 60f), "Entering the marsh...");
                return;
            }

            // Joining mid-lineage spawns the lineage's species: it was picked when the lineage began.
            LineageData lineage = session.Lineage;
            bool lineageUnderway = lineage.SpeciesChosen || lineage.Generation > 1;
            if (joining && lineageUnderway && spawner.IsPlayable(lineage.SpeciesId))
            {
                BeginNewLife(lineage.SpeciesId, dead: false);
                return;
            }

            string heading = joining ? "Choose your species" : "Choose your next lineage";
            SpeciesId? current = dead ? LocalSpecies(manager) : (SpeciesId?)null;
            if (!speciesPanel.Draw(area, heading, session.Account, spawner.IsPlayable, session.SaveAccount, current, out SpeciesId picked))
                return;
            BeginNewLife(picked, dead);
        }

        /// <summary>
        /// R on the death screen keeps the species just played. GameSession also starts the new lineage on R;
        /// this adds the fresh spawn, so the quick path and the picker end the same way.
        /// </summary>
        private void KeepSpeciesOnRestart()
        {
            if (spawner == null || spawnRequested || !CommonInput.RestartPressed || !GameSession.Exists) return;
            if (!GameSession.Instance.InSharedWorld || RunState.Instance == null || !RunState.Instance.IsDead) return;
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !spawner.HasLocalBug) return;
            BeginNewLife(LocalSpecies(manager), dead: true);
        }

        private void BeginNewLife(SpeciesId picked, bool dead)
        {
            // A death has already started a fresh lineage; a first join may be one too. Either way the pick is its species.
            GameSession session = GameSession.Instance;
            if (dead || !session.Lineage.SpeciesChosen)
            {
                session.Lineage.ChooseSpecies(picked);
                session.SaveAccount();
            }

            // Every new life is a fresh spawn of the picked species; the dead body is replaced, not revived.
            replacingBugId = spawner.LocalBugId;
            spawnRequested = true;
            spawner.RequestSpawn(picked);
            if (dead) session.NewLineage();
        }

        private static SpeciesId LocalSpecies(NetworkManager manager)
        {
            NetworkObject player = manager.SpawnManager.GetLocalPlayerObject();
            return player != null && player.TryGetComponent(out NetworkDragonfly bug) ? bug.Species : SpeciesId.Dragonfly;
        }

        private static string StatusLine(NetworkManager manager)
        {
            if (!manager.IsListening) return "Offline (single-player)";
            if (manager.IsHost) return "Hosting: " + manager.ConnectedClientsIds.Count + " player(s)";
            return manager.IsConnectedClient ? "Connected as client " + manager.LocalClientId : "Connecting...";
        }

        /// <summary>
        /// Multiplayer Services starts the NetworkManager itself, so the offline dragonfly steps aside first
        /// (its cursor release must not undo the network player's lock) and comes back if joining fails.
        /// </summary>
        private async Task Online(Task<bool> start)
        {
            status = "";
            canRejoin = false;
            SetOffline(false);
            bool joined = await start;
            if (joined)
            {
                browsing = false;
                return;
            }
            if (!NetSession.IsActive) SetOffline(true);
        }

        private void BeginLocal(NetworkManager manager, bool host)
        {
            if (manager.TryGetComponent(out UnityTransport transport)) transport.SetConnectionData(address, port);

            SetOffline(false);
            bool started = host ? manager.StartHost() : manager.StartClient();
            if (started)
            {
                status = "";
                return;
            }

            status = host ? "Could not host on port " + port : "Could not start the client";
            SetOffline(true);
        }

        /// <summary>
        /// Leaves on the player's own say-so. A host first tells every client why, so they read
        /// "the host closed the marsh" instead of a lost connection.
        /// </summary>
        private void Leave() => _ = LeaveAsync();

        private async Task LeaveAsync()
        {
            leavingOnPurpose = true;
            NetworkManager manager = NetworkManager.Singleton;
            bool toldClients = false;
            if (manager != null && manager.IsHost)
            {
                var clients = manager.ConnectedClientsIds;
                for (int i = clients.Count - 1; i >= 0; i--)
                {
                    if (clients[i] == NetworkManager.ServerClientId) continue;
                    manager.DisconnectClient(clients[i], ClosedByHostReason);
                    toldClients = true;
                }
            }
            // Give the goodbye a moment to reach the clients before the host shuts down.
            if (toldClients) await Task.Delay(ClosingGraceMs);
            await sessions.LeaveAsync();
        }

        private const string ClosedByHostReason = "The host closed the marsh.";
        private const int ClosingGraceMs = 250;

        private void EndedSession()
        {
            NetworkManager manager = NetworkManager.Singleton;
            string reason = manager != null ? manager.DisconnectReason : "";
            bool closedByHost = sessions.ClosedByHost;
            // A client whose host closed the marsh still holds the session object until it leaves.
            if (sessions.InSession) _ = sessions.LeaveAsync();
            sessions.ClearMessage();
            spawnRequested = false;
            replacingBugId = ulong.MaxValue;

            // Only a dropped connection is worth rejoining; the marsh may still be running without us.
            canRejoin = false;
            if (!string.IsNullOrEmpty(reason)) status = reason;
            else if (wasHost) status = "You closed the marsh.";
            else if (leavingOnPurpose) status = "You left the marsh.";
            else if (closedByHost) status = ClosedByHostReason;
            else
            {
                status = "Lost the connection to the marsh.";
                canRejoin = true;
            }
            leavingOnPurpose = false;
            wasHost = false;
            SetOffline(true);
            if (offlineDragonfly != null) LocalDragonflyBinder.Bind(offlineDragonfly);
        }

        private void SetOffline(bool on)
        {
            if (offlineDragonfly != null) offlineDragonfly.gameObject.SetActive(on);
            if (offlineOnly == null) return;
            for (int i = 0; i < offlineOnly.Length; i++)
            {
                if (offlineOnly[i] != null) offlineOnly[i].SetActive(on);
            }
        }
    }
}
