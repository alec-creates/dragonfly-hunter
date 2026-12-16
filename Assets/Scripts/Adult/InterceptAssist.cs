using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The dragonfly's hunting brain. Picks the fly closest to the aim line, predicts where to meet it
    /// (real dragonflies fly to the intercept point instead of chasing), shows that point with a
    /// marker, and gently steers the aim toward it. How far it picks a target up is scaled by the target's
    /// <see cref="MarshSight"/> visibility (rain for every fly; cover, parts and stillness too for an NPC moth), so a
    /// hidden or camouflaged bug is only locked from close by. A lock already held is kept at the normal range.
    /// </summary>
    [RequireComponent(typeof(DragonflyController))]
    public class InterceptAssist : MonoBehaviour
    {
        [SerializeField] private Transform leadMarker;
        [SerializeField] private float targetRange = 25f;
        [SerializeField] private float targetConeDegrees = 40f;

        [Header("Target lock")]
        [Tooltip("Once locked, a target is kept until it leaves this wider cone...")]
        [SerializeField] private float keepConeDegrees = 75f;
        [Tooltip("...or gets this much further than the pick-up range.")]
        [SerializeField] private float keepRangeMultiplier = 1.4f;
        [Tooltip("Seconds the marker lingers at the last intercept point after the lock is lost.")]
        [SerializeField] private float markerLinger = 0.5f;
        [Tooltip("How quickly the marker slides to a new intercept point. Higher = snappier.")]
        [SerializeField] private float markerFollowSpeed = 18f;

        [Header("Aim assist")]
        [Tooltip("0 = off. Fraction of the angle to the intercept point closed per second.")]
        [SerializeField] private float assistStrength = 1.5f;
        [Tooltip("Assist only kicks in when the intercept point is within this angle of the aim.")]
        [SerializeField] private float assistConeDegrees = 15f;

        private DragonflyController dragonfly;
        private FlyPrey[] candidates = new FlyPrey[0];
        // The marsh bug behind each candidate (an NPC moth), or null for a plain fly. Filled when the candidates refresh.
        private IMarshBug[] candidateBugs = new IMarshBug[0];
        private float refreshTimer;
        private float lingerLeft;
        private Vector3 markerPosition;

        public FlyPrey CurrentTarget { get; private set; }
        public Vector3 InterceptPoint { get; private set; }

        private void Awake()
        {
            dragonfly = GetComponent<DragonflyController>();
        }

        private void Update()
        {
            // Finding objects every frame is wasteful; a few times a second is plenty for a prototype.
            refreshTimer -= Time.deltaTime;
            if (refreshTimer <= 0f)
            {
                candidates = FindObjectsByType<FlyPrey>(FindObjectsSortMode.None);
                if (candidateBugs.Length < candidates.Length) candidateBugs = new IMarshBug[candidates.Length];
                for (int i = 0; i < candidates.Length; i++)
                    candidateBugs[i] = candidates[i] != null ? candidates[i].GetComponent<IMarshBug>() : null;
                refreshTimer = 0.25f;
            }

            // Keep the current lock while it is still roughly ahead, so the marker doesn't flicker
            // between flies or vanish the moment a fly jinks out of the narrow pick-up cone.
            if (!StillValid(CurrentTarget)) CurrentTarget = PickTarget();

            if (CurrentTarget != null)
            {
                InterceptPoint = PredictIntercept(transform.position, dragonfly.InterceptSpeed,
                                                  CurrentTarget.transform.position, CurrentTarget.Velocity);
                lingerLeft = markerLinger;
                ApplyAimAssist();
            }
            else
            {
                lingerLeft = Mathf.Max(0f, lingerLeft - Time.deltaTime);
            }

            UpdateMarker();
        }

        private bool StillValid(FlyPrey fly)
        {
            if (fly == null) return false;
            Vector3 to = fly.transform.position - transform.position;
            float keepRange = targetRange * Traits.Get(Stat.TargetRange) * keepRangeMultiplier;
            if (to.sqrMagnitude > keepRange * keepRange) return false;
            return Vector3.Angle(dragonfly.LookRotation * Vector3.forward, to) <= keepConeDegrees;
        }

        private void UpdateMarker()
        {
            if (leadMarker == null) return;

            bool show = lingerLeft > 0f;
            if (show && !leadMarker.gameObject.activeSelf) markerPosition = InterceptPoint; // appear in place, don't slide in
            leadMarker.gameObject.SetActive(show);
            if (!show) return;

            // Smooth the marker: the raw intercept point jumps whenever a fly changes direction.
            markerPosition = Vector3.Lerp(markerPosition, InterceptPoint, 1f - Mathf.Exp(-markerFollowSpeed * Time.deltaTime));
            leadMarker.position = markerPosition;
        }

        private FlyPrey PickTarget()
        {
            Vector3 aim = dragonfly.LookRotation * Vector3.forward;
            FlyPrey best = null;
            float bestAngle = targetConeDegrees;

            float baseRange = targetRange * Traits.Get(Stat.TargetRange);
            float openAir = MarshSight.OpenAir;
            for (int i = 0; i < candidates.Length; i++)
            {
                FlyPrey fly = candidates[i];
                if (fly == null) continue;
                Vector3 to = fly.transform.position - transform.position;
                IMarshBug bug = candidateBugs[i];
                bool bugAlive = bug != null && !(bug is Object unityObject && unityObject == null);
                float range = BugVisibility.SpotRange(baseRange, bugAlive ? MarshSight.Of(bug) : openAir);
                if (to.sqrMagnitude > range * range) continue;

                float angle = Vector3.Angle(aim, to);
                if (angle < bestAngle)
                {
                    bestAngle = angle;
                    best = fly;
                }
            }
            return best;
        }

        private void ApplyAimAssist()
        {
            if (assistStrength <= 0f) return;

            Vector3 to = InterceptPoint - transform.position;
            if (to.sqrMagnitude < 0.01f) return;

            Quaternion want = Quaternion.LookRotation(to);
            Vector3 current = dragonfly.LookRotation.eulerAngles;
            Vector3 wanted = want.eulerAngles;

            float yawError = Mathf.DeltaAngle(current.y, wanted.y);
            float pitchError = Mathf.DeltaAngle(current.x, wanted.x);
            if (Mathf.Abs(yawError) > assistConeDegrees || Mathf.Abs(pitchError) > assistConeDegrees) return;

            // Hawk Eyes trades a little assist on ordinary prey for spotting rare prey.
            PartCondition prey = CurrentTarget.IsRare ? PartCondition.None : PartCondition.CommonPrey;
            float t = Mathf.Clamp01(assistStrength * Traits.Get(Stat.AimAssist, prey) * Time.deltaTime);
            dragonfly.NudgeLook(yawError * t, pitchError * t);
        }

        /// <summary>
        /// Where a chaser moving at <paramref name="chaserSpeed"/> meets a target moving at constant
        /// velocity. Solves |targetPos + v*t - chaserPos| = chaserSpeed * t for the smallest t > 0.
        /// Falls back to the target's current position when no intercept exists.
        /// </summary>
        public static Vector3 PredictIntercept(Vector3 chaserPos, float chaserSpeed, Vector3 targetPos, Vector3 targetVel)
        {
            Vector3 d = targetPos - chaserPos;
            float a = Vector3.Dot(targetVel, targetVel) - chaserSpeed * chaserSpeed;
            float b = 2f * Vector3.Dot(d, targetVel);
            float c = Vector3.Dot(d, d);

            float t;
            if (Mathf.Abs(a) < 0.0001f)
            {
                t = Mathf.Abs(b) > 0.0001f ? -c / b : -1f;
            }
            else
            {
                float disc = b * b - 4f * a * c;
                if (disc < 0f) return targetPos;
                float sqrt = Mathf.Sqrt(disc);
                float t1 = (-b - sqrt) / (2f * a);
                float t2 = (-b + sqrt) / (2f * a);
                t = Mathf.Min(t1, t2);
                if (t < 0f) t = Mathf.Max(t1, t2);
            }

            return t > 0f ? targetPos + targetVel * t : targetPos;
        }
    }
}
