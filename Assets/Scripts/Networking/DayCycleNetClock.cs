using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Feeds the marsh's shared clock into the <see cref="MarshDayCycle"/>, so the host and every client see the same time of
    /// day, and the host's birds hunt by the light every player sees. In the marsh that clock is the weather's
    /// (<see cref="WeatherDriver.RunSeconds"/>): it carries on when a session starts or ends, and the host already shares its
    /// start with every client. A client keeps its own hour until that arrives, then takes the host's at once.
    /// Without weather (the Arena), and in an extraction run, whose clock counts from when the host opened the session, it is
    /// the server time while online, and offline the cycle keeps its own clock.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class DayCycleNetClock : MonoBehaviour
    {
        [SerializeField] private MarshDayCycle cycle;

        private readonly WeatherLookup weather = new WeatherLookup();

        private void Update()
        {
            if (cycle == null) return;
            WeatherDriver driver = cycle.IsRunClock ? null : weather.Driver;
            if (driver != null)
            {
                cycle.UseSharedClock(driver.RunSeconds);
                return;
            }
            if (!NetSession.IsShared) return;
            NetworkManager manager = NetworkManager.Singleton;
            // While a client is still joining its server time reads zero, which would flash midday.
            if (!manager.IsServer && !manager.IsConnectedClient) return;
            cycle.UseSharedClock(manager.ServerTime.Time);
        }
    }
}
