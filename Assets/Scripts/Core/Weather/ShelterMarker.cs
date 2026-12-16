using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Marks a fern frond or broad leaf as shelter: a bug in the space below it is out of the rain, so rain does not slow
    /// it (<see cref="FlightWeather"/>). The canopy is this transform's position; the dry space reaches
    /// <see cref="depth"/> metres below it within <see cref="radius"/>. A low shelter, such as a big lily pad, only
    /// hides small bugs (<see cref="WeatherEffects.FitsLowShelter"/>). Markers keep a static list while enabled, like
    /// the marsh's other registries, so flight code can ask every physics step without a scene search.
    /// </summary>
    public sealed class ShelterMarker : MonoBehaviour
    {
        private static readonly List<ShelterMarker> active = new List<ShelterMarker>();

        [Tooltip("How far the canopy reaches out from its centre, in metres.")]
        [SerializeField] private float radius = 1.2f;
        [Tooltip("How far below the canopy stays dry, in metres.")]
        [SerializeField] private float depth = 1.5f;
        [Tooltip("Too low for a big bug: only small bugs (a moth) fit under it.")]
        [SerializeField] private bool smallBugsOnly;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => active.Clear();

        public static int Count => active.Count;

        public ShelterZone Zone => new ShelterZone(transform.position, radius, depth);

        public bool SmallBugsOnly => smallBugsOnly;

        /// <summary>Sizes a marker added at runtime, such as on a generated fern.</summary>
        public void Configure(float canopyRadius, float dryDepth, bool onlySmallBugs = false)
        {
            radius = canopyRadius;
            depth = dryDepth;
            smallBugsOnly = onlySmallBugs;
        }

        /// <summary>
        /// True when <paramref name="point"/> is under any enabled shelter that fits the bug: every shelter for a
        /// <paramref name="smallBug"/>, only the tall ones otherwise.
        /// </summary>
        public static bool Covers(Vector3 point, bool smallBug = false)
        {
            for (int i = 0; i < active.Count; i++)
            {
                ShelterMarker marker = active[i];
                if (marker.smallBugsOnly && !smallBug) continue;
                if (marker.Zone.Covers(point)) return true;
            }
            return false;
        }

        private void OnEnable() => active.Add(this);
        private void OnDisable() => active.Remove(this);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f);
            Vector3 top = transform.position;
            Gizmos.DrawWireSphere(top, radius);
            Gizmos.DrawLine(top, top + Vector3.down * depth);
        }
    }
}
