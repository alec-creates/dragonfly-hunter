using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One concrete part on a body, expanded from a <see cref="PartAttachment"/>: a mirrored attachment gives two of
    /// these, the copy with its angle and rotation reflected across the body's left/right plane.
    /// </summary>
    public readonly struct PartPlacement
    {
        public readonly string PartId;
        public readonly float SpineT;
        public readonly float AngleDeg;
        public readonly float SurfaceOffset;
        public readonly Vector3 LocalEuler;
        public readonly float Scale;
        /// <summary>True for the reflected half of a mirrored pair; a renderer flips the part's X scale for it.</summary>
        public readonly bool IsMirrorCopy;
        /// <summary>Index of the attachment in <see cref="CreatureBlueprint.Attachments"/> this came from.</summary>
        public readonly int SourceIndex;
        /// <summary>True when <see cref="Color"/> should paint the part.</summary>
        public readonly bool UseCustomColor;
        public readonly Color32 Color;

        public PartPlacement(string partId, float spineT, float angleDeg, float surfaceOffset, Vector3 localEuler, float scale, bool isMirrorCopy, int sourceIndex,
            bool useCustomColor = false, Color32 color = default)
        {
            PartId = partId;
            SpineT = spineT;
            AngleDeg = angleDeg;
            SurfaceOffset = surfaceOffset;
            LocalEuler = localEuler;
            Scale = scale;
            IsMirrorCopy = isMirrorCopy;
            SourceIndex = sourceIndex;
            UseCustomColor = useCustomColor;
            Color = color;
        }
    }
}
