using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Fast, erratic flight: crosses the fly's area leaning to one side then the other, changing course only when it
    /// snaps (<see cref="SnapFlight"/>), and turns tail on the next snap when the dragonfly is near. Writes its velocity to
    /// <see cref="FlyPrey"/> so the lead marker can predict it. Needs FlyPrey with Use Custom Movement ticked.
    /// </summary>
    [RequireComponent(typeof(FlyPrey))]
    public class ZigZagFlightMotion : MonoBehaviour
    {
        [SerializeField] private float speed = 8f;
        [SerializeField] private float zigSpeed = 5f;
        [SerializeField] private float panicRadius = 6f;

        private FlyPrey fly;
        private SnapFlight flight;

        private void Awake()
        {
            fly = GetComponent<FlyPrey>();
            RigAnimator.Ensure<FlyBuzz>(gameObject, transform);
            flight = new SnapFlight(speed, zigSpeed, new SeededNpcRandom(Random.Range(int.MinValue, int.MaxValue)));
        }

        private void Update()
        {
            // On a client the host moves this fly; FlyPrey tracks its velocity from that motion.
            if (fly.IsRemoteCopy) return;

            if (GameSession.GameplayPaused && !NetSession.IsActive)
            {
                fly.SetExternalVelocity(Vector3.zero);
                return;
            }

            float dt = Time.deltaTime;
            Vector3 p = transform.position;

            bool hunted = fly.TryFindHunter(panicRadius, out Vector3 hunter);
            Vector3 velocity = flight.Tick(dt, p, fly.AreaCentre, fly.AreaHalfSize, hunted, hunter);
            fly.SetExternalVelocity(velocity);
            transform.position = p + velocity * dt;
            transform.rotation = Quaternion.LookRotation(velocity);
        }
    }
}
