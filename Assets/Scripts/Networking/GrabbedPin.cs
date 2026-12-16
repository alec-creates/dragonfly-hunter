using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Holds a grabbed bug in a mantis's forelegs without touching its own movement code: it runs after every controller
    /// and puts the body back on the hold point each physics step and each frame. A player's pin runs on its owner (who
    /// moves it); an NPC's runs on the host. Added at runtime, so no prefab needs it.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class GrabbedPin : MonoBehaviour
    {
        private Rigidbody body;
        private Vector3 point;

        public bool IsHolding { get; private set; }

        /// <summary>The pin on <paramref name="bug"/>, added the first time it is needed.</summary>
        public static GrabbedPin On(GameObject bug)
        {
            if (!bug.TryGetComponent(out GrabbedPin pin)) pin = bug.AddComponent<GrabbedPin>();
            return pin;
        }

        private void Awake() => body = GetComponent<Rigidbody>();

        public void Hold(Vector3 at)
        {
            point = at;
            IsHolding = true;
        }

        public void Release() => IsHolding = false;

        private void FixedUpdate()
        {
            if (!IsHolding || body == null) return;
            body.position = point;
            if (!body.isKinematic) body.linearVelocity = Vector3.zero;
        }

        private void LateUpdate()
        {
            if (!IsHolding) return;
            transform.position = point;
            if (body != null) body.position = point;
        }
    }
}
