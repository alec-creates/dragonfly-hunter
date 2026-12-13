using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Small IMGUI panel for local two-player testing: Host, Join and Disconnect over UnityTransport.
    /// Without a session the scene's own dragonfly plays as in single-player. When a session starts
    /// that dragonfly (and anything else listed in offlineOnly) is switched off and the networked
    /// player prefab takes over; when the session ends it comes back and the camera and HUD return to it.
    /// It also signs in to Unity Gaming Services in the background, ready for online sessions; local
    /// Host / Join and offline play never wait on that.
    /// </summary>
    public class NetworkConnectUI : MonoBehaviour
    {
        [SerializeField] private string address = "127.0.0.1";
        [SerializeField] private ushort port = 7777;
        [Tooltip("The single-player dragonfly that flies when no session is running.")]
        [SerializeField] private DragonflyController offlineDragonfly;
        [Tooltip("Scene objects that belong to the offline dragonfly, such as its lead marker.")]
        [SerializeField] private GameObject[] offlineOnly;

        private readonly UgsSignIn signIn = new UgsSignIn();
        private bool wasActive;
        private string status = "";
        private string joinLabel;
        private GUIStyle box;

        private void Start()
        {
            joinLabel = "Join " + address + ":" + port;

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
            if (wasActive && !active) RestoreOffline();
            wasActive = active;
        }

        private void OnDestroy()
        {
            // Death and hatching respawn in the marsh during a session, so this only runs when the player
            // really leaves (or the session already ended). Never strand anyone in a half-closed session.
            if (GameSession.Exists) GameSession.Instance.InSharedWorld = false;
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager.IsListening) manager.Shutdown();
        }

        private void OnGUI()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null) return;

            box ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14 };
            GUILayout.BeginArea(new Rect(Screen.width - 230, 10, 220, 200), box);
            GUILayout.Label(StatusLine(manager));
            GUILayout.Label(signIn.Status);
            if (signIn.State == UgsSignIn.SignInState.Failed && GUILayout.Button("Retry sign-in")) _ = signIn.SignInAsync();

            if (!manager.IsListening)
            {
                if (GUILayout.Button("Host")) Begin(manager, host: true);
                if (GUILayout.Button(joinLabel)) Begin(manager, host: false);
            }
            else if (GUILayout.Button("Disconnect"))
            {
                manager.Shutdown();
            }

            if (!string.IsNullOrEmpty(status)) GUILayout.Label(status);
            GUILayout.EndArea();
        }

        private static string StatusLine(NetworkManager manager)
        {
            if (!manager.IsListening) return "Offline (single-player)";
            if (manager.IsHost) return "Hosting: " + manager.ConnectedClientsIds.Count + " player(s)";
            return manager.IsConnectedClient ? "Connected as client " + manager.LocalClientId : "Connecting...";
        }

        private void Begin(NetworkManager manager, bool host)
        {
            if (manager.TryGetComponent(out UnityTransport transport)) transport.SetConnectionData(address, port);

            // Switch the offline dragonfly off first, so its cursor release does not undo the new player's lock.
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

        private void RestoreOffline()
        {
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
