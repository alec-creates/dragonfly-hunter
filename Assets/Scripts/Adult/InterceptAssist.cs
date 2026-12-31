using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The dragonfly's hunting brain. Picks the fly closest to the aim line, predicts where to meet it
    /// (real dragonflies fly to the intercept point instead of chasing), shows that point with a
    /// marker, and gently steers the aim toward it. How far it picks a target up is scaled by the target's
    /// <see cref="MarshSight"/> visibility (rain for every fly; cover, parts and stillness too for an NPC moth), so a
    /// hidden or camouflaged bug is only locked from close by. A lock already held is kept at the normal range.
    /// The marker only shows while <see cref="CompoundEyeFocus"/> is focusing, when the point is worked out for the
    /// intercept dash rather than for cruising, and the assist eases off so the aim stays the player's.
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
        [Tooltip("How quickly the marker slides to a new intercept point. Higher = snappier.")]
        [SerializeField] private float markerFollowSpeed = 18f;

        [Header("Aim assist")]
        [Tooltip("0 = off. Fraction of the angle to the intercept point closed per second.")]
        [SerializeField] private float assistStrength = 1.5f;
        [Tooltip("Assist only kicks in when the intercept point is within this angle of the aim.")]
        [SerializeField] private float assistConeDegrees = 15f;

        [Header("Focus")]
        [Tooltip("While focusing, a lock is dropped once it leaves this cone.")]
        [SerializeField] private float focusKeepConeDegrees = 45f;
        [Tooltip("Share of the aim assist left while focusing.")]
        [SerializeField, Range(0f, 1f)] private float focusAssistScale = 0.5f;

        private static readonly Color Gold = new Color(1f, 0.85f, 0.2f);
        private static readonly Color ReadyColor = new Color(1.6f, 1.36f, 0.32f, 1f);
        private static readonly Color OutOfReachColor = new Color(0.45f, 0.6f, 0.7f, 1f);
        private static readonly Color BusyColor = new Color(0.8f, 0.76f, 0.62f, 1f);
        private static readonly Color NoStaminaColor = new Color(1.1f, 0.22f, 0.16f, 1f);
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private DragonflyController dragonfly;
        private FlyPrey[] candidates = new FlyPrey[0];
        // The marsh bug behind each candidate (an NPC moth), or null for a plain fly. Filled when the candidates refresh.
        private IMarshBug[] candidateBugs = new IMarshBug[0];
        private float refreshTimer;
        private Vector3 markerPosition;
        private float focusSpeed;
        private InterceptVerdict verdict;
        private MaterialPropertyBlock block;
        private Renderer markerRenderer;
        private Vector3 markerScale;
        private bool markerStyled;
        private GameObject runtimePip;
        private Material runtimePipMaterial;

        public FlyPrey CurrentTarget { get; private set; }
        public Vector3 InterceptPoint { get; private set; }
        public bool IsFocused { get; private set; }

        /// <summary>Whether the focused strike would fly if released now. The marker shows it.</summary>
        public InterceptVerdict Verdict
        {
            get => verdict;
            set
            {
                if (verdict == value) return;
                verdict = value;
                if (markerStyled) TintMarker();
            }
        }

        private void Awake()
        {
            dragonfly = GetComponent<DragonflyController>();
            block = new MaterialPropertyBlock();
        }

        private void OnDisable()
        {
            EndFocus();
            if (leadMarker != null) leadMarker.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (runtimePip != null) Destroy(runtimePip);
            if (runtimePipMaterial != null) Destroy(runtimePipMaterial);
        }

        /// <summary>Starts focusing: the lock is picked again from what the player is aiming at right now.</summary>
        public void BeginFocus(float chaserSpeed)
        {
            IsFocused = true;
            focusSpeed = chaserSpeed;
            CurrentTarget = PickTarget();
            if (leadMarker == null) CreatePip();
            StyleMarker();
        }

        public void SetFocusSpeed(float chaserSpeed) => focusSpeed = chaserSpeed;

        public void EndFocus()
        {
            if (!IsFocused) return;
            IsFocused = false;
            RestoreMarker();
            if (leadMarker != null) leadMarker.gameObject.SetActive(false);
        }

        /// <summary>
        /// Where a focused strike should go, solved from where both bugs are now. False with nothing to strike, or with
        /// prey too fast to ever be met.
        /// </summary>
        public bool TryGetFocusPoint(out Vector3 point)
        {
            point = default;
            if (!IsFocused || !StillValid(CurrentTarget)) return false;
            InterceptSolution solution = InterceptSolver.Solve(transform.position, focusSpeed,
                                                               CurrentTarget.transform.position, CurrentTarget.Velocity);
            point = solution.Point;
            return solution.Exists;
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
                InterceptPoint = PredictIntercept(transform.position, IsFocused ? focusSpeed : dragonfly.InterceptSpeed,
                                                  CurrentTarget.transform.position, CurrentTarget.Velocity);
                ApplyAimAssist();
            }

            UpdateMarker();
        }

        private bool StillValid(FlyPrey fly)
        {
            if (fly == null || fly.IsGone) return false;
            Vector3 to = fly.transform.position - transform.position;
            float keepRange = targetRange * Traits.Get(Stat.TargetRange) * keepRangeMultiplier;
            if (to.sqrMagnitude > keepRange * keepRange) return false;
            return Vector3.Angle(dragonfly.LookRotation * Vector3.forward, to) <= (IsFocused ? focusKeepConeDegrees * LocalInstincts.FocusConeScale : keepConeDegrees);
        }

        private void UpdateMarker()
        {
            if (leadMarker == null) return;

            bool show = IsFocused && CurrentTarget != null;
            if (show && !leadMarker.gameObject.activeSelf) markerPosition = InterceptPoint; // appear in place, don't slide in
            leadMarker.gameObject.SetActive(show);
            if (!show) return;

            // Smooth the marker: the raw intercept point jumps whenever a fly changes direction.
            markerPosition = Vector3.Lerp(markerPosition, InterceptPoint, 1f - Mathf.Exp(-markerFollowSpeed * Time.deltaTime));
            leadMarker.position = markerPosition;
            float size = InterceptLock.MarkerSize(verdict, (markerPosition - transform.position).magnitude, Time.unscaledTime);
            leadMarker.localScale = Vector3.one * size;
        }

        // Most scenes give a marker; a body without one gets a small glowing pip the first time it focuses.
        private void CreatePip()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return;
            runtimePip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            runtimePip.name = "LeadPip";
            Collider solid = runtimePip.GetComponent<Collider>();
            solid.enabled = false; // Destroy waits for the end of the frame.
            Destroy(solid);
            runtimePipMaterial = new Material(shader);
            runtimePipMaterial.SetColor(BaseColorId, Gold);
            Renderer pip = runtimePip.GetComponent<Renderer>();
            pip.sharedMaterial = runtimePipMaterial;
            pip.shadowCastingMode = ShadowCastingMode.Off;
            pip.receiveShadows = false;
            runtimePip.SetActive(false);
            leadMarker = runtimePip.transform;
        }

        private void StyleMarker()
        {
            if (leadMarker == null || markerStyled) return;
            markerStyled = true;
            markerScale = leadMarker.localScale;
            markerRenderer = leadMarker.GetComponentInChildren<Renderer>(true);
            TintMarker();
        }

        private void TintMarker()
        {
            if (markerRenderer == null) return;
            block.SetColor(BaseColorId, ColorOf(verdict));
            markerRenderer.SetPropertyBlock(block);
        }

        private static Color ColorOf(InterceptVerdict verdict)
        {
            switch (verdict)
            {
                case InterceptVerdict.Ready: return ReadyColor;
                case InterceptVerdict.NoStamina: return NoStaminaColor;
                case InterceptVerdict.Busy: return BusyColor;
                default: return OutOfReachColor;
            }
        }

        private void RestoreMarker()
        {
            if (!markerStyled) return;
            markerStyled = false;
            if (leadMarker != null) leadMarker.localScale = markerScale;
            if (markerRenderer != null) markerRenderer.SetPropertyBlock(null);
        }

        private FlyPrey PickTarget()
        {
            Vector3 aim = dragonfly.LookRotation * Vector3.forward;
            FlyPrey best = null;
            float bestScore = float.PositiveInfinity;

            float baseRange = targetRange * Traits.Get(Stat.TargetRange);
            float cone = IsFocused ? targetConeDegrees * LocalInstincts.FocusConeScale : targetConeDegrees;
            float openAir = MarshSight.OpenAir;
            for (int i = 0; i < candidates.Length; i++)
            {
                FlyPrey fly = candidates[i];
                if (fly == null || fly.IsGone) continue;
                Vector3 to = fly.transform.position - transform.position;
                IMarshBug bug = candidateBugs[i];
                bool bugAlive = bug != null && !(bug is Object unityObject && unityObject == null);
                float range = BugVisibility.SpotRange(baseRange, bugAlive ? MarshSight.Of(bug) : openAir);
                if (to.sqrMagnitude > range * range) continue;

                float score = InterceptSolver.FocusScore(Vector3.Angle(aim, to), to.magnitude, cone, range);
                if (score < bestScore)
                {
                    bestScore = score;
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
            float focus = IsFocused ? Mathf.Clamp01(focusAssistScale) : 1f;
            float t = Mathf.Clamp01(assistStrength * focus * Traits.Get(Stat.AimAssist, prey) * Time.deltaTime);
            dragonfly.NudgeLook(yawError * t, pitchError * t);
        }

        /// <summary>
        /// Where a chaser moving at <paramref name="chaserSpeed"/> meets a target moving at constant velocity, or the
        /// target's current position when it cannot. See <see cref="InterceptSolver.Solve"/>.
        /// </summary>
        public static Vector3 PredictIntercept(Vector3 chaserPos, float chaserSpeed, Vector3 targetPos, Vector3 targetVel) =>
            InterceptSolver.Solve(chaserPos, chaserSpeed, targetPos, targetVel).Point;
    }
}
