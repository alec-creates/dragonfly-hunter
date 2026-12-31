using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Third-person chase camera that sits behind and slightly above where the dragonfly is aiming.
    /// Widens the field of view while darting or intercepting so speed reads on screen, and a few degrees while a flyer
    /// dives or a walker sprints or pounces (<see cref="IChaseBurst"/>, <see cref="ChaseFovKick"/>). A target with its own
    /// rig (<see cref="IChaseRig"/>, the walking mantis) gets a closer, lower, slower camera that pulls in against
    /// anything solid and stays above the ground.
    /// Distance, height, look-ahead and the resting view grow with the followed bug (<see cref="CreatureSize"/>),
    /// so a full-grown adult never crowds the lens.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ChaseCamera : MonoBehaviour
    {
        [SerializeField] private DragonflyController target;
        [SerializeField] private float distance = 4.5f;
        [SerializeField] private float height = 1.2f;
        [SerializeField] private float lookAhead = 6f;
        [SerializeField] private float positionSmoothTime = 0.06f;
        [Tooltip("Fraction of the dragonfly's bank the camera rolls with. 0 = level horizon.")]
        [SerializeField] private float bankFollow = 0.25f;

        [Header("Field of view")]
        [SerializeField] private float baseFov = 70f;
        [SerializeField] private float dartFov = 88f;
        [SerializeField] private float fovLerpSpeed = 8f;
        [Tooltip("Degrees the view narrows while the followed bug focuses on prey.")]
        [SerializeField, Range(0f, 15f)] private float focusFovTighten = 7f;
        [Tooltip("Degrees the view opens while the followed bug sprints.")]
        [SerializeField, Range(0f, 15f)] private float sprintFovKick = ChaseFovKick.DefaultSprintDegrees;
        [Tooltip("Degrees the view opens through a pounce.")]
        [SerializeField, Range(0f, 15f)] private float pounceFovKick = ChaseFovKick.DefaultPounceDegrees;
        [Tooltip("Degrees the view opens in a full-speed dive.")]
        [SerializeField, Range(0f, 15f)] private float diveFovKick = ChaseFovKick.DefaultDiveDegrees;

        [Header("Feel")]
        [Tooltip("How fast punches, fov kicks, and pitch kicks return. Higher is snappier.")]
        [SerializeField] private float feelSharpness = 8f;
        [SerializeField] private float maxPunch = 0.28f;

        private Camera cam;
        private Vector3 velocity;
        private Vector3 appliedOffset;
        private Vector3 impulse;
        private float appliedFovKick;
        private float fovKick;
        private float pitchKick;
        private float shakeScale = 1f;
        private float rumbleAmplitude;
        private float rumbleFrequency = 1.5f;
        private float rumblePhase;
        private float holdUntil = -1f;
        private Quaternion rigLook = Quaternion.identity;
        private bool rigActive;
        private bool reedPartOn;
        private static readonly int ReedFromId = Shader.PropertyToID("_DH_ReedFrom");
        private static readonly int ReedToId = Shader.PropertyToID("_DH_ReedTo");
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private CreatureSize followedSize;
        private Transform sizedTarget;
        // Molt handoff: the pose the camera had when the adult first appeared, eased out over blendSeconds.
        private float blendPending;
        private float blendSeconds;
        private float blendElapsed;
        private Vector3 blendFromPosition;
        private Quaternion blendFromRotation;
        private float blendFromFov;
        private Vector3 appliedBlendOffset;
        private float appliedBlendFov;

        public void SetTarget(DragonflyController newTarget)
        {
            target = newTarget;
            follow = newTarget;
        }

        /// <summary>Follows any flyer, such as the moth.</summary>
        public void SetTarget(IChaseTarget newTarget)
        {
            follow = newTarget;
            target = newTarget as DragonflyController;
        }

        private IChaseTarget follow;
        private IChaseTarget Followed => follow != null && (follow as Object) != null ? follow : target;

        /// <summary>The flyer this camera follows (the local player's adult), or null when it has none.</summary>
        public IChaseTarget Following
        {
            get
            {
                IChaseTarget followed = Followed;
                return followed != null && (followed as Object) != null ? followed : null;
            }
        }

        /// <summary>The resting field of view (the player's setting). Darting keeps its kick above it.</summary>
        public float BaseFieldOfView => baseFov;

        public void SetBaseFieldOfView(float degrees)
        {
            if (Mathf.Approximately(degrees, baseFov)) return;
            float dartKick = dartFov - baseFov;
            baseFov = degrees;
            dartFov = degrees + dartKick;
        }

        /// <summary>The player's screen shake setting, 0 (off) to 1: scales every punch, rumble and pitch kick.</summary>
        public float ShakeScale
        {
            get => shakeScale;
            set => shakeScale = Mathf.Clamp01(value);
        }

        /// <summary>World-unit rumble added after the chase follow. Call every frame; amplitude 0 clears it.</summary>
        public void SetRumble(float amplitude, float frequency)
        {
            rumbleAmplitude = amplitude > 0f ? amplitude : 0f;
            if (frequency > 0f) rumbleFrequency = frequency;
        }

        /// <summary>A short kick in the view plane.</summary>
        public void Punch(float amplitude)
        {
            amplitude *= shakeScale;
            if (amplitude <= 0f) return;
            Vector2 disk = UnityEngine.Random.insideUnitCircle;
            impulse += transform.right * (disk.x * amplitude) + transform.up * (disk.y * amplitude);
            if (maxPunch > 0f && impulse.sqrMagnitude > maxPunch * maxPunch)
                impulse *= maxPunch / impulse.magnitude;
        }

        /// <summary>Freezes the view where it is for a moment (a hit-stop that leaves the world running).</summary>
        public void Hold(float seconds)
        {
            if (seconds > 0f) holdUntil = Mathf.Max(holdUntil, Time.unscaledTime + seconds);
        }

        /// <summary>
        /// Eases in from wherever the camera is now (the juvenile camera's last view at a molt) to the follow over
        /// <paramref name="seconds"/>, instead of cutting. The blend starts on the first frame there is a bug to follow,
        /// so a networked adult that arrives a moment later still gets the whole glide.
        /// </summary>
        public void BlendFromCurrent(float seconds)
        {
            blendPending = Mathf.Max(0f, seconds);
            blendSeconds = 0f;
        }

        /// <summary>True while a <see cref="BlendFromCurrent"/> glide is waiting for its bug or still easing.</summary>
        public bool IsBlending => blendPending > 0f || blendSeconds > 0f;

        /// <summary>Widens fov and pitches the camera. The larger request wins until it decays.</summary>
        public void KickFov(float degrees, float pitchDegrees)
        {
            if (degrees > fovKick) fovKick = degrees;
            if (Mathf.Abs(pitchDegrees) >= Mathf.Abs(pitchKick)) pitchKick = pitchDegrees;
        }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            cam.fieldOfView = baseFov;
        }

        private void OnDisable()
        {
            ClearBlend();
            ClearFeel();
            ClearReedPart();
        }

        // The reeds part along the line from the camera to the target (WindFoliage's _DH_ReedFrom / _DH_ReedTo): w is
        // the corridor's radius at each end, 0 off.
        private void SetReedPart(Vector3 from, Vector3 to, Vector2 radii)
        {
            if (radii.x <= 0f)
            {
                ClearReedPart();
                return;
            }
            reedPartOn = true;
            Shader.SetGlobalVector(ReedFromId, new Vector4(from.x, from.y, from.z, radii.x));
            Shader.SetGlobalVector(ReedToId, new Vector4(to.x, to.y, to.z, radii.y));
        }

        private void ClearReedPart()
        {
            if (!reedPartOn) return;
            reedPartOn = false;
            Shader.SetGlobalVector(ReedFromId, Vector4.zero);
            Shader.SetGlobalVector(ReedToId, Vector4.zero);
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < holdUntil) return;
            IChaseTarget followed = Followed;
            if (followed == null || (followed as Object) == null)
            {
                ClearFeel();
                ClearReedPart();
                return;
            }

            // Pull last frame's shake and handoff blend off before the follow, or SmoothDamp treats them as real movement.
            transform.position -= appliedOffset + appliedBlendOffset;
            float unshakenFov = cam.fieldOfView - appliedFovKick - appliedBlendFov;
            appliedBlendOffset = Vector3.zero;
            appliedBlendFov = 0f;
            StartPendingBlend(unshakenFov);

            Quaternion look = followed.LookRotation;
            Vector3 pivot = followed.transform.position;
            float scale = FramingScale(followed.transform);
            Quaternion follow;
            float restingFov = baseFov;
            float diveKick = 0f;
            if (followed is IChaseRig rigged && rigged.TryGetRig(out ChaseRig rig))
            {
                follow = RigFollow(followed, rig, look, pivot);
                restingFov = rig.FieldOfView;
            }
            else
            {
                diveKick = ChaseFovKick.Dive(followed.Velocity.y, diveFovKick);
                rigActive = false;
                ClearReedPart();
                Vector3 desired = pivot - look * Vector3.forward * (distance * scale) + Vector3.up * (height * scale);
                transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, positionSmoothTime);
                Vector3 aimPoint = pivot + look * Vector3.forward * (lookAhead * scale);
                follow = Quaternion.LookRotation(aimPoint - transform.position, Vector3.up)
                         * Quaternion.Euler(0f, 0f, followed.Bank * bankFollow);
            }

            float sizeFov = CreatureFraming.FovOffset(scale);
            restingFov += sizeFov;

            appliedOffset = FeelOffset();
            transform.position += appliedOffset;
            transform.rotation = follow * Quaternion.Euler(pitchKick * shakeScale, 0f, 0f);
            pitchKick = Decay(pitchKick);

            DragonflyController flyer = followed as DragonflyController;
            float targetFov = followed.IsDarting || (flyer != null && flyer.IsIntercepting)
                ? dartFov + sizeFov
                : flyer != null && flyer.IsFocusing
                    ? restingFov - focusFovTighten
                    : followed is IChaseBurst burst
                        ? Mathf.Max(ChaseFovKick.Target(restingFov, burst.IsSprinting, burst.IsPouncing, sprintFovKick, pounceFovKick), restingFov + diveKick)
                        : restingFov + diveKick;
            targetFov = Mathf.Min(targetFov, ChaseFovKick.MaxFieldOfView);
            unshakenFov = Mathf.Lerp(unshakenFov, targetFov, fovLerpSpeed * Time.deltaTime);
            appliedFovKick = fovKick;
            cam.fieldOfView = unshakenFov + appliedFovKick;
            fovKick = Decay(fovKick);
            ApplyBlend();
        }

        private void StartPendingBlend(float fov)
        {
            if (!(blendPending > 0f)) return;
            blendSeconds = blendPending;
            blendPending = 0f;
            blendElapsed = 0f;
            blendFromPosition = transform.position;
            blendFromRotation = transform.rotation;
            blendFromFov = fov;
        }

        // Lays the remaining part of the handoff over the finished follow pose; LateUpdate takes it off next frame.
        private void ApplyBlend()
        {
            if (!(blendSeconds > 0f)) return;
            blendElapsed += Time.deltaTime;
            float t = MoltTransition.Ease(blendElapsed / blendSeconds);
            if (t >= 1f)
            {
                blendSeconds = 0f;
                return;
            }
            Vector3 followed = transform.position;
            Vector3 blended = Vector3.Lerp(blendFromPosition, followed, t);
            appliedBlendOffset = blended - followed;
            transform.position = blended;
            transform.rotation = Quaternion.Slerp(blendFromRotation, transform.rotation, t);
            float fov = cam.fieldOfView;
            float blendedFov = Mathf.Lerp(blendFromFov, fov, t);
            appliedBlendFov = blendedFov - fov;
            cam.fieldOfView = blendedFov;
        }

        private void ClearBlend()
        {
            transform.position -= appliedBlendOffset;
            if (cam != null) cam.fieldOfView -= appliedBlendFov;
            appliedBlendOffset = Vector3.zero;
            appliedBlendFov = 0f;
            blendPending = 0f;
            blendSeconds = 0f;
        }

        // The rig camera: the look turns slowly, the camera eases toward its spot behind, is pulled in by anything solid
        // between it and the target's head, and never dips under the ground. A new target (a molt) snaps into place.
        private Quaternion RigFollow(IChaseTarget followed, ChaseRig rig, Quaternion look, Vector3 root)
        {
            bool snap = !rigActive || (transform.position - root).sqrMagnitude > 100f;
            rigActive = true;
            rigLook = snap ? look : Quaternion.Slerp(rigLook, look, 1f - Mathf.Exp(-rig.TurnSharpness * Time.deltaTime));

            Vector3 pivot = rig.Pivot(root);
            Vector3 wanted = rig.Desired(root, rigLook);
            Vector3 toWanted = wanted - pivot;
            float reach = toWanted.magnitude;
            if (reach > 0.001f)
            {
                Vector3 dir = toWanted / reach;
                reach = rig.Reach(reach, NearestSolid(followed.transform, pivot, dir, reach, rig.CollisionRadius));
                wanted = pivot + dir * reach;
            }
            if (Physics.Raycast(wanted + Vector3.up * 2f, Vector3.down, out RaycastHit ground, 4f, ~0, QueryTriggerInteraction.Ignore)
                && !ground.transform.IsChildOf(followed.transform))
                wanted.y = rig.AboveGround(wanted.y, ground.point.y);

            if (snap)
            {
                transform.position = wanted;
                velocity = Vector3.zero;
            }
            else
            {
                // Moving in to dodge a wall is immediate; easing back out is smooth.
                Vector3 eased = Vector3.SmoothDamp(transform.position, wanted, ref velocity, rig.SmoothTime);
                bool blocked = (wanted - pivot).sqrMagnitude < (eased - pivot).sqrMagnitude;
                transform.position = blocked ? wanted : eased;
            }
            SetReedPart(transform.position, pivot, rig.ReedPart((transform.position - pivot).magnitude));
            Vector3 aim = rig.Aim(root, rigLook);
            Vector3 forward = aim - transform.position;
            return forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward, Vector3.up) : transform.rotation;
        }

        // The followed bug's size against its species model; looked up again only when the target changes.
        private float FramingScale(Transform followedTransform)
        {
            if (followedTransform != sizedTarget)
            {
                sizedTarget = followedTransform;
                followedSize = CreatureSize.Ensure(followedTransform.gameObject);
            }
            return followedSize != null ? followedSize.FramingScale : 1f;
        }

        // The nearest solid surface along the line from the target out to the camera, ignoring the target's own colliders.
        private float NearestSolid(Transform target, Vector3 from, Vector3 dir, float length, float radius)
        {
            int count = Physics.SphereCastNonAlloc(from, Mathf.Max(0.01f, radius), dir, hits, length, ~0, QueryTriggerInteraction.Ignore);
            float best = -1f;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null || hit.transform.IsChildOf(target) || hit.distance <= 0f) continue;
                if (best < 0f || hit.distance < best) best = hit.distance;
            }
            return best;
        }

        private void ClearFeel()
        {
            transform.position -= appliedOffset;
            appliedOffset = Vector3.zero;
            impulse = Vector3.zero;
            rumbleAmplitude = 0f;
            if (cam != null) cam.fieldOfView -= appliedFovKick;
            appliedFovKick = 0f;
            fovKick = 0f;
            pitchKick = 0f;
        }

        private Vector3 FeelOffset()
        {
            impulse = Decay(impulse);
            float rumble = rumbleAmplitude * shakeScale;
            if (rumble <= 0.0001f) return impulse;

            rumblePhase += Time.unscaledDeltaTime * rumbleFrequency;
            float along = Mathf.Sin(rumblePhase * 6.2831853f);
            float up = Mathf.Sin(rumblePhase * 4.586f + 1.3f);
            return impulse + transform.right * (along * rumble) + transform.up * (up * rumble * 0.65f);
        }

        private float Decay(float value)
        {
            if (feelSharpness <= 0f) return 0f;
            return value * Mathf.Exp(-feelSharpness * Time.unscaledDeltaTime);
        }

        private Vector3 Decay(Vector3 value)
        {
            if (feelSharpness <= 0f) return Vector3.zero;
            return value * Mathf.Exp(-feelSharpness * Time.unscaledDeltaTime);
        }
    }
}
