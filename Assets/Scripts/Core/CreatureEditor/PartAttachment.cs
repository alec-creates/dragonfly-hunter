using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One freely placed part on a creature body, referencing a <see cref="PartCatalog"/> part by id. It sits on the
    /// lofted surface at <see cref="SpineT"/> (0 tail tip, 1 head tip) and <see cref="AngleDeg"/> round the cross-section
    /// (0 on top, 90 on the right, 180 underneath, 270 on the left), so it follows the body as pegs move or resize.
    /// <see cref="Mirrored"/> places a left/right pair; otherwise it is one part. There is no cap per slot. Each
    /// attachment carries its own colour, so every wing, eye or leg can be painted separately.
    /// </summary>
    [Serializable]
    public class PartAttachment
    {
        public const float MinSurfaceOffset = -0.25f;
        public const float MaxSurfaceOffset = 0.5f;
        public const float MinScale = 0.1f;
        public const float MaxScale = 4f;
        /// <summary>A mirrored part this close (degrees) to the top or bottom midline is placed once, not twice.</summary>
        public const float MidlineToleranceDeg = 0.5f;
        /// <summary>The clean pale tint a newly placed part starts with.</summary>
        public static readonly Color32 StarterColor = new Color32(232, 226, 210, 255);

        [SerializeField] private string partId = "";
        [SerializeField] private float spineT = 0.5f;
        [SerializeField] private float angleDeg;
        [SerializeField] private float surfaceOffset;
        [SerializeField] private Vector3 localEuler;
        [SerializeField] private float scale = 1f;
        [SerializeField] private bool mirrored;
        [SerializeField] private bool useCustomColor;
        [SerializeField] private Color32 color = StarterColor;

        public PartAttachment()
        {
        }

        public PartAttachment(string partId, float spineT, float angleDeg, bool mirrored, float surfaceOffset = 0f, Vector3 localEuler = default, float scale = 1f)
        {
            PartId = partId;
            SpineT = spineT;
            AngleDeg = angleDeg;
            Mirrored = mirrored;
            SurfaceOffset = surfaceOffset;
            LocalEuler = localEuler;
            Scale = scale;
        }

        public string PartId { get => partId; set => partId = value ?? ""; }

        public float SpineT { get => spineT; set => spineT = Mathf.Clamp01(Finite(value, 0.5f)); }

        /// <summary>Angle round the body, kept in [0, 360).</summary>
        public float AngleDeg { get => angleDeg; set => angleDeg = WrapAngle(Finite(value, 0f)); }

        /// <summary>How far the part stands off the surface along its normal (negative sinks it in).</summary>
        public float SurfaceOffset { get => surfaceOffset; set => surfaceOffset = Mathf.Clamp(Finite(value, 0f), MinSurfaceOffset, MaxSurfaceOffset); }

        /// <summary>Extra rotation on top of the surface frame, each axis kept in (-180, 180].</summary>
        public Vector3 LocalEuler
        {
            get => localEuler;
            set => localEuler = new Vector3(SignedAngle(value.x), SignedAngle(value.y), SignedAngle(value.z));
        }

        public float Scale { get => scale; set => scale = Mathf.Clamp(Finite(value, 1f), MinScale, MaxScale); }

        public bool Mirrored { get => mirrored; set => mirrored = value; }

        /// <summary>True when <see cref="Color"/> paints this part; false leaves it to the part's own look.</summary>
        public bool UseCustomColor { get => useCustomColor; set => useCustomColor = value; }

        /// <summary>This part's colour; always opaque. A mirrored pair shares it.</summary>
        public Color32 Color { get => color; set => color = Opaque(value); }

        /// <summary>Paints this part <paramref name="newColor"/> and turns the override on.</summary>
        public void Paint(Color32 newColor)
        {
            Color = newColor;
            useCustomColor = true;
        }

        /// <summary>Drops the override and goes back to the starter tint.</summary>
        public void ClearColor()
        {
            color = StarterColor;
            useCustomColor = false;
        }

        /// <summary>True when a mirrored copy would land on this part (it sits on the top or bottom midline).</summary>
        public bool IsOnMidline
        {
            get
            {
                float fromTop = Mathf.Abs(Mathf.DeltaAngle(angleDeg, 0f));
                float fromBottom = Mathf.Abs(Mathf.DeltaAngle(angleDeg, 180f));
                return fromTop <= MidlineToleranceDeg || fromBottom <= MidlineToleranceDeg;
            }
        }

        /// <summary>How many parts this attachment puts on the body: 2 for a mirrored pair, else 1.</summary>
        public int PlacementCount => mirrored && !IsOnMidline ? 2 : 1;

        /// <summary>Re-applies every clamp; used after loading values that skipped the property setters.</summary>
        public void Sanitize()
        {
            PartId = partId;
            SpineT = spineT;
            AngleDeg = angleDeg;
            SurfaceOffset = surfaceOffset;
            LocalEuler = localEuler;
            Scale = scale;
            // A file written before colours existed reads the colour as transparent black: give it the starter tint.
            if (color.a == 0) ClearColor();
            else color = Opaque(color);
        }

        public PartAttachment Clone()
        {
            return new PartAttachment(partId, spineT, angleDeg, mirrored, surfaceOffset, localEuler, scale) { color = color, useCustomColor = useCustomColor };
        }

        private static Color32 Opaque(Color32 c) => new Color32(c.r, c.g, c.b, 255);

        private static float Finite(float value, float fallback) => float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;

        private static float WrapAngle(float value)
        {
            float wrapped = Mathf.Repeat(value, 360f);
            return wrapped >= 360f ? 0f : wrapped;
        }

        private static float SignedAngle(float value) => Mathf.DeltaAngle(0f, Finite(value, 0f));
    }
}
