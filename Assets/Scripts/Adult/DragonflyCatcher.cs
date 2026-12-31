using System;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Catches flies that end up inside the "leg basket" just in front of the dragonfly's head. At strike speed the whole
    /// path since the last physics step is checked, so nothing slips between two of them. The hit-stop, crunch and kick
    /// of a catch are HitFeedback's, through <see cref="AnyCaught"/>. An intercept that flies its whole line and catches
    /// nothing gets a dry swish instead.
    /// </summary>
    [RequireComponent(typeof(DragonflyController))]
    public class DragonflyCatcher : MonoBehaviour
    {
        [SerializeField] private float basketOffset = 0.7f;
        [SerializeField] private float basketRadius = 0.9f;

        [Header("Feedback")]
        [SerializeField] private AudioClip catchSound;

        private const float WhiffSeconds = 0.7f;

        /// <summary>Raised once for each catch that counts: on a client, when the host confirms it. Hunger and growth listen.</summary>
        public event Action<FlyCatch> CaughtFly;

        /// <summary>Any catcher caught a fly: the catcher and where the fly was. Raised at once, before a host confirms it, and while an intercept that made the catch is still flying, so hit feedback can tell the two apart.</summary>
        public static event Action<Transform, Vector3> AnyCaught;

        public int CatchCount { get; private set; }

        /// <summary>True just after an intercept caught nothing, or a catch went to another player, for the HUD to say so.</summary>
        public bool JustWhiffed => Time.unscaledTime - whiffedAt < WhiffSeconds;

        private DragonflyController dragonfly;
        private AudioSource audioSource;
        private GoalPond goal;
        // Room for the plants and ground a long sweep brushes past, so they cannot crowd out the prey.
        private readonly Collider[] hits = new Collider[32];
        private Vector3 lastPosition;
        private bool caughtOnStrike;
        // An intercept flew its whole line without a catch so far; its last motion may still have to be checked.
        private bool missPending;
        private float whiffedAt = float.NegativeInfinity;
        private WhiffCue whiff;
        private int lastExtraFlies;

        private float BasketRadius =>
            basketRadius * Traits.Get(Stat.CatchRadius) * (QuickTest.Enabled ? QuickTest.CatchRadiusMultiplier : 1f);

        private Vector3 BasketCentre => transform.position + dragonfly.StrikeDirection * basketOffset;

        private void Awake()
        {
            dragonfly = GetComponent<DragonflyController>();
            audioSource = GetComponent<AudioSource>();
            GameAudio.Route(audioSource, AudioBus.Effects);
        }

        private void Start() => goal = FindAnyObjectByType<GoalPond>();

        private void OnEnable()
        {
            lastPosition = transform.position;
            dragonfly.InterceptFlown += OnInterceptFlown;
        }

        private void FixedUpdate()
        {
            Vector3 here = transform.position;
            Vector3 previous = lastPosition;
            lastPosition = here;
            if (!dragonfly.IsIntercepting) caughtOnStrike = false;
            if (GameSession.GameplayPaused)
            {
                missPending = false;
                return;
            }

            Vector3 basket = BasketCentre;
            float radius = BasketRadius;
            int count = Physics.OverlapCapsuleNonAlloc(CatchSweep.From(previous, here, basket, radius), basket, radius, hits, ~0,
                                                       QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                ICatchablePrey prey = hits[i].GetComponentInParent<ICatchablePrey>();
                // A caught fly lingers until the end of the frame, long enough for another physics step to find it.
                if (prey == null || (prey is FlyPrey fly && fly.IsGone)) continue;

                Vector3 where = hits[i].transform.position;
                if (!prey.TryCatch(SpeciesId.Dragonfly, transform.position)) continue;
                caughtOnStrike = dragonfly.IsIntercepting;
                missPending = false;
                PlayCatchSound(where);
                if (RunState.Instance != null) RunState.Instance.RaiseFeedback(ThreatBeat.FlyCatch);
                if (prey is FlyPrey caught) caught.Credit(this, caughtOnStrike);
                AnyCaught?.Invoke(transform, where);
                return; // one per physics step keeps the feedback readable
            }
            if (missPending && !dragonfly.IsIntercepting) Whiff();
        }

        /// <summary>A catch by this dragonfly counts: called by <see cref="FlyPrey"/> once for each fly it really got.</summary>
        public void TakeCredit(FlyCatch caught)
        {
            CatchCount++;
            NoteClutchPressure();
            CaughtFly?.Invoke(caught);
        }

        // A lost connection must not keep anyone from starving, so a claim only counts this long.
        private const float ClaimHoldSeconds = 1f;
        private int openClaims;
        private float claimedAt;

        /// <summary>A client's fly is waiting for the host's answer. An empty stomach does not kill until it comes.</summary>
        public bool MealOnTheWay => openClaims > 0 && Time.unscaledTime - claimedAt < ClaimHoldSeconds;

        public void OpenClaim()
        {
            openClaims++;
            claimedAt = Time.unscaledTime;
        }

        public void CloseClaim() => openClaims--;

        /// <summary>The fly this dragonfly closed on went to somebody else, or the host refused the claim, so nothing was eaten.</summary>
        public void LoseCatch() => whiffedAt = Time.unscaledTime;

        private void OnInterceptFlown()
        {
            if (!caughtOnStrike) missPending = true;
        }

        private void Whiff()
        {
            missPending = false;
            whiffedAt = Time.unscaledTime;
            if (whiff == null) whiff = WhiffCue.Create(transform);
            whiff.Play();
        }

        /// <summary>A new life in the shared marsh starts with an empty stomach count and no clutch pressure.</summary>
        public void ResetForNewLife()
        {
            CatchCount = 0;
            lastExtraFlies = 0;
            ForgetStrike();
        }

        private void ForgetStrike()
        {
            caughtOnStrike = false;
            missPending = false;
        }

        private void NoteClutchPressure()
        {
            if (goal == null || RunState.Instance == null) return;
            int extra = ClutchBonus.ExtraFlies(CatchCount, goal.FliesNeeded);
            if (extra > lastExtraFlies) RunState.Instance.RaiseFeedback(ThreatBeat.ClutchHeat);
            lastExtraFlies = extra;
        }

        private void PlayCatchSound(Vector3 where)
        {
            if (catchSound == null) return;
            if (audioSource != null) audioSource.PlayOneShot(catchSound);
            else AudioSource.PlayClipAtPoint(catchSound, where);
        }

        private void OnDisable()
        {
            dragonfly.InterceptFlown -= OnInterceptFlown;
            ForgetStrike();
        }

        private void OnDrawGizmosSelected()
        {
            if (dragonfly == null) dragonfly = GetComponent<DragonflyController>();
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(BasketCentre, BasketRadius);
        }
    }
}
