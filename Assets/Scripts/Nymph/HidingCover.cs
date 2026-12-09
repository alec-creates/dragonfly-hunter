using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Reeds or weeds the nymph can hide in. Needs a trigger collider.
    /// While the nymph is inside, predators cannot see or bite it.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class HidingCover : MonoBehaviour
    {
        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            NymphController nymph = other.GetComponentInParent<NymphController>();
            if (nymph != null) nymph.EnterCover();
        }

        private void OnTriggerExit(Collider other)
        {
            NymphController nymph = other.GetComponentInParent<NymphController>();
            if (nymph != null) nymph.ExitCover();
        }
    }
}
