using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The moth's host plant. Reaching it is a milestone; once the moth has its nectar, holding Interact
    /// (E or Y) here lays the eggs and ends the generation, like the dragonfly's better pond.
    /// </summary>
    public class HostPlant : MonoBehaviour
    {
        [SerializeField] private MothLife life;
        [SerializeField] private float radius = 3f;
        [SerializeField] private float holdSeconds = 1.2f;

        private float held;

        /// <summary>True while the local moth is at the plant.</summary>
        public bool MothHere { get; private set; }
        public float LayProgress => holdSeconds > 0f ? Mathf.Clamp01(held / holdSeconds) : 1f;

        private void Update()
        {
            Transform moth = life != null ? life.LocalMoth : null;
            MothHere = moth != null && (moth.position - transform.position).sqrMagnitude <= radius * radius;
            if (!MothHere || GameSession.GameplayPaused)
            {
                held = 0f;
                return;
            }

            life.ReachHostPlant();
            if (!life.Tracker.ReadyToLayEggs || !CommonInput.InteractHeld)
            {
                held = 0f;
                return;
            }
            held += Time.deltaTime;
            if (held >= holdSeconds && life.TryLayEggs()) held = 0f;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
