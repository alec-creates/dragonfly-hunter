using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Where everything in the marsh sits, in one place, so the ground painting, water, reeds and landmarks agree.
    /// X runs across the marsh, Z from the birth pond (south) to the better pond (north).
    /// </summary>
    internal static class MarshSceneLayout
    {
        public const float HalfWidth = 40f;
        public const float HalfLength = 110f;

        /// <summary>The flat floor reaches this far; the banks rise beyond it.</summary>
        public const float FlatHalfWidth = HalfWidth + 4f;
        public const float FlatHalfLength = HalfLength + 4f;
        public const float BankHeight = 6f;
        /// <summary>How far past the flat floor the banks take to reach their full height.</summary>
        public const float BankRise = 14f;
        /// <summary>How far past the flat floor the detailed ground (and its texture) reaches.</summary>
        public const float BankDepth = 30f;

        public static readonly Vector3 BirthPond = new Vector3(0f, 0f, -HalfLength + 15f);
        public const float BirthPondDiameter = 34f;
        public static readonly Vector3 GoalPond = new Vector3(0f, 0f, HalfLength - 18f);
        public const float GoalPondDiameter = 30f;

        /// <summary>The Lily Pond landmark: x, z and diameter.</summary>
        public static readonly Vector3 LilyPond = new Vector3(17f, 60f, 14f);

        /// <summary>Puddles: x, z and diameter. Hand placed so none overlap, the meadow, or the mantis reeds.
        /// Declared after LilyPond on purpose: static fields initialise in order.</summary>
        public static readonly Vector3[] Puddles =
        {
            new Vector3(8f, -13f, 15f),
            new Vector3(-4f, -62f, 10f),
            new Vector3(-22f, -4f, 12f),
            new Vector3(-19f, 28f, 15f),
            new Vector3(-4f, 13f, 12f),
            new Vector3(26f, -43f, 12f),
            LilyPond,
        };

        public static readonly Vector3 MeadowCentre = new Vector3(-24f, 0f, -40f);
        public static readonly Vector2 MeadowHalfSize = new Vector2(11f, 15f);
        public static readonly Vector3 MantisThicket = new Vector3(26f, 0f, 12f);
        public static readonly Vector2 MantisHalfSize = new Vector2(8f, 12f);

        public static readonly Vector3 FallenLog = new Vector3(-14f, 0f, 66f);
        public static readonly Vector3 BigRock = new Vector3(24f, 0f, -76f);
        public static readonly Vector3 DeadTree = new Vector3(-29f, 0f, 9f);

        /// <summary>Every water body: x, z and diameter, ponds first.</summary>
        public static Vector3[] AllWater()
        {
            var all = new Vector3[Puddles.Length + 2];
            all[0] = new Vector3(BirthPond.x, BirthPond.z, BirthPondDiameter);
            all[1] = new Vector3(GoalPond.x, GoalPond.z, GoalPondDiameter);
            for (int i = 0; i < Puddles.Length; i++) all[i + 2] = Puddles[i];
            return all;
        }

        /// <summary>Ground height: flat inside the marsh, rising into soft banks all round.</summary>
        public static float GroundHeight(float x, float z)
        {
            float past = Mathf.Max(Mathf.Abs(x) - FlatHalfWidth, Mathf.Abs(z) - FlatHalfLength);
            if (past <= 0f) return 0f;
            // A gentle wobble so the bank top is not a ruler line.
            float wobble = 1f + 0.18f * Mathf.Sin(x * 0.11f + z * 0.07f) * Mathf.Sin(z * 0.05f - x * 0.03f);
            return BankHeight * wobble * Mathf.SmoothStep(0f, 1f, past / BankRise);
        }

        /// <summary>How far a point lies outside the flat floor (0 inside).</summary>
        public static float DistancePastFloor(float x, float z) =>
            Mathf.Max(0f, Mathf.Max(Mathf.Abs(x) - FlatHalfWidth, Mathf.Abs(z) - FlatHalfLength));

        /// <summary>Distance from the nearest water edge; negative inside the water.</summary>
        public static float DistanceToWater(float x, float z)
        {
            float best = float.MaxValue;
            Vector3[] water = AllWater();
            for (int i = 0; i < water.Length; i++)
            {
                float d = new Vector2(x - water[i].x, z - water[i].y).magnitude - water[i].z * 0.5f;
                if (d < best) best = d;
            }
            return best;
        }

        public static bool InMeadow(float x, float z, float margin) =>
            Mathf.Abs(x - MeadowCentre.x) < MeadowHalfSize.x + margin && Mathf.Abs(z - MeadowCentre.z) < MeadowHalfSize.y + margin;

        public static bool InMantisThicket(float x, float z, float margin) =>
            Mathf.Abs(x - MantisThicket.x) < MantisHalfSize.x + margin && Mathf.Abs(z - MantisThicket.z) < MantisHalfSize.y + margin;

        /// <summary>True where a reed clump with colliders may stand: not in water, the meadow, the mantis reeds,
        /// on a landmark, or near where lives begin.</summary>
        public static bool ClearForClump(float x, float z)
        {
            if (Mathf.Abs(x) > HalfWidth - 3f || Mathf.Abs(z) > HalfLength - 3f) return false;
            if (DistanceToWater(x, z) < 2f) return false;
            if (new Vector2(x - BirthPond.x, z - BirthPond.z).magnitude < BirthPondDiameter * 0.5f + 5f) return false;
            if (InMeadow(x, z, 3f) || InMantisThicket(x, z, 2f)) return false;
            // Wide enough that no reed collider comes within a dragonfly-wedging gap of a landmark.
            if (Near(x, z, FallenLog, 14f) || Near(x, z, BigRock, 10f) || Near(x, z, DeadTree, 12f)) return false;
            return true;
        }

        private static bool Near(float x, float z, Vector3 point, float radius) =>
            new Vector2(x - point.x, z - point.z).sqrMagnitude < radius * radius;
    }
}
