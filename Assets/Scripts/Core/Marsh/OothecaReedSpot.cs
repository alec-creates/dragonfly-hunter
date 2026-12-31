using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where the reed for a mantis's egg case stands inside the apex territory. The generator's reed beds often miss the
    /// circle, so the marsh always gets one more reed there, picked from the finished layout: every machine finds the same
    /// spot, and nothing the generator placed moves. Maths only.
    /// </summary>
    public static class OothecaReedSpot
    {
        /// <summary>A mantis this close to the reed, along the ground, is on it.</summary>
        public const float Reach = 1.5f;
        private const float Step = 1f;
        // Room for a mantis between the reed and a log or rock, and between the reed and the water.
        private const float Clearance = 1f;

        // Worse than any distance inside the circle, so the kinds of trouble rank before nearness to the middle.
        private const float ObstacleCost = 10000f;
        private const float WaterCost = 1000f;
        private const float HazardCost = 100f;

        /// <summary>
        /// The clear, dry spot nearest the circle's middle, far enough in that a mantis on the reed stays in the circle. When a
        /// pond fills the circle, its shallowest spot.
        /// </summary>
        public static Vector2 Find(MarshLayout layout)
        {
            Vector2 centre = ApexTerritory.CenterOf(layout.PlayableBounds);
            float reach = Mathf.Max(0f, ApexTerritory.RadiusOf(layout.PlayableBounds) - Reach);
            int steps = Mathf.FloorToInt(reach / Step);
            Vector2 best = centre;
            float bestCost = float.MaxValue;
            for (int x = -steps; x <= steps; x++)
            {
                for (int z = -steps; z <= steps; z++)
                {
                    var offset = new Vector2(x * Step, z * Step);
                    if (offset.sqrMagnitude > reach * reach) continue;
                    float cost = offset.magnitude + Trouble(layout, centre + offset);
                    if (cost >= bestCost) continue;
                    bestCost = cost;
                    best = centre + offset;
                }
            }
            return best;
        }

        /// <summary>Whether a mantis at <paramref name="position"/> can lay on the reed at <paramref name="reed"/>.</summary>
        public static bool IsBeside(Vector2 reed, Vector3 position) =>
            (new Vector2(position.x, position.z) - reed).sqrMagnitude <= Reach * Reach;

        private static float Trouble(MarshLayout layout, Vector2 point)
        {
            float cost = 0f;
            for (int i = 0; i < layout.Obstacles.Count; i++)
            {
                float room = layout.Obstacles[i].Radius + Clearance;
                if ((layout.Obstacles[i].Position - point).sqrMagnitude < room * room) cost += ObstacleCost;
            }
            if (MarshLayoutQueries.NearestShoreDistance(layout, point) < Clearance)
            {
                float depth = MarshLayoutQueries.SurfaceAt(layout, point) - MarshLayoutQueries.GroundAt(layout, point);
                cost += WaterCost * (1f + depth);
            }
            if (MarshLayoutQueries.NearHazard(layout, point, MarshLayoutQueries.HazardKeepOff)) cost += HazardCost;
            return cost;
        }
    }
}
