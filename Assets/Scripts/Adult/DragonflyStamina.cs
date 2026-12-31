using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The local dragonfly's <see cref="FlightStamina"/>: darts drain it, and it comes back on the wing or, much faster,
    /// on a perch. Stays idle on other players' puppets, which are not flown here. Add with <see cref="Ensure"/>.
    /// </summary>
    public class DragonflyStamina : MonoBehaviour
    {
        // Built with the component, so the HUD can read it on a body that has not woken yet.
        private readonly FlightStamina stamina = new FlightStamina();
        private DragonflyController controller;

        /// <summary>Adds the stamina to <paramref name="body"/> unless it already has it.</summary>
        public static DragonflyStamina Ensure(GameObject body)
        {
            if (body == null) return null;
            DragonflyStamina found = body.GetComponent<DragonflyStamina>();
            return found != null ? found : body.AddComponent<DragonflyStamina>();
        }

        public float Level => stamina.Level;
        public bool CanAffordIntercept => stamina.CanAffordIntercept;
        /// <summary>What one intercept costs, as a share of the bar.</summary>
        public float InterceptCost => stamina.InterceptCost;
        public bool IsRecovering => stamina.IsRecovering;
        /// <summary>What the bar means for the hunt right now.</summary>
        public StaminaMood Mood => StaminaReadout.Mood(stamina, controller != null && controller.IsPerched);
        public bool TrySpendIntercept() => stamina.TrySpendIntercept();
        public void ResetForNewLife() => stamina.Refill();

        private void Awake() => controller = GetComponent<DragonflyController>();

        private void OnEnable()
        {
            if (controller != null) controller.Abilities.DashStarted += OnDashStarted;
        }

        private void OnDisable()
        {
            if (controller != null) controller.Abilities.DashStarted -= OnDashStarted;
        }

        private void Update()
        {
            if (controller == null || !controller.IsFlownHere) return;
            if (GameSession.GameplayPaused || FlightInput.Suppressed) return;
            stamina.Tick(Time.deltaTime, controller.IsPerched, LocalInstincts.PerchRegenScale);
        }

        private void OnDashStarted() => stamina.SpendDart();
    }
}
