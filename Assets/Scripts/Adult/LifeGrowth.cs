using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Grows the local player's adult: feeds its catches and its time alive to the life's <see cref="GrowthLifecycle"/>
    /// (kills arrive through LocalCombat) and shows the stage as the size of the "Model" child, so colliders and flight
    /// stay as they were. The life itself is kept by <see cref="GameSession.Life"/>, which each new life resets. On another
    /// player's puppet it only shows the stage its owner shares (<see cref="ShowShared"/>). Everyone is the same size in the
    /// Arena. Add with <see cref="Ensure"/>.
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
        private bool sized;
        private bool isShared;
        private GrowthStage sharedStage = GrowthStage.YoungAdult;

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

        /// <summary>The local adult's stage as the other players should see it (<see cref="SharedLook"/>).</summary>
        public static byte LocalStageCode
        {
            get
            {
                LifeProgress life = LocalAdultLife;
                return life != null ? SharedLook.EncodeStage(life.Growth.Stage) : SharedLook.YoungAdult;
            }
        }

        /// <summary>Another player's body: show <paramref name="stage"/>, at once the first time and swelling in after that.</summary>
        public void ShowShared(GrowthStage stage)
        {
            isShared = true;
            sharedStage = stage;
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
            // The life may move on while another body stands in: show its size at once when this one is back.
            sized = false;
        }

        private void Update()
        {
            if (!IsPlayedHere)
            {
                if (isShared) ShowStage(GrowthLifecycle.ModelScale(InArena ? GrowthStage.YoungAdult : sharedStage));
                return;
            }
            LifeProgress life = LocalAdultLife;
            if (life == null) return;
            // An adult-only sandbox never molts, so the first adult frame counts as the molt.
            life.BecomeAdult();
            if (!GameSession.GameplayPaused) life.Tick(Time.deltaTime);
            ShowStage(GrowthLifecycle.ModelScale(life.Growth.Stage));
        }

        private static bool InArena => GameSession.Exists && GameSession.Instance.InArena;

        private void OnCaughtFly(int ep)
        {
            if (IsPlayedHere) LocalAdultLife?.RecordCatch(dragonfly.IsIntercepting);
        }

        private void ShowStage(float target)
        {
            if (sized && Mathf.Approximately(VisualScale, target)) return;
            if (model == null)
            {
                model = transform.Find(ModelName);
                if (model == null) return;
                restScale = model.localScale;
            }
            // A body seen for the first time is already grown, and a smaller target is a new life in the same body: no swelling.
            bool atOnce = !sized || target < VisualScale;
            sized = true;
            VisualScale = atOnce ? target : Mathf.MoveTowards(VisualScale, target, GrowPerSecond * Time.deltaTime);
            model.localScale = restScale * VisualScale;
        }
    }
}
