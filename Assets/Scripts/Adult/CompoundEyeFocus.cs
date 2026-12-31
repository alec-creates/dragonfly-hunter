using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The compound eyes locking on: hold focus to study prey and see where to meet it, release to dash there. The
    /// pause before the strike is the skill, and stamina makes each strike a choice. Stays idle on other players'
    /// puppets. Add with <see cref="Ensure"/>.
    /// </summary>
    public class CompoundEyeFocus : MonoBehaviour
    {
        private const float RefusedSeconds = 1f;

        private DragonflyController controller;
        private InterceptAssist assist;
        private DragonflyStamina stamina;
        // A button already down when a menu closes (B backs out of the pause menu) must be let go before it can focus.
        private bool needsRelease;
        private float refusedAt = float.NegativeInfinity;

        /// <summary>Adds the focus to <paramref name="body"/> unless it already has it.</summary>
        public static CompoundEyeFocus Ensure(GameObject body)
        {
            if (body == null) return null;
            CompoundEyeFocus found = body.GetComponent<CompoundEyeFocus>();
            return found != null ? found : body.AddComponent<CompoundEyeFocus>();
        }

        public bool IsFocused { get; private set; }

        /// <summary>True just after a release was turned down for lack of stamina, for the HUD to say so.</summary>
        public bool JustRefused => Time.unscaledTime - refusedAt < RefusedSeconds;

        /// <summary>Drops the focus without striking.</summary>
        public void Cancel()
        {
            if (!IsFocused) return;
            IsFocused = false;
            if (assist != null) assist.EndFocus();
        }

        private void Awake()
        {
            controller = GetComponent<DragonflyController>();
            assist = GetComponent<InterceptAssist>();
            stamina = DragonflyStamina.Ensure(gameObject);
        }

        private void OnDisable() => Cancel();

        private void Update()
        {
            if (controller == null || !controller.IsFlownHere || GameSession.GameplayPaused || FlightInput.Suppressed
                || (RunState.Instance != null && RunState.Instance.IsDead))
            {
                Cancel();
                needsRelease = true;
                return;
            }
            if (needsRelease)
            {
                if (FlightInput.FocusHeld || FlightInput.FocusReleased) return;
                needsRelease = false;
            }
            // The assist can be switched off on its own; the view must not stay focused without it.
            if (IsFocused && (assist == null || !assist.IsFocused)) Cancel();

            // Release comes first: on the release frame the button also reads as no longer held.
            if (IsFocused && FlightInput.FocusReleased) Strike();
            else if (IsFocused && !FlightInput.FocusHeld) Cancel();
            else if (!IsFocused && FlightInput.FocusHeld) Begin();

            if (IsFocused && assist != null)
            {
                assist.SetFocusSpeed(controller.InterceptDashSpeed);
                assist.Verdict = Judge();
            }
        }

        private void Begin()
        {
            if (assist == null) assist = GetComponent<InterceptAssist>();
            if (assist == null || !assist.isActiveAndEnabled) return;
            IsFocused = true;
            assist.BeginFocus(controller.InterceptDashSpeed);
            assist.Verdict = Judge();
        }

        private InterceptVerdict Judge() =>
            InterceptLock.Judge(assist.TryGetFocusPoint(out Vector3 point) && controller.InInterceptReach(point),
                                stamina.CanAffordIntercept, controller.CanIntercept);

        private void Strike()
        {
            Vector3 point = default;
            // Read the point before the focus ends and the solver goes back to cruising speed.
            bool hasPoint = assist != null && assist.TryGetFocusPoint(out point);
            Cancel();
            // Out of reach costs nothing: the dimmed marker already said so.
            if (!hasPoint || !controller.InInterceptReach(point)) return;
            if (!stamina.CanAffordIntercept)
            {
                refusedAt = Time.unscaledTime;
                return;
            }
            if (controller.CanIntercept && stamina.TrySpendIntercept()) controller.TryIntercept(point);
        }
    }
}
