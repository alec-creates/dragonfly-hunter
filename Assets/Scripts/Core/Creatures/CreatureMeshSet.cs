using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The style B creature meshes (Resources/CreatureMeshes), modelled in Blender and imported from
    /// Assets/Models/Creatures. Each entry names a piece of a bug's "Model" and the mesh it wears. Most meshes are made in
    /// the unit space of the primitive they replace (capsule, sphere or cube), so the body keeps its transforms, colliders
    /// and part sockets; a model-space mesh (legs) is fitted to its piece's transform when applied. The same names cover
    /// the pieces <c>SpeciesLook</c> adds (Abdomen, Foreleg, Forearm). Data only.
    /// </summary>
    [CreateAssetMenu(fileName = "CreatureMeshes", menuName = "Dragonfly Hunter/Creature Mesh Set")]
    public sealed class CreatureMeshSet : ScriptableObject
    {
        public const string ResourcePath = "CreatureMeshes";

        /// <summary>One piece of a creature's model.</summary>
        [Serializable]
        public struct Part
        {
            [Tooltip("Child of Model to dress, or a path such as WingPivotL/Wing. Alternatives are separated by |. " +
                     "Every direct child with a plain name is dressed (the builder's two Antenna pieces).")]
            public string path;
            public Mesh mesh;
            [Tooltip("Made in the model's own space (metres before the model's scale), not the primitive's unit space.")]
            public bool modelSpace;
            [Tooltip("Add the piece under Model when the body has none (the dragonfly's walking legs).")]
            public bool addIfMissing;
            [Tooltip("Only for added pieces: the piece whose material it borrows, such as Head.")]
            public string materialFrom;
            [Tooltip("Also the mesh of the piece of this name that SpeciesLook adds.")]
            public string partPiece;
        }

        [SerializeField] private Part[] dragonfly = new Part[0];
        [SerializeField] private Part[] mantis = new Part[0];
        [Header("Optional: the same legs and abdomen cut at their joints (CreatureJoints)")]
        [SerializeField] private Part[] dragonflySplit = new Part[0];
        [SerializeField] private Part[] mantisSplit = new Part[0];

        public Part[] For(CreatureKind kind) => kind == CreatureKind.Dragonfly ? dragonfly : kind == CreatureKind.Mantis ? mantis : new Part[0];

        public void Set(Part[] dragonflyParts, Part[] mantisParts, Part[] dragonflySplitParts = null, Part[] mantisSplitParts = null)
        {
            dragonfly = dragonflyParts ?? new Part[0];
            mantis = mantisParts ?? new Part[0];
            dragonflySplit = dragonflySplitParts ?? new Part[0];
            mantisSplit = mantisSplitParts ?? new Part[0];
        }

        /// <summary>The mesh of a piece cut at the joints, such as LegMidLUpper or Abdomen2, or null.</summary>
        public Mesh SplitMesh(CreatureKind kind, string pieceName)
        {
            Part[] parts = kind == CreatureKind.Dragonfly ? dragonflySplit : kind == CreatureKind.Mantis ? mantisSplit : null;
            if (parts == null) return null;
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].path == pieceName) return parts[i].mesh;
            return null;
        }

        /// <summary>True when every walking leg has both its pieces: a body never gets only some.</summary>
        public bool HasSplitLegs(CreatureKind kind)
        {
            for (int i = 0; i < CreatureJoints.LegCount; i++)
                if (SplitMesh(kind, CreatureJoints.LegName(i) + CreatureJoints.UpperSuffix) == null
                    || SplitMesh(kind, CreatureJoints.LegName(i) + CreatureJoints.LowerSuffix) == null) return false;
            return true;
        }

        /// <summary>True when the abdomen has every one of its pieces.</summary>
        public bool HasSplitAbdomen(CreatureKind kind)
        {
            int joints = CreatureJoints.Abdomen(kind).Count;
            if (joints == 0) return false;
            for (int i = 1; i <= joints + 1; i++)
                if (SplitMesh(kind, CreatureJoints.AbdomenPrefix + i) == null) return false;
            return true;
        }

        /// <summary>The first thing wrong with a creature's split pieces (missing, unreadable, or not where its joints are), or null.</summary>
        public string SplitProblem(CreatureKind kind)
        {
            for (int i = 0; i < CreatureJoints.LegCount * 2; i++)
            {
                bool isUpper = i % 2 == 0;
                string piece = CreatureJoints.LegName(i / 2) + (isUpper ? CreatureJoints.UpperSuffix : CreatureJoints.LowerSuffix);
                Mesh mesh = SplitMesh(kind, piece);
                string problem = MeshProblem(mesh) ?? CreatureJoints.LegProblem(kind, i / 2, isUpper, mesh.bounds);
                if (problem != null) return $"{kind} {piece} {problem}";
            }
            for (int i = 1; i <= CreatureJoints.Abdomen(kind).Count + 1; i++)
            {
                Mesh mesh = SplitMesh(kind, CreatureJoints.AbdomenPrefix + i);
                string problem = MeshProblem(mesh) ?? CreatureJoints.AbdomenProblem(kind, i, mesh.bounds);
                if (problem != null) return $"{kind} {CreatureJoints.AbdomenPrefix}{i} {problem}";
            }
            return null;
        }

        private static string MeshProblem(Mesh mesh) => mesh == null ? "is missing" : mesh.isReadable ? null : "is not readable";

        /// <summary>The mesh an added piece called <paramref name="pieceName"/> wears on <paramref name="kind"/>, or null.</summary>
        public Mesh PieceMesh(CreatureKind kind, string pieceName)
        {
            Part[] parts = For(kind);
            for (int i = 0; i < parts.Length; i++)
                if (!string.IsNullOrEmpty(parts[i].partPiece) && parts[i].partPiece == pieceName) return parts[i].mesh;
            return null;
        }

        public static CreatureMeshSet Load() => Resources.Load<CreatureMeshSet>(ResourcePath);
    }
}
