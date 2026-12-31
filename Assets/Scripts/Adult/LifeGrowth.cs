using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Grows the local player's adult: feeds its catches and its time alive to the life's <see cref="GrowthLifecycle"/>
    /// (kills arrive through LocalCombat) and shows the stage as the size of the "Model" child, so colliders and flight
    /// stay as they were. The life itself is kept by <see cref="GameSession.Life"/>, which each new life resets. Stays idle
    /// on other players' puppets and in the Arena. Add with <see cref="Ensure"/>.
    /// </summary>
    public class LifeGrowth : MonoBehaviour
    {
        private const string ModelName = "Model";
        /// <summary>Scale gained per second, so a new stage swells in instead of popping.</summary>
        private const float GrowPerSecond = 0.06f;

        private DragonflyController dragonfly;
        private DragonflyCatcher catcher;
        private MantisController mantis;
        private Transform model;
        private Vector3 restScale;

        /// <summary>The growth part of the model's scale right now. The follow camera pulls back with it (<see cref="CreatureSize"/>).</summary>
        public float VisualScale { get; private set; } = 1f;

        /// <summary>Adds growth to <paramref name="body"/> unless it already has it.</summary>
        public static LifeGrowth Ensure(GameObject body)
        {
            if (body == null) return null;
            return body.TryGetComponent(out LifeGrowth found) ? found : body.AddComponent<LifeGrowth>();
        }

        /// <summary>The local life while it is a marsh adult's, else null: what the HUD shows and this component feeds.</summary>
        public static LifeProgress LocalAdultLife
        {
            get
            {
                if (!GameSession.Exists) return null;
                GameSession session = GameSession.Instance;
                return session.InAdultStage && !session.InArena ? session.Life : null;
            }
        }

        private bool IsPlayedHere => dragonfly != null ? dragonfly.IsFlownHere : mantis != null && mantis.ReadsInput;

        private void Awake()
        {
            dragonfly = GetComponent<DragonflyController>();
            catcher = GetComponent<DragonflyCatcher>();
            mantis = GetComponent<MantisController>();
        }

        private void OnEnable()
        {
            if (catcher != null) catcher.CaughtFly += OnCaughtFly;
        }

        private void OnDisable()
        {
            if (catcher != null) catcher.CaughtFly -= OnCaughtFly;
        }

        private void Update()
        {
            if (!IsPlayedHere) return;
            LifeProgress life = LocalAdultLife;
            if (life == null) return;
            // An adult-only sandbox never molts, so the first adult frame counts as the molt.
            life.BecomeAdult();
            if (!GameSession.GameplayPaused) life.Tick(Time.deltaTime);
            ShowStage(GrowthLifecycle.ModelScale(life.Growth.Stage));
        }

        private void OnCaughtFly(int ep)
        {
            if (IsPlayedHere) LocalAdultLife?.RecordCatch(dragonfly.IsIntercepting);
        }

        private void ShowStage(float target)
        {
            if (Mathf.Approximately(VisualScale, target)) return;
            if (model == null)
            {
                model = transform.Find(ModelName);
                if (model == null) return;
                restScale = model.localScale;
            }
            // A smaller target is a new life in the same body: start at its size at once.
            VisualScale = target < VisualScale ? target : Mathf.MoveTowards(VisualScale, target, GrowPerSecond * Time.deltaTime);
            model.localScale = restScale * VisualScale;
        }
    }
}
