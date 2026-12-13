using DragonflyHunter.Adult;
using DragonflyHunter.UI;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Points the scene's per-player systems (chase camera, flight HUD, goal pond, threat feedback)
    /// at the dragonfly this machine controls. Called when the local network player spawns and
    /// again when the session ends and the offline dragonfly takes over.
    /// </summary>
    public static class LocalDragonflyBinder
    {
        public static void Bind(DragonflyController dragonfly)
        {
            ChaseCamera chase = Object.FindAnyObjectByType<ChaseCamera>();
            if (chase != null) chase.SetTarget(dragonfly);

            FlightHUD hud = Object.FindAnyObjectByType<FlightHUD>();
            if (hud != null) hud.Bind(dragonfly);

            GoalPond goal = Object.FindAnyObjectByType<GoalPond>();
            if (goal != null) goal.Bind(dragonfly);

            ThreatFeedback feedback = Object.FindAnyObjectByType<ThreatFeedback>();
            if (feedback != null) feedback.BindDragonfly(dragonfly);
        }
    }
}
