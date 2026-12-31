using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Whether an adult mantis stands among reeds. Judged across the ground only: reed ground is uneven and the mantis's
    /// origin is at its feet, so a height test would miss a mantis standing in the thick of them.
    /// </summary>
    public static class MantisReeds
    {
        /// <summary>True inside any of the marsh's reed beds, however small.</summary>
        public static bool InBed(IReadOnlyList<MarshReedBed> beds, Vector3 position)
        {
            if (beds == null) return false;
            for (int i = 0; i < beds.Count; i++)
            {
                float x = position.x - beds[i].Center.x;
                float z = position.z - beds[i].Center.y;
                if (x * x + z * z <= beds[i].Radius * beds[i].Radius) return true;
            }
            return false;
        }

        /// <summary>True over the footprint of <paramref name="zone"/>, whatever the height.</summary>
        public static bool InZone(HabitatZone zone, Vector3 position) =>
            zone != null && zone.Contains(new Vector3(position.x, zone.transform.position.y, position.z));
    }
}
