using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The playable mantis's camera, in body lengths so it fits any mantis size: close, a little above and swung round
    /// to a three-quarter rear angle (so the mantis reads as a shape, not a stick seen end-on), looking past the head and
    /// forelegs, lower and slower than the dragonfly's chase camera. Read from
    /// <see cref="MantisSettings"/>; the camera maths is in <see cref="ChaseRig"/>.
    /// </summary>
    public readonly struct MantisCameraTuning
    {
        public static readonly MantisCameraTuning Default = new MantisCameraTuning(
            distanceBodyLengths: 1.7f, heightBodyLengths: 0.6f, lookAheadBodyLengths: 2.2f, aimLiftBodyLengths: 0.3f,
            positionSmoothTime: 0.09f, turnSharpness: 11f, fieldOfView: 52f, collisionRadius: 0.1f, minDistance: 0.3f,
            groundClearance: 0.12f, fallbackBodyLength: 0.9f, orbitDegrees: 34f);

        public MantisCameraTuning(float distanceBodyLengths, float heightBodyLengths, float lookAheadBodyLengths, float aimLiftBodyLengths,
                                  float positionSmoothTime, float turnSharpness, float fieldOfView, float collisionRadius, float minDistance,
                                  float groundClearance, float fallbackBodyLength, float orbitDegrees = 0f)
        {
            DistanceBodyLengths = Mathf.Max(0.5f, distanceBodyLengths);
            HeightBodyLengths = Mathf.Max(0f, heightBodyLengths);
            LookAheadBodyLengths = Mathf.Max(0.5f, lookAheadBodyLengths);
            AimLiftBodyLengths = Mathf.Max(0f, aimLiftBodyLengths);
            PositionSmoothTime = Mathf.Max(0.01f, positionSmoothTime);
            TurnSharpness = Mathf.Max(0.1f, turnSharpness);
            FieldOfView = Mathf.Clamp(fieldOfView, 30f, 100f);
            CollisionRadius = Mathf.Max(0f, collisionRadius);
            MinDistance = Mathf.Max(0.05f, minDistance);
            GroundClearance = Mathf.Max(0f, groundClearance);
            FallbackBodyLength = Mathf.Max(0.1f, fallbackBodyLength);
            OrbitDegrees = Mathf.Clamp(orbitDegrees, -80f, 80f);
        }

        /// <summary>How far from the mantis the camera sits, in body lengths (1.5 to 3).</summary>
        public float DistanceBodyLengths { get; }
        /// <summary>How far above the mantis's root the camera sits, in body lengths.</summary>
        public float HeightBodyLengths { get; }
        /// <summary>How far ahead of the mantis the camera looks, in body lengths, so the view runs past its head.</summary>
        public float LookAheadBodyLengths { get; }
        /// <summary>The camera looks over a point this high above the root (about the head), in body lengths.</summary>
        public float AimLiftBodyLengths { get; }
        /// <summary>Seconds the camera takes to catch up (the dragonfly's is 0.06: the mantis's is slower).</summary>
        public float PositionSmoothTime { get; }
        /// <summary>How fast the view turns to follow (higher is snappier).</summary>
        public float TurnSharpness { get; }
        public float FieldOfView { get; }
        /// <summary>The camera keeps this far from anything solid between it and the mantis.</summary>
        public float CollisionRadius { get; }
        /// <summary>Never closer than this to the mantis, even when pushed in by a wall.</summary>
        public float MinDistance { get; }
        /// <summary>Never lower than this above the ground under it.</summary>
        public float GroundClearance { get; }
        /// <summary>The body length used when the mantis's own cannot be measured.</summary>
        public float FallbackBodyLength { get; }
        /// <summary>
        /// Degrees the camera swings round from straight behind (positive: to the mantis's right), for a three-quarter
        /// rear view. 0 is directly behind.
        /// </summary>
        public float OrbitDegrees { get; }

        /// <summary>The rig in metres for a mantis <paramref name="bodyLength"/> long.</summary>
        public ChaseRig Rig(float bodyLength)
        {
            float l = bodyLength > 0.01f ? bodyLength : FallbackBodyLength;
            return new ChaseRig(DistanceBodyLengths * l, HeightBodyLengths * l, LookAheadBodyLengths * l, AimLiftBodyLengths * l,
                PositionSmoothTime, TurnSharpness, FieldOfView, CollisionRadius, MinDistance, GroundClearance, OrbitDegrees);
        }
    }

    /// <summary>
    /// A close follow camera's numbers in metres and the maths that places it: behind along the look (swung round by the
    /// orbit), lifted, pulled in by anything solid, kept above the ground. Plain data, so it can be tested without a scene.
    /// </summary>
    public readonly struct ChaseRig
    {
        public ChaseRig(float distance, float height, float lookAhead, float aimLift, float smoothTime, float turnSharpness,
                        float fieldOfView, float collisionRadius, float minDistance, float groundClearance, float orbitDegrees = 0f)
        {
            Distance = distance;
            Height = height;
            LookAhead = lookAhead;
            AimLift = aimLift;
            SmoothTime = smoothTime;
            TurnSharpness = turnSharpness;
            FieldOfView = fieldOfView;
            CollisionRadius = collisionRadius;
            MinDistance = minDistance;
            GroundClearance = groundClearance;
            OrbitDegrees = orbitDegrees;
        }

        public float Distance { get; }
        public float Height { get; }
        public float LookAhead { get; }
        public float AimLift { get; }
        public float SmoothTime { get; }
        public float TurnSharpness { get; }
        public float FieldOfView { get; }
        public float CollisionRadius { get; }
        public float MinDistance { get; }
        public float GroundClearance { get; }
        /// <summary>Degrees swung round from straight behind (positive: to the target's right).</summary>
        public float OrbitDegrees { get; }

        /// <summary>The point the camera pivots round and casts from: just above the root, about the head.</summary>
        public Vector3 Pivot(Vector3 root) => root + Vector3.up * AimLift;

        /// <summary>Where the camera wants to be for a target at <paramref name="root"/> looking along <paramref name="look"/>, before collision.</summary>
        public Vector3 Desired(Vector3 root, Quaternion look) =>
            root - look * (Quaternion.Euler(0f, -OrbitDegrees, 0f) * Vector3.forward) * Distance + Vector3.up * Height;

        /// <summary>Where the camera looks: ahead of the target along its look, at head height.</summary>
        public Vector3 Aim(Vector3 root, Quaternion look) => Pivot(root) + look * Vector3.forward * LookAhead;

        /// <summary>
        /// How far from the pivot the camera may sit along its line to the desired spot, given the nearest solid hit at
        /// <paramref name="hitDistance"/> (no hit: pass a negative number). Never under <see cref="MinDistance"/>.
        /// </summary>
        public float Reach(float wanted, float hitDistance)
        {
            if (hitDistance < 0f || hitDistance >= wanted) return wanted;
            return Mathf.Max(Mathf.Min(MinDistance, wanted), hitDistance - CollisionRadius);
        }

        /// <summary>The camera's height lifted so it stays <see cref="GroundClearance"/> above <paramref name="ground"/>.</summary>
        public float AboveGround(float y, float ground) => Mathf.Max(y, ground + GroundClearance);

        /// <summary>
        /// How wide the reeds part along the line from a camera <paramref name="cameraDistance"/> from the pivot to the
        /// pivot (WindFoliage _DH_ReedPart): x the radius at the camera, y at the mantis, in metres; zero is off. Blades in
        /// that corridor bend smoothly aside, so they never wall off the mantis, while those round it stay.
        /// </summary>
        public Vector2 ReedPart(float cameraDistance)
        {
            float d = Mathf.Max(0f, cameraDistance);
            return d < 0.05f ? Vector2.zero : new Vector2(Mathf.Max(0.35f, d * 0.5f), d * 0.12f);
        }
    }
}
