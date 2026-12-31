using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Adult dragonflies burn energy fast. Food drains over time and each fly caught tops it up,
    /// so the player has to keep hunting on the way to the new pond. Empty = starved.
    /// </summary>
    [RequireComponent(typeof(DragonflyCatcher))]
    public class DragonflyHunger : MonoBehaviour
    {
        [SerializeField] private float maxFood = 100f;
        [SerializeField] private float startFood = 80f;
        [Tooltip("Food lost per second. 2.5 means a full stomach lasts 40 seconds.")]
        [SerializeField] private float drainPerSecond = 2.5f;
        [SerializeField] private float foodPerFly = 25f;
        [Tooltip("Hunger drain while Thermal Glide is active and the dragonfly is hovering or gliding slowly.")]
        [SerializeField] private float glideHungerMultiplier = 0.4f;

        private DragonflyCatcher catcher;
        private DragonflyController dragonfly;

        public float Food { get; private set; }
        public float Normalized => Mathf.Clamp01(Food / maxFood);

        private void Awake()
        {
            catcher = GetComponent<DragonflyCatcher>();
            dragonfly = GetComponent<DragonflyController>();
            Food = startFood;
        }

        private void OnEnable() => catcher.CaughtFly += OnCaughtFly;
        private void OnDisable() => catcher.CaughtFly -= OnCaughtFly;

        /// <summary>A new life in the shared marsh starts with the usual stomach.</summary>
        public void ResetForNewLife() => Food = startFood;

        /// <summary>A kill bite fed this dragonfly: a fraction of a full stomach, clamped to full.</summary>
        public void Feed(float stomachFraction)
        {
            if (!(stomachFraction > 0f)) return;
            Food = Mathf.Min(maxFood, Food + stomachFraction * maxFood);
        }

        private void OnCaughtFly(FlyCatch caught)
        {
            int meals = caught.IsRare ? RareCatchBonus.Meals : 1;
            Food = Mathf.Min(maxFood, Food + meals * foodPerFly * Traits.Get(Stat.FoodPerFly));
        }

        private void Update()
        {
            RunState run = RunState.Instance;
            if (run == null || GameSession.GameplayPaused) return;

            if (QuickTest.Enabled) return; // can't starve while testing

            float drain = drainPerSecond * Traits.Get(Stat.HungerDrain);
            if (dragonfly != null && dragonfly.IsGliding && Traits.HasHook(MutationHook.ThermalGlide))
                drain *= glideHungerMultiplier;

            Food -= drain * Time.deltaTime;
            if (Food <= 0f)
            {
                Food = 0f;
                if (catcher.MealOnTheWay) return;
                run.Kill("Starved", shieldable: false);
            }
        }
    }
}
