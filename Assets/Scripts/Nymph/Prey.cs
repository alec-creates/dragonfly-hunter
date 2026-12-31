using System;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Simple prey (tadpole). Wanders slowly, flees when the nymph gets close,
    /// and gives evolution points and growth when caught.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Prey : MonoBehaviour
    {
        [Header("Reward")]
        [SerializeField] private int evolutionPoints = 5;
        [Tooltip("Worth against a standard food: 10 is one food, 14 is 1.4. Rare prey counts as at least two. JuvenilePacing sets how many fill the molt bar.")]
        [SerializeField] private float growth = 10f;

        [Header("Movement")]
        [SerializeField] private float wanderSpeed = 1.2f;
        [SerializeField] private float fleeSpeed = 3.3f;
        [SerializeField] private float fleeRadius = 3f;
        [SerializeField] private float wanderTurnInterval = 2f;
        [SerializeField] private float turnSpeedDegrees = 360f;

        [Tooltip("Prey turns back toward the pond centre when it gets this far from it on X or Z.")]
        [SerializeField] private float arenaHalfSize = 13f;

        [Header("Custom movement")]
        [Tooltip("Turn on when another component moves this prey. Leave off for the built-in wander. Custom movement should stop while GameSession.GameplayPaused is set.")]
        [SerializeField] private bool useCustomMovement;

        /// <summary>Raised just before this prey is removed. The spawner uses it to keep the count up.</summary>
        public event Action<Prey> Caught;

        public bool UsesCustomMovement => useCustomMovement;

        /// <summary>
        /// For prey made at run time: another component moves it. Call before its first frame. With
        /// <paramref name="setsOwnHeight"/> the mover also sets the height (a springtail on uneven reed ground), so the
        /// body is not held on the plane pond prey swims on.
        /// </summary>
        public void UseCustomMovement(bool setsOwnHeight = false)
        {
            useCustomMovement = true;
            ownsHeight = setsOwnHeight;
            if (body != null) body.constraints = Constraints;
        }

        private RigidbodyConstraints Constraints => ownsHeight
            ? RigidbodyConstraints.FreezeRotation
            : RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;

        /// <summary>Centre of the pond this prey keeps to. Set by its spawner; the origin for prey placed by hand.</summary>
        public Vector3 ArenaCentre { get; set; }

        /// <summary>Moves the prey somewhere new at once, such as back near the juvenile from far off.</summary>
        public void Relocate(Vector3 position)
        {
            transform.position = position;
            if (body != null) body.position = position;
        }

        private Rigidbody body;
        private bool ownsHeight;
        private NymphController threat;
        private RarePreyGene rareGene;
        private Vector3 wanderDirection;
        private float wanderTimer;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.constraints = Constraints;
            rareGene = GetComponentInChildren<RarePreyGene>(true);
            PickWanderDirection();
        }

        private void Start()
        {
            if (useCustomMovement) return;
            threat = NymphController.FindInScene();
        }

        private void FixedUpdate()
        {
            if (GameSession.GameplayPaused)
            {
                body.linearVelocity = Vector3.zero;
                return;
            }

            if (useCustomMovement) return;

            Vector3 direction;
            float speed;

            bool hunted = NymphController.IsInPlay(threat);
            Vector3 away = hunted ? transform.position - threat.transform.position : Vector3.positiveInfinity;
            away.y = 0f;

            if (hunted && away.sqrMagnitude < fleeRadius * fleeRadius)
            {
                direction = away.normalized;
                speed = fleeSpeed;
            }
            else
            {
                wanderTimer -= Time.fixedDeltaTime;
                if (wanderTimer <= 0f) PickWanderDirection();
                direction = wanderDirection;
                speed = wanderSpeed;
            }

            // Stay inside the pond.
            Vector3 p = transform.position - ArenaCentre;
            if (Mathf.Abs(p.x) > arenaHalfSize || Mathf.Abs(p.z) > arenaHalfSize)
            {
                direction = new Vector3(-p.x, 0f, -p.z).normalized;
                wanderDirection = direction;
            }

            body.linearVelocity = direction * speed;

            if (direction.sqrMagnitude > 0.01f)
            {
                Quaternion facing = Quaternion.LookRotation(direction, Vector3.up);
                body.MoveRotation(Quaternion.RotateTowards(body.rotation, facing, turnSpeedDegrees * Time.fixedDeltaTime));
            }
        }

        private void PickWanderDirection()
        {
            Vector2 r = UnityEngine.Random.insideUnitCircle.normalized;
            wanderDirection = new Vector3(r.x, 0f, r.y);
            wanderTimer = wanderTurnInterval * UnityEngine.Random.Range(0.6f, 1.4f);
        }

        /// <summary>Called by <see cref="NymphStrike"/> when the jaw hits this prey. Returns the EP awarded, including a rare-gene bonus.</summary>
        public int GetCaught()
        {
            int ep = 0;
            if (RunState.Instance != null)
            {
                ep = Mathf.RoundToInt(evolutionPoints * Traits.Get(Stat.EvolutionPointsPerCatch));
                RunState run = RunState.Instance;
                float worth = rareGene != null ? RareCatchBonus.JuvenileGrowth(growth) : growth;
                run.AddCatch(ep, JuvenilePacing.GrowthForCatch(run.GrowthPerFood, worth) * Traits.Get(Stat.NymphGrowthPerCatch));
            }

            if (rareGene != null) ep += rareGene.NotifyCaught();
            Caught?.Invoke(this);
            Destroy(gameObject);
            return ep;
        }
    }
}
