using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// What a dragonfly could settle on below it. A generated marsh's lily pads and reeds are only visual meshes, and its
    /// pond water has no collider (a ray would find the pond bed), so those are answered from the marsh's own data.
    /// </summary>
    public static class PerchSurfaces
    {
        private const float ReedReach = 0.35f;

        /// <summary>
        /// The highest surface within <paramref name="reach"/> metres under <paramref name="from"/>: the solid ground a
        /// ray found, a lily pad, or a reed tip. A null layout or list just offers nothing.
        /// </summary>
        public static bool TryFind(MarshLayout layout, IReadOnlyList<MarshLilyPad> pads, IReadOnlyList<Vector3> reedTops,
                                   Vector3 from, float reach, bool hasGround, Vector3 ground, out Vector3 point)
        {
            point = default;
            bool found = false;
            if (hasGround && !Underwater(layout, from, ground)) Offer(from, reach, ground, ref found, ref point);

            if (pads != null)
            {
                for (int i = 0; i < pads.Count; i++)
                {
                    MarshLilyPad pad = pads[i];
                    float x = from.x - pad.Position.x;
                    float z = from.z - pad.Position.z;
                    if (x * x + z * z > pad.Radius * pad.Radius) continue;
                    Offer(from, reach, new Vector3(from.x, pad.Position.y, from.z), ref found, ref point);
                }
            }

            if (reedTops == null) return found;
            float nearest = ReedReach * ReedReach;
            int reed = -1;
            for (int i = 0; i < reedTops.Count; i++)
            {
                Vector3 tip = reedTops[i];
                float x = from.x - tip.x;
                float z = from.z - tip.z;
                float sqr = x * x + z * z;
                if (sqr > nearest || !InReach(from, reach, tip)) continue;
                nearest = sqr;
                reed = i;
            }
            if (reed >= 0) Offer(from, reach, reedTops[reed], ref found, ref point);
            return found;
        }

        private static bool InReach(Vector3 from, float reach, Vector3 surface)
        {
            float height = from.y - surface.y;
            return height >= 0f && height <= reach;
        }

        private static void Offer(Vector3 from, float reach, Vector3 surface, ref bool found, ref Vector3 point)
        {
            if (!InReach(from, reach, surface) || (found && surface.y <= point.y)) return;
            found = true;
            point = surface;
        }

        // True when the solid hit is a pond bed (or anything else drowned) under the water the player sees.
        private static bool Underwater(MarshLayout layout, Vector3 from, Vector3 ground)
        {
            if (layout == null) return false;
            var flat = new Vector2(from.x, from.z);
            for (int i = 0; i < layout.Ponds.Count; i++)
            {
                MarshPond pond = layout.Ponds[i];
                if ((flat - pond.Center).sqrMagnitude > pond.OuterRadius * pond.OuterRadius || pond.Outline.Count == 0) continue;
                // The water is never higher than this, from two height samples: most hits above it skip the outline walks.
                float ceiling = Mathf.Max(
                    MarshLayoutQueries.GroundAt(layout, pond.Outline[0]) - MarshLayoutQueries.WaterBelowShore,
                    MarshLayoutQueries.GroundAt(layout, pond.Center) + 0.05f);
                if (ground.y >= ceiling) continue;
                if (MarshLayoutQueries.InWater(pond, flat) && ground.y < MarshLayoutQueries.WaterLevel(layout, pond)) return true;
            }
            return false;
        }
    }
}
