using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The frame every small body animator shares: measure how the bug moves, skip it when it is too far off to matter,
    /// start from rest and pose. Being driven by measured motion alone, it runs the same on the host, on clients and
    /// offline. It moves only the loose pieces under a root, never the root, so colliders and gameplay stay where they are.
    /// </summary>
    public abstract class RigAnimator : MonoBehaviour
    {
        private readonly AnimationLod lod = new AnimationLod();

        protected CreatureRig Rig { get; private set; }
        protected BodyMotion Motion { get; } = new BodyMotion();
        /// <summary>Close enough for the fine detail.</summary>
        protected bool IsNear => lod.IsNear;

        /// <summary>Animates the direct children of <paramref name="pieces"/>, which must be at rest now, by how <paramref name="body"/> moves. Does nothing the second time.</summary>
        public static T Ensure<T>(GameObject body, Transform pieces) where T : RigAnimator
        {
            if (body == null || pieces == null) return null;
            if (body.TryGetComponent(out T found)) return found;
            T made = body.AddComponent<T>();
            made.Rig = new CreatureRig(pieces);
            made.FindPieces();
            return made;
        }

        /// <summary>Puts every piece back as it was built, until the next frame poses it again.</summary>
        public virtual void Rest() => Rig?.Rest();

        /// <summary>Looks up the pieces to pose. Called again when pieces come or go.</summary>
        protected abstract void FindPieces();

        /// <summary>Poses the rig, which starts at rest.</summary>
        protected abstract void Pose(float deltaTime);

        private void OnEnable() => Motion.Restart();

        private void OnDisable() => Rest();

        private void LateUpdate()
        {
            if (Rig == null) return;
            // Every frame, even when the pose is skipped: a gap in the samples would read as a jump.
            Motion.Sample(transform.position, transform.eulerAngles.y, Time.deltaTime);
            if (!lod.Tick(transform.position, Time.deltaTime, out float step)) return;
            if (Rig.Refresh()) FindPieces();
            Rig.Begin();
            Pose(step);
            Rig.Commit();
        }
    }
}
