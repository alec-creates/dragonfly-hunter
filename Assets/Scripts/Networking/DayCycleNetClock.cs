using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Feeds the session's server time into the <see cref="MarshDayCycle"/> while online, so the host and every client
    /// see the same time of day, and the host's birds hunt by the light every player sees. A late joiner lands in the same
    /// hour. In an extraction run it also puts everyone at the same point of the one-way run clock, counted from when the host
    /// opened the session. Offline the cycle keeps its own clock, from when the scene loaded, and so it does on
    /// an offline mantis's private host, so the hour carries on through the molt.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class DayCycleNetClock : MonoBehaviour
    {
        [SerializeField] private MarshDayCycle cycle;

        private void Update()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (cycle == null || !NetSession.IsShared) return;
            // While a client is still joining its server time reads zero, which would flash midday.
            if (!manager.IsServer && !manager.IsConnectedClient) return;
            cycle.UseSharedClock(manager.ServerTime.Time);
        }
    }
}
