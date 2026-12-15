using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Feeds the session's server time into the <see cref="MarshDayCycle"/> while online, so the host and every client
    /// see the same time of day. Offline the cycle keeps its own clock.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class DayCycleNetClock : MonoBehaviour
    {
        [SerializeField] private MarshDayCycle cycle;

        private void Update()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (cycle == null || manager == null || !manager.IsListening) return;
            cycle.UseSharedClock(manager.ServerTime.Time);
        }
    }
}
