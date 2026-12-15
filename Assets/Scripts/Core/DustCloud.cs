using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One moth Dust Burst: a still sphere of scale dust that hangs where it was released for a short time. Bugs
    /// inside it other than the moth that released it (and its own family) get dusted. Plain C#: the deciding machine
    /// (offline, or the host) keeps the clouds and scans who is inside; every machine only draws them.
    /// </summary>
    public sealed class DustCloud
    {
        public DustCloud(Vector3 centre, float radius, float lifetime, int ownerId, int ownerLineage)
        {
            if (!(radius > 0f) || float.IsInfinity(radius))
                throw new ArgumentOutOfRangeException(nameof(radius), "A dust cloud needs a positive radius.");
            if (!(lifetime > 0f) || float.IsInfinity(lifetime))
                throw new ArgumentOutOfRangeException(nameof(lifetime), "A dust cloud needs a positive lifetime.");
            Centre = centre;
            Radius = radius;
            Lifetime = lifetime;
            OwnerId = ownerId;
            OwnerLineage = ownerLineage;
        }

        public Vector3 Centre { get; }
        public float Radius { get; }
        public float Lifetime { get; }
        public float Age { get; private set; }
        /// <summary>The combat id of the bug that released it: never dusted by its own cloud.</summary>
        public int OwnerId { get; }
        /// <summary>The releasing bug's family. 0 is no family (NPCs, the Arena), so it shields nobody.</summary>
        public int OwnerLineage { get; }
        public bool IsActive => Age < Lifetime;

        public void Tick(float deltaTime)
        {
            if (deltaTime > 0f && !float.IsInfinity(deltaTime)) Age += deltaTime;
        }

        /// <summary>True while the cloud hangs and <paramref name="position"/> is inside it.</summary>
        public bool Contains(Vector3 position) => IsActive && (position - Centre).sqrMagnitude <= Radius * Radius;

        /// <summary>True if a bug with this id and family is dusted when inside: not the moth itself, nor its family.</summary>
        public bool Affects(int bugId, int lineageId) =>
            bugId != OwnerId && !(OwnerLineage > 0 && lineageId == OwnerLineage);
    }
}
