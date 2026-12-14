using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Credits the moth's "evaded a predator" milestone: a bug that can eat a moth (an NPC or player dragonfly)
    /// came within <see cref="closeRadius"/> of the local adult moth, and the moth then got clear past
    /// <see cref="clearRadius"/> while still alive. The host and offline machines read <see cref="MarshBugs"/>;
    /// a joined client, which keeps no such list, reads the spawned network objects instead.
    /// </summary>
    public class MothEscapeWatcher : MonoBehaviour
    {
        [SerializeField] private MothLife life;
        [SerializeField] private float closeRadius = 3.5f;
        [SerializeField] private float clearRadius = 10f;
        [SerializeField] private float checkInterval = 0.2f;

        private float nextCheck;
        private bool pursued;

        private void Update()
        {
            if (life == null || Time.time < nextCheck) return;
            nextCheck = Time.time + checkInterval;

            Transform moth = life.LocalMoth;
            RunState run = RunState.Instance;
            if (moth == null || run == null || run.IsDead || GameSession.GameplayPaused)
            {
                pursued = false;
                return;
            }

            float nearest = NearestThreat(moth.position);
            if (nearest <= closeRadius) pursued = true;
            else if (pursued && nearest >= clearRadius)
            {
                pursued = false;
                life.EvadePredator();
            }
        }

        private static float NearestThreat(Vector3 from)
        {
            float best = float.MaxValue;
            NetworkManager manager = NetworkManager.Singleton;
            if (NetSession.IsActive && manager != null && !manager.IsServer && manager.SpawnManager != null)
            {
                foreach (NetworkObject spawned in manager.SpawnManager.SpawnedObjectsList)
                {
                    if (spawned != null && spawned.TryGetComponent(out IMarshBug bug)) best = Closer(bug, from, best);
                }
                return Mathf.Sqrt(best);
            }

            var bugs = MarshBugs.All;
            for (int i = 0; i < bugs.Count; i++) best = Closer(bugs[i], from, best);
            return Mathf.Sqrt(best);
        }

        private static float Closer(IMarshBug bug, Vector3 from, float best)
        {
            if (bug == null || bug.Body == null || !FoodChain.IsThreat(SpeciesId.Moth, bug.Species)) return best;
            if (bug.IsPlayerControlled && !bug.IsHuntable) return best; // a dead or paused player hunts no one
            float d = (bug.Body.position - from).sqrMagnitude;
            return d < best ? d : best;
        }
    }
}
