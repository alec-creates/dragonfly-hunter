using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The dragonfly's feet: looks for something to settle on while it hangs still, and once <see cref="PerchRules"/>
    /// says it is down, holds it just over that spot. The surfaces never move, so the spot is remembered and the search
    /// stops until the next take-off.
    /// </summary>
    public sealed class DragonflyPerch
    {
        private const float ProbeLift = 0.2f;
        /// <summary>How far above the perch the body is held.</summary>
        public const float Clearance = 0.3f;
        private const float SettleSpeed = 2.5f;
        // Pond water, and so every lily pad, lies a metre or two under the flight floor. The player cannot fly down to it,
        // so hanging within FloorSlack of the floor counts as low over anything up to FloorDrop below it.
        private const float FloorSlack = 0.6f;
        private const float FloorDrop = 2.2f;
        private const float SettleSharpness = 6f;
        private const float MinUpNormal = 0.5f;
        private const float RetrySeconds = 1f;

        private readonly Transform self;
        private readonly PerchRules rules = new PerchRules();
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private MarshSpawner marsh;
        private float nextSearch;
        private Vector3 point;

        public DragonflyPerch(Transform self) => this.self = self;

        public bool IsPerched => rules.IsPerched;

        /// <summary>Which way the last perch faces, in the world.</summary>
        public Vector3 Normal { get; private set; } = Vector3.up;

        /// <summary>The last perch was a reed's tip, with nothing around it to stand on.</summary>
        public bool IsTip { get; private set; }

        /// <summary>
        /// One physics step. <paramref name="airSpeed"/> leaves the wind out, so a breeze does not stop it settling.
        /// <paramref name="flightFloor"/> is the lowest the dragonfly can fly.
        /// </summary>
        public bool Tick(Rigidbody body, float airSpeed, bool wantsToFly, float flightFloor, float dt)
        {
            if (rules.IsPerched) return rules.Tick(dt, true, 0f, airSpeed, wantsToFly);
            if (wantsToFly || airSpeed > rules.MaxSpeed) return rules.Tick(dt, false, 0f, airSpeed, wantsToFly);

            Vector3 position = body.position;
            float reach = rules.MaxHeight;
            if (position.y <= flightFloor + FloorSlack) reach = Mathf.Max(reach, position.y - flightFloor + FloorDrop);
            bool hasSurface = Probe(position, reach, out Vector3 surface, out Vector3 normal);
            float height = hasSurface ? position.y - Mathf.Max(surface.y, flightFloor - FloorSlack) : 0f;
            // Below the floor's stand-in level (just after a take-off) is as low as it gets.
            bool perched = rules.Tick(dt, hasSurface, Mathf.Max(0f, height), airSpeed, false);
            if (perched)
            {
                point = surface;
                Normal = normal;
                // Ground and lily pads are found straight below; only a tip has a place of its own.
                IsTip = new Vector2(surface.x - position.x, surface.z - position.z).sqrMagnitude > 1e-6f;
            }
            return perched;
        }

        /// <summary>The velocity that eases onto the perch without ever passing it.</summary>
        public Vector3 HoldVelocity(Vector3 position, float dt)
        {
            if (!(dt > 0f)) return Vector3.zero;
            Vector3 to = point + Vector3.up * Clearance - position;
            return Vector3.ClampMagnitude(to * Mathf.Min(SettleSharpness, 1f / dt), SettleSpeed);
        }

        public void TakeOff() => rules.TakeOff();

        private bool Probe(Vector3 position, float reach, out Vector3 surface, out Vector3 normal)
        {
            int count = Physics.RaycastNonAlloc(position + Vector3.up * ProbeLift, Vector3.down, hits, reach + ProbeLift,
                                                ~0, QueryTriggerInteraction.Ignore);
            int nearest = -1;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                // Anything with a rigidbody is another creature, not a place to sit.
                if (hit.collider.transform.IsChildOf(self) || hit.collider.attachedRigidbody != null || hit.normal.y < MinUpNormal) continue;
                if (nearest < 0 || hit.distance < hits[nearest].distance) nearest = i;
            }

            MarshSpawner found = Marsh;
            bool any = PerchSurfaces.TryFind(
                found != null ? found.Layout : null,
                found != null && found.Ambient != null ? found.Ambient.LilyPads : null,
                found != null ? found.ReedTops : null,
                position, reach, nearest >= 0, nearest >= 0 ? hits[nearest].point : Vector3.zero, out surface);
            // Pads and tips are level; only solid ground slopes.
            normal = any && nearest >= 0 && surface == hits[nearest].point ? hits[nearest].normal : Vector3.up;
            return any;
        }

        private MarshSpawner Marsh
        {
            get
            {
                if (marsh == null && Time.unscaledTime >= nextSearch)
                {
                    nextSearch = Time.unscaledTime + RetrySeconds;
                    marsh = Object.FindAnyObjectByType<MarshSpawner>();
                }
                return marsh;
            }
        }
    }
}
