using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Where a mantis's head points: at the nearest prey or player it could plainly see. Looks only, and it must never give
    /// anyone away: it ignores whatever a plant hides, whatever something solid stands in front of, and other mantises
    /// unless they are on the move, and it sees camouflaged bugs from no further than the rules say.
    /// </summary>
    public sealed class MantisGaze
    {
        private const float Range = 10f;
        private const float SearchSeconds = 0.25f;
        private const float MaxYaw = 60f;
        private const float MaxPitch = 35f;
        /// <summary>It notices a little to the side of where its head can reach, but nothing behind it.</summary>
        private const float ViewYaw = 75f;
        /// <summary>Faster than a stalk: a mantis that creeps or waits may be hunting unseen.</summary>
        private const float OpenMantisSpeed = 2.5f;
        private const float EyeHeight = 0.25f;
        private const float EaseSeconds = 0.12f;

        private readonly Transform self;
        private Transform target;
        private float untilSearch;

        /// <summary>Degrees to the right of straight ahead.</summary>
        public float Yaw { get; private set; }
        /// <summary>Degrees below level.</summary>
        public float Pitch { get; private set; }

        /// <param name="stagger">0 to 1: spreads the searches of many mantises over different frames.</param>
        public MantisGaze(Transform self, float stagger)
        {
            this.self = self;
            untilSearch = stagger * SearchSeconds;
        }

        /// <param name="searches">False for a mantis too far off to bother, which then looks ahead.</param>
        /// <param name="maxTurnRate">Degrees per second the head may turn.</param>
        public void Tick(bool searches, float maxTurnRate, float deltaTime)
        {
            untilSearch -= deltaTime;
            if (!searches)
            {
                target = null;
            }
            else if (untilSearch <= 0f)
            {
                untilSearch = SearchSeconds;
                target = Search();
            }

            float yaw = 0f;
            float pitch = 0f;
            if (target != null && target.gameObject.activeInHierarchy && TryAim(target.position, out float toYaw, out float toPitch))
            {
                yaw = Mathf.Clamp(toYaw, -MaxYaw, MaxYaw);
                pitch = Mathf.Clamp(toPitch, -MaxPitch, MaxPitch);
            }
            float ease = 1f - Mathf.Exp(-deltaTime / EaseSeconds);
            float step = maxTurnRate * deltaTime;
            Yaw = Mathf.MoveTowards(Yaw, Mathf.Lerp(Yaw, yaw, ease), step);
            Pitch = Mathf.MoveTowards(Pitch, Mathf.Lerp(Pitch, pitch, ease), step);
        }

        private Transform Search()
        {
            Transform best = null;
            float bestDistance = Range;
            IReadOnlyList<FlyPrey> flies = FlyPrey.Active;
            for (int i = 0; i < flies.Count; i++)
            {
                FlyPrey fly = flies[i];
                if (fly == null || fly.IsGone || (fly.transform.position - self.position).sqrMagnitude > bestDistance * bestDistance) continue;
                // A moth is a bug as well, which a plant can hide: it is judged with the bugs below.
                if (!fly.TryGetComponent(out IMarshBug _)) Consider(fly.transform, ref best, ref bestDistance);
            }

            if (NetSession.HasWorldAuthority)
            {
                IReadOnlyList<IMarshBug> bugs = MarshBugs.All;
                for (int i = 0; i < bugs.Count; i++) Consider(bugs[i], ref best, ref bestDistance);
                return best;
            }

            // Only the host keeps the list of bugs; a client has what the network spawned for it.
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || network.SpawnManager == null) return best;
            foreach (NetworkObject spawned in network.SpawnManager.SpawnedObjectsList)
            {
                if (spawned == null || (spawned.transform.position - self.position).sqrMagnitude > bestDistance * bestDistance) continue;
                if (spawned.TryGetComponent(out IMarshBug bug)) Consider(bug, ref best, ref bestDistance);
            }
            return best;
        }

        private void Consider(IMarshBug bug, ref Transform best, ref float bestDistance)
        {
            if (bug == null || bug.Body == null || bug.Body == self || !bug.IsHuntable) return;
            float reach = Range * MarshSight.Of(bug);
            if ((bug.Body.position - self.position).sqrMagnitude > reach * reach || HazardCover.IsConcealed(bug)) return;
            if (bug.Species == SpeciesId.PrayingMantis && bug.Velocity.sqrMagnitude < OpenMantisSpeed * OpenMantisSpeed) return;
            Consider(bug.Body, ref best, ref bestDistance);
        }

        private void Consider(Transform body, ref Transform best, ref float bestDistance)
        {
            Vector3 position = body.position;
            float distance = (position - self.position).magnitude;
            if (distance >= bestDistance || !TryAim(position, out _, out _) || IsBlocked(body)) return;
            best = body;
            bestDistance = distance;
        }

        private bool TryAim(Vector3 position, out float yaw, out float pitch)
        {
            Vector3 to = Quaternion.Euler(0f, -self.eulerAngles.y, 0f) * (position - self.position - Vector3.up * EyeHeight);
            float flat = Mathf.Sqrt(to.x * to.x + to.z * to.z);
            yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            pitch = -Mathf.Atan2(to.y, flat) * Mathf.Rad2Deg;
            return flat > 0.05f && Mathf.Abs(yaw) <= ViewYaw;
        }

        private bool IsBlocked(Transform body)
        {
            Vector3 lift = Vector3.up * EyeHeight;
            if (!Physics.Linecast(self.position + lift, body.position + lift, out RaycastHit hit, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)) return false;
            return !hit.transform.IsChildOf(body) && !hit.transform.IsChildOf(self);
        }
    }
}
