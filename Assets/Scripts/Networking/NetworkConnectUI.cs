using System.Threading.Tasks;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Multiplayer;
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

        private readonly UgsSignIn signIn = new UgsSignIn();
        private readonly SessionService sessions = new SessionService();
        private bool wasActive;
        private bool browsing;
        private string status = "";
        private string joinCode = "";
        private string joinLabel;
        private Vector2 browseScroll;
        private GUIStyle box;

        private void Start()
        {
            joinLabel = "Local test: join " + address + ":" + port;

            // NetworkManager survives scene loads, so returning to this scene brings a second copy. Keep the first.
            NetworkManager[] managers = FindObjectsByType<NetworkManager>();
            for (int i = 0; i < managers.Length; i++)
            {
                if (managers[i] != NetworkManager.Singleton) Destroy(managers[i].gameObject);
            }

            _ = signIn.SignInAsync();
        }

        private void Update()
        {
            bool active = NetSession.IsActive;
            if (active != wasActive && GameSession.Exists) GameSession.Instance.InSharedWorld = active;
            if (wasActive && !active) EndedSession();
            wasActive = active;
        }

        private void OnDestroy()
        {
            // Death and hatching respawn in the marsh during a session, so this only runs when the player
            // really leaves (or the session already ended). Never strand anyone in a half-closed session.
            if (GameSession.Exists) GameSession.Instance.InSharedWorld = false;
            if (sessions.InSession)
            {
                _ = sessions.LeaveAsync();
                return;
            }
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager.IsListening) manager.Shutdown();
        }

        private void OnGUI()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null) return;

            box ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14 };
            float height = browsing && !manager.IsListening ? 420f : 300f;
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
            GUI.enabled = signIn.IsSignedIn && !sessions.IsBusy;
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
            if (GUILayout.Button(session.IsHost ? "Close marsh" : "Leave marsh")) _ = sessions.LeaveAsync();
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

        private void EndedSession()
        {
            // A client whose host closed the marsh still holds the session object until it leaves.
            if (sessions.InSession) _ = sessions.LeaveAsync();
            status = "Session ended";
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
