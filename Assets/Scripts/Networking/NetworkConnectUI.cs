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
using UnityEngine.InputSystem;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// IMGUI marsh menu. Signs in to Unity Gaming Services in the background, then offers online marshes
    /// over Relay: Quick Play, a browser of open marshes, hosting (public or private), joining by code,
    /// and leaving. Direct Host / Join on a local address stays as an Editor-only test fallback.
    /// Without a session the scene's own bodies play as in single-player. In the live marsh every life starts as a
    /// local juvenile (each player's own pond); once it molts, this player's adult is a networked bug the host spawns
    /// at the emergence point through <see cref="MarshPlayerSpawner"/>, standing in for the local adult, and it is
    /// removed when the next life starts. A juvenile others can see (the mantis nymph) gets a shared copy the same way.
    /// The session itself never ends for a molt, a death, or a hatch. An adult that only exists as a networked bug
    /// (the mantis) is played offline on a private host on this machine (loopback only, nobody can join), started at the
    /// molt and closed when the next life starts; the panel still reads as offline.
    /// Species are picked in the nymph stage (<see cref="UI.LineageSpeciesPicker"/>). Online marshes also carry
    /// proximity voice through <see cref="ProximityVoice"/>, which takes open mic and voice volume from the player's
    /// settings (<see cref="GameSettings"/>). A Quick Play or Browse picked on the main menu (<see cref="MarshLaunch"/>)
    /// runs here once sign-in finishes. The panel also shows the marsh's seed as its 7-character code: offline, New Seed
    /// rolls a fresh marsh and a typed code plays a shared one (<see cref="MarshSpawner"/>), and hosting shares it.
    /// </summary>
    public class NetworkConnectUI : MonoBehaviour
    {
        [SerializeField] private string address = "127.0.0.1";
        [SerializeField] private ushort port = 7777;
        [Tooltip("The single-player dragonfly that flies when no session is running.")]
        [SerializeField] private DragonflyController offlineDragonfly;
        [Tooltip("The networked adult moth, for players whose lineage is a moth. Registered as a network prefab.")]
        [SerializeField] private GameObject networkMothPrefab;
        [Tooltip("Scene objects that belong to the offline dragonfly, such as its lead marker. Unused with a live marsh, which owns them.")]
        [SerializeField] private GameObject[] offlineOnly;
        [Tooltip("The scene's live marsh. Its stage decides when this player has a shared adult.")]
        [SerializeField] private LiveMarsh liveMarsh;

        private const float PanelWidth = 300f;
        private const float PanelMargin = 24f;

        /// <summary>The strip of the screen's right side the panel covers, at 1080p. In-play text that can move keeps out of it.</summary>
        public const float ScreenShare = PanelWidth + PanelMargin;

        private readonly UgsSignIn signIn = new UgsSignIn();
        private readonly SessionService sessions = new SessionService();
        private readonly ProximityVoice voice = new ProximityVoice();
        private MarshPlayerSpawner spawner;
        private bool adultRequested;
        private bool juvenileRequested;
        private SpeciesId juvenileRequestedSpecies;
        private bool removeRequested;
        private bool soloHost;
        private bool soloHostFailed;
        private bool endingSolo;
        private bool goingOnline;
        private bool wasActive;
        private bool wasHost;
        private bool leavingOnPurpose;
        private bool canRejoin;
        private bool browsing;
        private string status = "";
        private string joinCode = "";
        private string joinLabel;
        private Vector2 browseScroll;
        private GUIStyle talkingTag;
        private MarshSpawner marsh;
        private string seedEntry = "";
        private string seedNote = "";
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
            if (NetworkManager.Singleton != null) spawner = new MarshPlayerSpawner(NetworkManager.Singleton, networkMothPrefab);

            voice.LoadSettings();
            ApplyVoiceSettings();
            GameSettings.Repository.Changed += ApplyVoiceSettings;
            _ = signIn.SignInAsync();
        }

        private void Update()
        {
            bool active = NetSession.IsActive;
            if (active != wasActive && GameSession.Exists) GameSession.Instance.InSharedWorld = active;
            if (wasActive && !active)
            {
                // Only now: a private host that is still closing must not pass for a shared one.
                NetSession.IsSolo = false;
                EndedSession();
            }
            if (active && NetworkManager.Singleton != null) wasHost = NetworkManager.Singleton.IsHost;
            wasActive = active;
            SyncSharedAdult();
            TickVoice();
            TakeMenuRequest();
            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame && voice.State == ProximityVoice.VoiceState.InChannel)
                voice.SetMuteOthers(!voice.MuteOthers);
        }

        /// <summary>Runs the main menu's Quick Play or Browse once this player is signed in.</summary>
        private void TakeMenuRequest()
        {
            if (MarshLaunch.Pending == MarshLaunch.Request.None) return;
            if (signIn.State == UgsSignIn.SignInState.Failed)
            {
                MarshLaunch.Take();
                status = "Could not reach online marshes, so this marsh is offline.";
                return;
            }
            if (!signIn.IsSignedIn || sessions.IsBusy || sessions.InSession || NetSession.IsActive) return;

            if (MarshLaunch.Take() == MarshLaunch.Request.QuickPlay)
            {
                _ = Online(sessions.QuickPlayAsync());
                return;
            }
            browsing = true;
            _ = sessions.RefreshBrowseAsync();
        }

        private void ApplyVoiceSettings()
        {
            PlayerSettings settings = GameSettings.Current;
            voice.ApplySettings(settings.VoiceMode == VoiceMode.OpenMic, settings.EffectiveVoiceVolume);
        }

        private void OnDestroy()
        {
            // Molts, deaths and hatches all happen in place during a session, so this only runs when the player
            // really leaves (or the session already ended). Never strand anyone in a half-closed session.
            if (GameSession.Exists) GameSession.Instance.InSharedWorld = false;
            NetSession.IsSolo = false;
            GameSettings.Repository.Changed -= ApplyVoiceSettings;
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

            UiTheme.Begin();
            GUI.depth = -60; // above the run screens
            DrawTalkingTags(manager);

            float width = UiTheme.S(PanelWidth);
            float margin = UiTheme.S(PanelMargin);
            float height = UiTheme.S(browsing && !manager.IsListening ? 520f : 560f);
            GUILayout.BeginArea(new Rect(Screen.width - width - margin, margin, width, height), GUI.skin.box);
            GUILayout.Label(StatusLine(manager), UiTheme.Subheading);
            GUILayout.Label(signIn.Status, UiTheme.Small);
            GUILayout.Space(UiTheme.S(8f));
            if (signIn.State == UgsSignIn.SignInState.Failed && GUILayout.Button("Retry sign-in")) _ = signIn.SignInAsync();

            DrawMarshSeed();
            if (soloHost) GUILayout.Label("Your mantis is played on a private marsh on this computer. Online play opens again with your next life.", UiTheme.Muted16);
            else if (manager.IsListening) DrawInSession(manager);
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
            joinCode = GUILayout.TextField(joinCode, 12, GUILayout.Width(UiTheme.S(130f)));
            bool canJoinCode = GUI.enabled && joinCode.Trim().Length > 0;
            GUI.enabled = canJoinCode;
            if (GUILayout.Button("Join code")) _ = Online(sessions.JoinByCodeAsync(joinCode));
            GUILayout.EndHorizontal();
            GUI.enabled = true;
            if (sessions.IsBusy) GUILayout.Label("Connecting...");

#if UNITY_EDITOR
            GUILayout.Space(UiTheme.S(6f));
            if (GUILayout.Button("Local test: host")) BeginLocal(manager, host: true);
            if (GUILayout.Button(joinLabel)) BeginLocal(manager, host: false);
#endif
        }

        /// <summary>
        /// The marsh's seed code. Offline it can be rolled again or replaced by a code someone shared; in a session the
        /// host's seed is shown and fixed.
        /// </summary>
        private void DrawMarshSeed()
        {
            if (marsh == null) marsh = FindAnyObjectByType<MarshSpawner>();
            if (marsh == null || marsh.Layout == null) return;

            GUILayout.BeginHorizontal();
            GUILayout.Label("Seed: " + marsh.SeedCode, UiTheme.Subheading);
            GUI.enabled = marsh.CanChooseSeed;
            if (GUILayout.Button("New Seed", GUILayout.Width(UiTheme.S(90f))))
            {
                marsh.UseSeed(MarshSeed.NewSeed());
                seedNote = "";
            }
            GUILayout.EndHorizontal();

            if (marsh.CanChooseSeed)
            {
                GUILayout.BeginHorizontal();
                seedEntry = GUILayout.TextField(seedEntry, MarshSeed.CodeLength + 4, GUILayout.Width(UiTheme.S(130f)));
                GUI.enabled = seedEntry.Trim().Length > 0;
                if (GUILayout.Button("Play seed"))
                {
                    if (MarshSeed.TryParse(seedEntry, out int seed))
                    {
                        marsh.UseSeed(seed);
                        seedEntry = "";
                        seedNote = "";
                    }
                    else
                    {
                        seedNote = "That is not a marsh code (7 letters and digits).";
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUI.enabled = true;
            if (marsh.HostHashMismatch) GUILayout.Label("This marsh came out differently from the host's.", UiTheme.Small);
            else if (!string.IsNullOrEmpty(seedNote)) GUILayout.Label(seedNote, UiTheme.Small);
            GUILayout.Space(UiTheme.S(6f));
        }

        private void DrawBrowser()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Back")) browsing = false;
            GUI.enabled = sessions.CanRefreshBrowse;
            if (GUILayout.Button("Refresh")) _ = sessions.RefreshBrowseAsync();
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            browseScroll = GUILayout.BeginScrollView(browseScroll, GUILayout.Height(UiTheme.S(250f)));
            var results = sessions.BrowseResults;
            for (int i = 0; i < results.Count; i++)
            {
                ISessionInfo info = results[i];
                int players = info.MaxPlayers - info.AvailableSlots;
                GUILayout.BeginHorizontal();
                GUILayout.Label(info.Name + "  " + players + "/" + info.MaxPlayers, GUILayout.Width(UiTheme.S(190f)));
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
            GUILayout.Space(UiTheme.S(4f));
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
            if (openMic != voice.OpenMic) GameSettings.Current.VoiceMode = openMic ? VoiceMode.OpenMic : VoiceMode.PushToTalk;
            bool muteOthers = GUILayout.Toggle(voice.MuteOthers, "Mute other players  (M)");
            if (muteOthers != voice.MuteOthers) voice.SetMuteOthers(muteOthers);
            DrawVoicePlayers();
        }

        /// <summary>Everyone else in voice, by the short id their own panel shows, with a mute toggle each.</summary>
        private void DrawVoicePlayers()
        {
            ReadOnlyCollection<VivoxParticipant> people = voice.Participants;
            if (people == null || people.Count <= 1) return;
            voiceScroll = GUILayout.BeginScrollView(voiceScroll, GUILayout.Height(UiTheme.S(90f)));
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
            talkingTag ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, font = UiTheme.SemiBold, padding = new RectOffset(4, 4, 2, 2) };
            talkingTag.fontSize = UiTheme.TextSize(14f);
            float width = UiTheme.S(96f), height = UiTheme.S(28f);

            foreach (NetworkObject spawned in manager.SpawnManager.SpawnedObjectsList)
            {
                if (spawned.IsOwner || !spawned.TryGetComponent(out NetworkDragonfly bug)) continue;
                if (!voice.IsSpeaking(bug.ServicesPlayerId)) continue;
                Vector3 screen = view.WorldToScreenPoint(bug.Body.position + Vector3.up * TalkingTagHeight);
                if (screen.z <= 0f) continue; // behind the camera
                GUI.Box(new Rect(screen.x - width * 0.5f, Screen.height - screen.y - height * 0.5f, width, height), "talking", talkingTag);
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
        /// This player's shared bug follows the live marsh: it exists while the player is an adult in a connected
        /// session, or a juvenile (every species' is seen by the others). Molting (or joining as an adult) asks the host for
        /// the adult at the adult's spot; a new life, which starts as a local juvenile, asks for the juvenile's shared
        /// copy or for the adult to be removed. A dead adult stays until then, as before. Offline, an adult with no local
        /// body (the mantis) gets a private host first.
        /// </summary>
        private void SyncSharedAdult()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (liveMarsh == null || !liveMarsh.IsAdult)
            {
                // The private offline host lasts one adult life.
                soloHostFailed = false;
                if (soloHost) StopSoloHost();
            }
            if (spawner == null || liveMarsh == null || manager == null || !manager.IsConnectedClient || !GameSession.Exists)
            {
                adultRequested = false;
                juvenileRequested = false;
                removeRequested = false;
                if (NeedsSoloHost(manager)) StartSoloHost(manager);
                return;
            }

            SpeciesId species = GameSession.Instance.Lineage.SpeciesId;
            if (liveMarsh.IsAdult)
            {
                removeRequested = false;
                juvenileRequested = false;
                if (adultRequested || (spawner.HasLocalBug && !spawner.LocalBugIsJuvenile)) return;
                if (!spawner.IsPlayable(species)) return;
                spawner.RequestSpawn(species, liveMarsh.AdultPosition, liveMarsh.AdultRotation);
                adultRequested = true;
                return;
            }

            adultRequested = false;
            GameObject juvenile = liveMarsh.ActiveJuvenileBody;
            if (liveMarsh.CurrentSpecies == species && juvenile != null && spawner.HasSharedJuvenile(species))
            {
                removeRequested = false;
                // A species picked over the fresh juvenile swaps its shared copy for the new species'.
                if (spawner.LocalJuvenileSpecies == species) return;
                if (juvenileRequested && juvenileRequestedSpecies == species) return;
                spawner.RequestJuvenile(species, juvenile.transform.position, juvenile.transform.rotation);
                juvenileRequested = true;
                juvenileRequestedSpecies = species;
                return;
            }

            juvenileRequested = false;
            if (removeRequested || !spawner.HasLocalBug) return;
            spawner.RequestRemove();
            removeRequested = true;
        }

        /// <summary>
        /// True offline when the lineage's adult has no local body (the mantis walks only as a networked bug) and
        /// nothing else is about to start a session.
        /// </summary>
        private bool NeedsSoloHost(NetworkManager manager)
        {
            if (manager == null || manager.IsListening || soloHostFailed || goingOnline) return false;
            if (liveMarsh == null || !liveMarsh.IsAdult || liveMarsh.ActiveAdultBody != null || !GameSession.Exists) return false;
            if (sessions.IsBusy || sessions.InSession || MarshLaunch.Pending != MarshLaunch.Request.None) return false;
            return spawner != null && spawner.IsPlayable(GameSession.Instance.Lineage.SpeciesId);
        }

        /// <summary>A host on this machine only (loopback), so the networked adult can be played single-player.</summary>
        private void StartSoloHost(NetworkManager manager)
        {
            if (manager.TryGetComponent(out UnityTransport transport)) transport.SetConnectionData(LoopbackAddress, 0, LoopbackAddress);
            SetOffline(false);
            NetSession.IsSolo = true;
            soloHost = manager.StartHost();
            if (soloHost) return;
            NetSession.IsSolo = false;
            // Do not retry every frame: try again with the next life.
            soloHostFailed = true;
            status = "Could not start the offline mantis.";
            SetOffline(true);
        }

        private void StopSoloHost()
        {
            soloHost = false;
            endingSolo = true;
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager.IsListening) manager.Shutdown();
        }

        private const string LoopbackAddress = "127.0.0.1";

        private string StatusLine(NetworkManager manager)
        {
            if (!manager.IsListening || soloHost) return "Offline (single-player)";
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
            goingOnline = true;
            SetOffline(false);
            bool joined;
            try
            {
                joined = await start;
            }
            finally
            {
                goingOnline = false;
            }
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
            adultRequested = false;
            juvenileRequested = false;
            removeRequested = false;
            if (soloHost || endingSolo)
            {
                // The private offline host closed: nothing to tell the player, who never saw it.
                soloHost = false;
                endingSolo = false;
                wasHost = false;
                SetOffline(true);
                return;
            }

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
            // A moth lineage flies the offline moth again: the chase camera follows it instead.
            GameObject adult = liveMarsh != null ? liveMarsh.ActiveAdultBody : null;
            if (adult != null && adult.TryGetComponent(out MothController moth))
            {
                ChaseCamera chase = FindAnyObjectByType<ChaseCamera>(FindObjectsInactive.Include);
                if (chase != null) chase.SetTarget(moth);
            }
        }

        private void SetOffline(bool on)
        {
            // The live marsh owns the local bodies: it only needs to know whether a networked adult stands in.
            if (liveMarsh != null)
            {
                liveMarsh.LocalAdultSuppressed = !on;
                return;
            }
            if (offlineDragonfly != null) offlineDragonfly.gameObject.SetActive(on);
            if (offlineOnly == null) return;
            for (int i = 0; i < offlineOnly.Length; i++)
            {
                if (offlineOnly[i] != null) offlineOnly[i].SetActive(on);
            }
        }
    }
}
