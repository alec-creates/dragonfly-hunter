using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The better pond at the far end of the marsh. Fly into its zone and hold Interact to lay eggs,
    /// which completes the generation. Needs a trigger collider covering the pond.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class GoalPond : MonoBehaviour
    {
        [SerializeField] private float layEggsSeconds = 2f;

        public bool PlayerInside { get; private set; }
        public float Progress { get; private set; }
        public bool EggsLaid { get; private set; }

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<DragonflyController>() != null) PlayerInside = true;
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<DragonflyController>() != null) PlayerInside = false;
        }

        private void Update()
        {
            if (EggsLaid) return;
            bool dead = RunState.Instance != null && RunState.Instance.IsDead;

            if (PlayerInside && !dead && CommonInput.InteractHeld)
            {
                Progress += Time.deltaTime / layEggsSeconds;
                if (Progress >= 1f)
                {
                    Progress = 1f;
                    EggsLaid = true;
                    GameSession.Instance.CompleteGeneration();
                }
            }
            else
            {
                // Letting go drains progress quickly, so you have to commit to it.
                Progress = Mathf.Max(0f, Progress - Time.deltaTime * 2f / layEggsSeconds);
            }
        }
    }
}
