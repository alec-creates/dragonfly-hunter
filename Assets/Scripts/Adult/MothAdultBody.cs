using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>The local adult moth as a life body: the live marsh places it where the pupa opened.</summary>
    [RequireComponent(typeof(MothController))]
    public class MothAdultBody : MonoBehaviour, ILifeBody
    {
        private MothController controller;

        public void BeginLife(Vector3 position, Quaternion rotation)
        {
            if (controller == null) controller = GetComponent<MothController>();
            Quaternion level = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
            controller.ResetForNewLife(position, level);
            ChaseCamera chase = FindAnyObjectByType<ChaseCamera>(FindObjectsInactive.Include);
            if (chase != null) chase.SetTarget(controller);
        }
    }
}
