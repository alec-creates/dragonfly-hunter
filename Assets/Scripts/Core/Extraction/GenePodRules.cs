using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>Where dropped Gene Pods land and how close a bug must come to take one.</summary>
    public static class GenePodRules
    {
        /// <summary>A bug this close to a pod (centre to centre) picks it up, if it has room.</summary>
        public const float PickupRadius = 1.8f;

        /// <summary>Pods dropped together spread on a ring this wide, so each can be seen and grabbed.</summary>
        public const float SpreadRadius = 1.2f;

        /// <summary>Pods float this high over the ground or water they settle on.</summary>
        public const float HoverHeight = 1.4f;

        /// <summary>
        /// Where pod <paramref name="index"/> of <paramref name="count"/> dropped at <paramref name="origin"/> lands: a lone
        /// pod right there, several spread evenly around it. Same height as the origin; the caller settles it.
        /// </summary>
        public static Vector3 DropPosition(Vector3 origin, int index, int count)
        {
            if (count <= 1) return origin;
            float angle = (index % count) * Mathf.PI * 2f / count + 0.6f;
            return origin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * SpreadRadius;
        }
    }
}
