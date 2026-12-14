using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Lets the live marsh start this dragonfly's adult stage: it appears at the emergence point still and fresh,
    /// with an empty stomach count, full hunger, and a new clutch at the better pond.
    /// </summary>
    [RequireComponent(typeof(DragonflyController))]
    public class DragonflyLifeBody : MonoBehaviour, ILifeBody
    {
        private DragonflyController controller;
        private DragonflyCatcher catcher;
        private DragonflyHunger hunger;
        private GoalPond goal;

        private void Awake() => CacheParts();

        public void BeginLife(Vector3 position, Quaternion rotation)
        {
            CacheParts();
            Quaternion level = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
            transform.SetPositionAndRotation(position, level);
            controller.ResetForNewLife(position, level);
            if (catcher != null) catcher.ResetForNewLife();
            if (hunger != null) hunger.ResetForNewLife();
            // Binding starts a fresh clutch for this life.
            if (goal != null) goal.Bind(controller);
            // The chase camera may have followed a moth in an earlier lineage.
            ChaseCamera chase = FindAnyObjectByType<ChaseCamera>(FindObjectsInactive.Include);
            if (chase != null) chase.SetTarget(controller);
        }

        private void CacheParts()
        {
            if (controller != null) return;
            controller = GetComponent<DragonflyController>();
            catcher = GetComponent<DragonflyCatcher>();
            hunger = GetComponent<DragonflyHunger>();
            goal = FindAnyObjectByType<GoalPond>();
        }
    }
}
