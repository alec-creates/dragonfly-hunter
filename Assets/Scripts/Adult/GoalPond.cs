using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The better pond at the far end of the marsh. Once an Apex Elder (<see cref="EggLayingRules"/>), fly into
    /// its zone and hold Interact to lay eggs, which completes the generation. Needs a trigger collider covering the pond.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class GoalPond : MonoBehaviour
    {
        [SerializeField] private float layEggsSeconds = 2f;
        [Tooltip("Flies the adult must eat this generation before it has the energy to lay eggs.")]
        [SerializeField] private int fliesToLayEggs = 3;

        private DragonflyCatcher catcher;

        public bool PlayerInside { get; private set; }
        public float Progress { get; private set; }
        public bool EggsLaid { get; private set; }
        public int FliesNeeded => QuickTest.Enabled ? QuickTest.FliesToLayEggs : fliesToLayEggs;
        public int FliesEaten => catcher != null ? catcher.CatchCount : 0;
        public bool WellFed => FliesEaten >= FliesNeeded;

        /// <summary>This machine's dragonfly is old enough to lay eggs. Until then the HUD does not mention the pond.</summary>
        public bool IsPlayerGrown => EggLayingRules.IsGrown(Stage, QuickTest.Enabled);

        private bool CanLay => EggLayingRules.CanLay(Stage, QuickTest.Enabled, FliesEaten, FliesNeeded);

        private static GrowthStage Stage
        {
            get
            {
                LifeProgress life = LifeGrowth.LocalAdultLife;
                return life != null ? life.Growth.Stage : GrowthStage.Nymph;
            }
        }

        private void Start()
        {
            if (catcher == null) Bind(FindAnyObjectByType<DragonflyController>(FindObjectsInactive.Include));
        }

        /// <summary>
        /// Counts flies for this machine's dragonfly and starts a fresh clutch. Called again when a network
        /// player takes over, and when that player respawns in the shared marsh.
        /// </summary>
        public void Bind(DragonflyController dragonfly)
        {
            catcher = dragonfly != null ? dragonfly.GetComponent<DragonflyCatcher>() : null;
            // The old dragonfly may have been switched off or teleported out of the zone without a trigger exit.
            PlayerInside = false;
            EggsLaid = false;
            Progress = 0f;
        }

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (IsPlayer(other)) PlayerInside = true;
        }

        private void OnTriggerExit(Collider other)
        {
            if (IsPlayer(other)) PlayerInside = false;
        }

        // Online every player's dragonfly has a controller here: only the bound one may lay this machine's eggs.
        private bool IsPlayer(Collider other) => catcher != null && other.GetComponentInParent<DragonflyCatcher>() == catcher;

        private void Update()
        {
            if (EggsLaid) return;
            bool dead = RunState.Instance != null && RunState.Instance.IsDead;

            // In a shared marsh the pause menu does not pause the game; it only holds back input.
            if (PlayerInside && !dead && CanLay && CommonInput.InteractHeld && !FlightInput.Suppressed)
            {
                Progress += Time.deltaTime / layEggsSeconds;
                if (Progress >= 1f)
                {
                    Progress = 1f;
                    EggsLaid = true;
                    int extra = ClutchBonus.ExtraFlies(FliesEaten, FliesNeeded);
                    GameSession.Instance.CompleteGeneration(ClutchBonus.BonusEp(extra));
                }
            }
            else
            {
                // Letting go drains progress quickly, so you have to commit to it.
                Progress = Mathf.Max(0f, Progress - Time.deltaTime * 2f / layEggsSeconds);
            }
        }
    }
}
