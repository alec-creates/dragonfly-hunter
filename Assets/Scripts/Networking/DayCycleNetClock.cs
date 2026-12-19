using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Feeds the session's server time into the <see cref="MarshDayCycle"/> while online, so the host and every client
    /// see the same time of day and, in the live marsh, stand at the same point of the one-way run clock (the same
    /// countdown to Dusk and Night, and the same Night threat on the host's birds). The run counts from when the host
    /// opened the session. Offline the cycle keeps its own clock, from when the scene loaded.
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
