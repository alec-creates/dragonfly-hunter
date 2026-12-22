using System;
using System.Collections;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Catches flies that end up inside the "leg basket" just in front of the dragonfly's head,
    /// then plays the catch feedback: a short hit-stop, a burst, and an optional sound.
    /// </summary>
    [RequireComponent(typeof(DragonflyController))]
    public class DragonflyCatcher : MonoBehaviour
    {
        [SerializeField] private float basketOffset = 0.7f;
        [SerializeField] private float basketRadius = 0.9f;

        [Header("Feedback")]
        [SerializeField] private float hitStopSeconds = 0.07f;
        [SerializeField] private float hitStopTimeScale = 0.05f;
        [SerializeField] private Material burstMaterial;
        [SerializeField] private AudioClip catchSound;
        [Tooltip("Extra camera kick and freeze for a catch made by an intercept.")]
        [SerializeField] private float interceptPunch = 0.18f;
        [SerializeField] private float interceptHold = 0.06f;

        /// <summary>Raised after each catch with the EP it gave. The HUD uses it for the pop-up.</summary>
        public event Action<int> CaughtFly;

        /// <summary>Any catcher caught a fly: the catcher and where the fly was. Hit feedback plays the eater's catch effect.</summary>
        public static event Action<Transform, Vector3> AnyCaught;

        public int CatchCount { get; private set; }

        private DragonflyController dragonfly;
        private AudioSource audioSource;
        private GoalPond goal;
        private ChaseCamera chase;
        private readonly Collider[] hits = new Collider[8];
        private Coroutine hitStop;
        private int lastExtraFlies;

        private float BasketRadius =>
            basketRadius * Traits.Get(Stat.CatchRadius) * (QuickTest.Enabled ? QuickTest.CatchRadiusMultiplier : 1f);

        private Vector3 BasketCentre => transform.position + dragonfly.LookRotation * Vector3.forward * basketOffset;

        private void Awake()
        {
            dragonfly = GetComponent<DragonflyController>();
            audioSource = GetComponent<AudioSource>();
            GameAudio.Route(audioSource, AudioBus.Effects);
        }

        private void Start() => goal = FindAnyObjectByType<GoalPond>();

        private void FixedUpdate()
        {
            if (GameSession.GameplayPaused) return;
            int count = Physics.OverlapSphereNonAlloc(BasketCentre, BasketRadius, hits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                ICatchablePrey prey = hits[i].GetComponentInParent<ICatchablePrey>();
                if (prey == null) continue;

                Vector3 where = hits[i].transform.position;
                int ep = prey.TryCatch(SpeciesId.Dragonfly, transform.position);
                if (ep < 0) continue;
                CatchCount++;
                NoteClutchPressure();
                PlayFeedback(where);
                if (RunState.Instance != null) RunState.Instance.RaiseFeedback(ThreatBeat.FlyCatch);
                CaughtFly?.Invoke(ep);
                AnyCaught?.Invoke(transform, where);
                return; // one per physics step keeps the feedback readable
            }
        }

        /// <summary>A new life in the shared marsh starts with an empty stomach count and no clutch pressure.</summary>
        public void ResetForNewLife()
        {
            CatchCount = 0;
            lastExtraFlies = 0;
        }

        private void NoteClutchPressure()
        {
            if (goal == null || RunState.Instance == null) return;
            int extra = ClutchBonus.ExtraFlies(CatchCount, goal.FliesNeeded);
            if (extra > lastExtraFlies) RunState.Instance.RaiseFeedback(ThreatBeat.ClutchHeat);
            lastExtraFlies = extra;
        }

        private void PlayFeedback(Vector3 where)
        {
            // Time scale is global, so in a shared session the host's hit-stop would stall the marsh for everyone.
            if (!NetSession.IsActive)
            {
                if (hitStop != null) StopCoroutine(hitStop);
                hitStop = StartCoroutine(HitStop());
            }

            // The camera's own freeze leaves the world running, so this one is safe in a shared session.
            if (dragonfly.IsIntercepting)
            {
                if (chase == null) chase = FindAnyObjectByType<ChaseCamera>();
                if (chase != null)
                {
                    chase.Punch(interceptPunch);
                    chase.Hold(interceptHold);
                }
            }

            CatchBurst.Spawn(where, burstMaterial);

            if (catchSound != null)
            {
                if (audioSource != null) audioSource.PlayOneShot(catchSound);
                else AudioSource.PlayClipAtPoint(catchSound, where);
            }
        }

        private IEnumerator HitStop()
        {
            Time.timeScale = hitStopTimeScale;
            yield return new WaitForSecondsRealtime(hitStopSeconds);
            Time.timeScale = 1f;
            hitStop = null;
        }

        private void OnDisable()
        {
            // Never leave the game in slow motion if this object goes away mid hit-stop.
            Time.timeScale = 1f;
        }

        private void OnDrawGizmosSelected()
        {
            if (dragonfly == null) dragonfly = GetComponent<DragonflyController>();
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(BasketCentre, BasketRadius);
        }
    }
}
