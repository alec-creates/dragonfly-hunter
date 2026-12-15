using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// How one part's placeholder look is drawn by <see cref="PartLooks"/>: a colour, an optional accent and glow, and a few
    /// shape numbers whose meaning depends on the slot (see <see cref="PartLookStyles"/>). Plain data, made in code like the
    /// part catalog, so a look can be tuned next to its siblings.
    /// </summary>
    public readonly struct PartLookStyle
    {
        public readonly Color Color;
        public readonly Color Accent;
        /// <summary>Emission strength of <see cref="Color"/>. 0 for a plain surface.</summary>
        public readonly float Glow;
        /// <summary>0 for a matte surface, up to 1 for polished metal.</summary>
        public readonly float Metal;
        public readonly float Length;
        public readonly float Width;
        /// <summary>Degrees: wing sweep, leg reach, or eye tilt.</summary>
        public readonly float Angle;
        public readonly PartLookShape Shape;

        public PartLookStyle(PartLookShape shape, Color color, Color accent, float length = 1f, float width = 1f, float angle = 0f,
                             float glow = 0f, float metal = 0f)
        {
            Shape = shape;
            Color = color;
            Accent = accent;
            Length = length;
            Width = width;
            Angle = angle;
            Glow = glow;
            Metal = metal;
        }
    }
}
