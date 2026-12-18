using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One skeleton peg of a creature body: where the spine passes (body space, +Z forward, +Y up) and how wide the body
    /// is there. Pegs are only changed through <see cref="BodySpine"/>, which keeps every value inside its fair limits.
    /// Pegs have no twist: older files that stored a "twistDeg" load with it ignored (zero).
    /// </summary>
    [Serializable]
    public class BodyPeg
    {
        [SerializeField] private Vector3 position;
        [SerializeField] private float radiusX = 0.05f;
        [SerializeField] private float radiusY = 0.05f;

        public BodyPeg()
        {
        }

        public BodyPeg(Vector3 position, float radiusX, float radiusY)
        {
            this.position = position;
            this.radiusX = radiusX;
            this.radiusY = radiusY;
        }

        /// <summary>Where the spine passes through this peg, in body space.</summary>
        public Vector3 Position { get => position; internal set => position = value; }

        /// <summary>Half the body's width here (along the cross-section's right axis).</summary>
        public float RadiusX { get => radiusX; internal set => radiusX = value; }

        /// <summary>Half the body's height here (along the cross-section's up axis).</summary>
        public float RadiusY { get => radiusY; internal set => radiusY = value; }

        public BodyPeg Clone() => new BodyPeg(position, radiusX, radiusY);
    }
}
