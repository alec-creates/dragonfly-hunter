using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where the split creature meshes (<see cref="CreatureMeshSet"/>) were cut, and what the pieces are called. The numbers
    /// come from the Blender models: change them only with the meshes.
    /// A leg piece's vertices are in the model's space, so its mesh fits a piece with an identity transform (the
    /// <see cref="CreatureSkin"/> moves the origin to the joint when it puts one on). An abdomen piece's vertices are in the
    /// unit box of the whole abdomen mesh, so it takes the whole abdomen's transform as it is.
    /// </summary>
    public static class CreatureJoints
    {
        /// <summary>The walking legs, middle pair first and left before right. The front pair hunts and is not one of these.</summary>
        public const int LegCount = 4;
        public const string UpperSuffix = "Upper";
        public const string LowerSuffix = "Lower";
        /// <summary>The abdomen's pieces are this and a number, from 1 at the front.</summary>
        public const string AbdomenPrefix = "Abdomen";
        /// <summary>The dragonfly's walking legs before they were split: all four in one piece.</summary>
        public const string AllLegs = "Legs";

        /// <summary>How far a mesh may stick out past its joints: about a leg's thickness.</summary>
        private const float JointSlack = 0.04f;
        // The modelled abdomens bulge a little out of the box they stand in for.
        private const float UnitBoxHalf = 0.62f;

        private static readonly string[] legNames =
        {
            MantisLegs.MiddlePrefix + "L", MantisLegs.MiddlePrefix + "R", MantisLegs.HindPrefix + "L", MantisLegs.HindPrefix + "R",
        };

        private static readonly LegJoints[] dragonflyLegs = Pairs(
            new Vector3(-0.03f, -0.08f, 0.03f), new Vector3(-0.12f, -0.12f, 0.12f), new Vector3(-0.14f, -0.31f, -0.01f),
            new Vector3(-0.03f, -0.08f, -0.08f), new Vector3(-0.12f, -0.12f, -0.04f), new Vector3(-0.14f, -0.31f, -0.17f));

        private static readonly LegJoints[] mantisLegs = Pairs(
            MantisLegs.Hip(1, true), new Vector3(-0.24f, 0.06f, -0.02f), new Vector3(-0.34f, -0.34f, 0.03f),
            MantisLegs.Hip(2, true), new Vector3(-0.26f, 0.10f, -0.40f), new Vector3(-0.38f, -0.16f, -0.70f));

        private static readonly Vector3[] none = new Vector3[0];
        private static readonly Vector3[] dragonflyAbdomen =
        {
            new Vector3(0f, 0f, 0.175f), new Vector3(0f, 0f, -0.125f), new Vector3(0f, 0f, -0.325f),
        };
        private static readonly Vector3[] mantisAbdomen = { new Vector3(0f, 0.0224f, 0.1843f), new Vector3(0f, 0.0898f, -0.1014f) };

        public static string LegName(int leg) => legNames[leg];
        /// <summary>1 middle, 2 hind, as in <see cref="GaitCycle"/>.</summary>
        public static int RowOf(int leg) => leg < 2 ? 1 : 2;
        public static bool IsLeft(int leg) => leg % 2 == 0;

        public static LegJoints Leg(CreatureKind kind, int leg) => (kind == CreatureKind.Mantis ? mantisLegs : dragonflyLegs)[leg];

        /// <summary>The joints between the abdomen's pieces, front to back, in the abdomen mesh's unit space. One fewer than the pieces.</summary>
        public static IReadOnlyList<Vector3> Abdomen(CreatureKind kind) =>
            kind == CreatureKind.Dragonfly ? dragonflyAbdomen : kind == CreatureKind.Mantis ? mantisAbdomen : none;

        /// <summary>What is wrong with where a leg piece's mesh lies, or null. It has to span its own two joints and little else.</summary>
        public static string LegProblem(CreatureKind kind, int leg, bool isUpper, Bounds mesh)
        {
            LegJoints joints = Leg(kind, leg);
            var wanted = new Bounds(isUpper ? joints.Hip : joints.Foot, Vector3.zero);
            wanted.Encapsulate(joints.Knee);
            return IsClose(mesh.min, wanted.min) && IsClose(mesh.max, wanted.max) ? null
                : $"spans {mesh.min:F3} to {mesh.max:F3}, but its joints {wanted.min:F3} to {wanted.max:F3}";
        }

        /// <summary>As above for an abdomen piece, from 1 at the front: inside the unit box and cut off at the joint behind it.</summary>
        public static string AbdomenProblem(CreatureKind kind, int piece, Bounds mesh)
        {
            IReadOnlyList<Vector3> joints = Abdomen(kind);
            float front = piece > 1 ? joints[piece - 2].z : 0.5f;
            float back = piece <= joints.Count ? joints[piece - 1].z : -0.5f;
            Vector3 furthest = Vector3.Max(mesh.max, -mesh.min);
            bool isInBox = Mathf.Max(furthest.x, Mathf.Max(furthest.y, furthest.z)) <= UnitBoxHalf;
            // The front may reach on into the piece before it: the collar that hides the gap.
            bool isBetween = mesh.max.z >= front - JointSlack && Mathf.Abs(mesh.min.z - back) <= JointSlack;
            return isInBox && isBetween ? null : $"spans {mesh.min:F3} to {mesh.max:F3}, but its joints are at z {front:F3} and {back:F3} of a unit box";
        }

        private static bool IsClose(Vector3 a, Vector3 b) =>
            Mathf.Abs(a.x - b.x) <= JointSlack && Mathf.Abs(a.y - b.y) <= JointSlack && Mathf.Abs(a.z - b.z) <= JointSlack;

        private static LegJoints[] Pairs(Vector3 midHip, Vector3 midKnee, Vector3 midFoot, Vector3 hindHip, Vector3 hindKnee, Vector3 hindFoot) =>
            new[]
            {
                new LegJoints(midHip, midKnee, midFoot), new LegJoints(Mirror(midHip), Mirror(midKnee), Mirror(midFoot)),
                new LegJoints(hindHip, hindKnee, hindFoot), new LegJoints(Mirror(hindHip), Mirror(hindKnee), Mirror(hindFoot)),
            };

        private static Vector3 Mirror(Vector3 left) => new Vector3(-left.x, left.y, left.z);
    }
}
