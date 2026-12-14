using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// What the main menu asked the marsh to do once it has loaded: join a marsh through Quick Play, or open the
    /// marsh browser. <see cref="NetworkConnectUI"/> takes the request as soon as sign-in finishes. A one-shot hand-off
    /// across the scene load; nothing else should keep state here.
    /// </summary>
    public static class MarshLaunch
    {
        public enum Request { None, QuickPlay, Browse }

        public static Request Pending { get; private set; }

        public static void Ask(Request request) => Pending = request;

        /// <summary>Returns the pending request and clears it.</summary>
        public static Request Take()
        {
            Request taken = Pending;
            Pending = Request.None;
            return taken;
        }

        // Domain reload is off in this project: a request must not leak into the next play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Pending = Request.None;
    }
}
