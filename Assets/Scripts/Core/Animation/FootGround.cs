using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The ground under each foot of a walking bug. It is kept as a height in the world, so a planted foot stays where it
    /// stands while the body climbs or sinks past it. One foot is looked at per frame and only when its spot has moved, so a
    /// near bug costs at most one ray a frame, but for the first look at every foot. A foot with no ground in range stays on
    /// the flat plane under the body instead of reaching for the bottom. Looks only.
    /// </summary>
    public sealed class FootGround
    {
        /// <summary>How far above and below the plane a foot right under the body looks, times the body's size.</summary>
        private const float BaseRange = 0.1f;
        // The tangent of 40 degrees: a foot further out has further to go on the same slope.
        private const float RangePerMetre = 0.84f;
        private const float SameSpot = 0.02f;
        // The body moved this far up or down over the same spot: other ground may be in range now.
        private const float SameHeight = 0.1f;
        private const float MinUpNormal = 0.5f;
        private const float Sharpness = 18f;
        /// <summary>Further than any pounce goes in one step.</summary>
        private const float TeleportDistance = 3f;

        private struct Foot
        {
            /// <summary>Not looked at since the body appeared here: the next look counts at once.</summary>
            public bool IsNew;
            public bool Looked;
            public bool HasGround;
            public Vector3 Spot;
            // Heights in the world.
            public float Target;
            public float Height;
            public Vector3 TargetNormal;
            public Vector3 Normal;
        }

        private static readonly RaycastHit[] hits = new RaycastHit[8];

        private readonly Transform self;
        private readonly Foot[] feet;
        private Vector3 root;
        private bool started;
        private int turn;

        public FootGround(Transform self, int count)
        {
            this.self = self;
            feet = new Foot[count];
        }

        /// <summary>How far the ground under a foot is above the body's root.</summary>
        public float Height(int foot) => feet[foot].Height - root.y;
        public Vector3 Normal(int foot) => feet[foot].Normal;

        /// <summary>Starts a frame with the body's root at <paramref name="position"/>. Without <paramref name="look"/> the feet go back to the plane.</summary>
        public void Step(bool look, Vector3 position, float deltaTime)
        {
            if (!started || (position - root).sqrMagnitude > TeleportDistance * TeleportDistance)
            {
                started = true;
                root = position;
                for (int i = 0; i < feet.Length; i++)
                    feet[i] = new Foot { IsNew = true, Height = root.y, Normal = Vector3.up, TargetNormal = Vector3.up };
            }
            float climbed = position.y - root.y;
            root = position;
            turn = look ? (Mathf.Max(turn, 0) + 1) % feet.Length : -1;

            float ease = 1f - Mathf.Exp(-Sharpness * deltaTime);
            for (int i = 0; i < feet.Length; i++)
            {
                ref Foot foot = ref feet[i];
                if (!look) Forget(ref foot);
                if (!foot.HasGround)
                {
                    // The plane goes with the body.
                    foot.Height += climbed;
                    foot.Target = root.y;
                }
                foot.Height = Mathf.Lerp(foot.Height, foot.Target, ease);
                foot.Normal = Vector3.Slerp(foot.Normal, foot.TargetNormal, ease);
            }
        }

        /// <summary>Looks under <paramref name="spot"/>, a world position level with the root, if it is this foot's turn.</summary>
        public void Look(int index, Vector3 spot, float size)
        {
            ref Foot foot = ref feet[index];
            if (turn < 0 || (index != turn && !foot.IsNew)) return;
            Vector3 moved = spot - foot.Spot;
            if (foot.Looked && moved.x * moved.x + moved.z * moved.z < SameSpot * SameSpot && Mathf.Abs(moved.y) < SameHeight) return;
            Forget(ref foot);
            foot.Looked = true;
            foot.Spot = spot;
            foot.Target = root.y;

            float range = BaseRange * size + new Vector2(spot.x - root.x, spot.z - root.z).magnitude * RangePerMetre;
            int count = Physics.RaycastNonAlloc(spot + Vector3.up * range, Vector3.down, hits, range * 2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                // Anything with a rigidbody is another bug, not ground.
                if (hit.distance >= nearest || hit.normal.y < MinUpNormal || hit.collider.attachedRigidbody != null
                    || hit.collider is CharacterController || hit.transform.IsChildOf(self)) continue;
                nearest = hit.distance;
                foot.HasGround = true;
                foot.Target = hit.point.y;
                foot.TargetNormal = hit.normal;
            }
            if (!foot.IsNew) return;
            foot.IsNew = false;
            foot.Height = foot.Target;
            foot.Normal = foot.TargetNormal;
        }

        private static void Forget(ref Foot foot)
        {
            foot.Looked = false;
            foot.HasGround = false;
            foot.TargetNormal = Vector3.up;
        }
    }
}
