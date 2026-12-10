using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Holds the state of the current run: evolution points, growth, and whether the player is alive.
    /// One instance per scene. Other scripts read it through <see cref="Instance"/> and listen to its events.
    /// </summary>
    public class RunState : MonoBehaviour
    {
        public static RunState Instance { get; private set; }

        [Tooltip("Growth needed before the nymph can molt into an adult.")]
        [SerializeField] private float growthToMolt = 100f;
        [Tooltip("Growth each tadpole gives. Quick Test Mode uses it to molt after a few catches.")]
        [SerializeField] private float growthPerTadpole = 10f;

        public int EvolutionPoints { get; private set; }
        public float Growth { get; private set; }
        public float GrowthToMolt => QuickTest.Enabled ? growthPerTadpole * QuickTest.TadpolesToMolt : growthToMolt;
        public float GrowthNormalized => Mathf.Clamp01(Growth / GrowthToMolt);
        public bool ReadyToMolt => Growth >= GrowthToMolt;
        public bool IsDead { get; private set; }
        public string DeathCause { get; private set; }

        /// <summary>Predator hits this life stage can still survive (Thick Exoskeleton mutation).</summary>
        public int ShieldsLeft { get; private set; }
        public bool IsInvulnerable => Time.time < invulnerableUntil;
        /// <summary>Unscaled time when a shield last saved the player, for the HUD flash.</summary>
        public float LastShieldTime { get; private set; } = -100f;

        private const float InvulnerableSeconds = 2f;
        private float invulnerableUntil;

        /// <summary>Raised whenever EP or growth changes.</summary>
        public event Action Changed;
        /// <summary>Raised once, the moment growth first reaches the molt threshold.</summary>
        public event Action MoltReady;
        /// <summary>Raised once when the player dies.</summary>
        public event Action Died;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Carry evolution points over from the previous phase or generation.
            if (GameSession.Exists) EvolutionPoints = GameSession.Instance.EvolutionPoints;
            ShieldsLeft = Traits.ShieldsPerStage;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Called by prey when the player catches it.</summary>
        public void AddCatch(int evolutionPoints, float growth)
        {
            if (IsDead) return;

            bool wasReady = ReadyToMolt;
            EvolutionPoints += evolutionPoints;
            Growth += growth;
            Changed?.Invoke();

            if (!wasReady && ReadyToMolt) MoltReady?.Invoke();
        }

        /// <summary>
        /// Ends the run, unless a shield absorbs it. Predators pass shieldable = true; starvation does not.
        /// Safe to call more than once; only the first death counts.
        /// </summary>
        public void Kill(string cause, bool shieldable = true)
        {
            if (IsDead) return;
            if (shieldable)
            {
                if (IsInvulnerable) return;
                if (ShieldsLeft > 0)
                {
                    ShieldsLeft--;
                    invulnerableUntil = Time.time + InvulnerableSeconds;
                    LastShieldTime = Time.unscaledTime;
                    return;
                }
            }

            IsDead = true;
            DeathCause = cause;
            if (GameSession.Exists) GameSession.Instance.OnPlayerDied();
            Died?.Invoke();
        }

    }
}
