using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>One piece of the placeholder mantis: a primitive (or an empty pivot) under a named parent.</summary>
    public readonly struct MantisShapePart
    {
        public readonly string Name;
        /// <summary>The part this hangs under, or null for the model root.</summary>
        public readonly string Parent;
        public readonly MantisShapeKind Kind;
        public readonly MantisShapeRole Role;
        public readonly Vector3 LocalPosition;
        public readonly Vector3 LocalEuler;
        public readonly Vector3 LocalScale;

        public MantisShapePart(string name, string parent, MantisShapeKind kind, MantisShapeRole role,
            Vector3 localPosition, Vector3 localEuler, Vector3 localScale)
        {
            Name = name;
            Parent = parent;
            Kind = kind;
            Role = role;
            LocalPosition = localPosition;
            LocalEuler = localEuler;
            LocalScale = localScale;
        }
    }
}
