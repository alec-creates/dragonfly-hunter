using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The style B creature meshes (Resources/CreatureMeshes), modelled in Blender and imported from
    /// Assets/Models/Creatures. Each entry names a piece of a bug's "Model" and the mesh it wears. Most meshes are made in
    /// the unit space of the primitive they replace (capsule, sphere or cube), so the body keeps its transforms, colliders
    /// and part sockets; a model-space mesh (legs) is fitted to its piece's transform when applied. The same names cover
    /// the worn part pieces <c>PartLooks</c> builds (Abdomen, Foreleg, Forearm). Data only.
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
            [Tooltip("Also the mesh of a worn part piece of this name, built by PartLooks.")]
            public string partPiece;
        }

        [SerializeField] private Part[] dragonfly = new Part[0];
        [SerializeField] private Part[] mantis = new Part[0];

        public Part[] For(CreatureKind kind) => kind == CreatureKind.Dragonfly ? dragonfly : kind == CreatureKind.Mantis ? mantis : new Part[0];

        public void Set(Part[] dragonflyParts, Part[] mantisParts)
        {
            dragonfly = dragonflyParts ?? new Part[0];
            mantis = mantisParts ?? new Part[0];
        }

        /// <summary>The mesh a worn part piece called <paramref name="pieceName"/> wears on <paramref name="kind"/>, or null.</summary>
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
