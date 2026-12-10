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

        private DragonflyCatcher catcher;

        public float Food { get; private set; }
        public float Normalized => Mathf.Clamp01(Food / maxFood);

        private void Awake()
        {
            catcher = GetComponent<DragonflyCatcher>();
            Food = startFood;
        }

        private void OnEnable() => catcher.CaughtFly += OnCaughtFly;
        private void OnDisable() => catcher.CaughtFly -= OnCaughtFly;

        private void OnCaughtFly(int evolutionPoints) => Food = Mathf.Min(maxFood, Food + foodPerFly * Traits.Get(Stat.FoodPerFly));

        private void Update()
        {
            RunState run = RunState.Instance;
            if (run == null || run.IsDead) return;
            if (GameSession.Exists && (GameSession.Instance.GenerationComplete || GameSession.Instance.IsTransitioning)) return;

            if (QuickTest.Enabled) return; // can't starve while testing

            Food -= drainPerSecond * Time.deltaTime;
            if (Food <= 0f)
            {
                Food = 0f;
                run.Kill("Starved", shieldable: false);
            }
        }
    }
}
