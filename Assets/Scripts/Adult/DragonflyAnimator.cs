using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>Moves a dragonfly's model to match what it is doing. Looks only. Add with <see cref="Ensure"/>.</summary>
    public sealed class DragonflyAnimator : MonoBehaviour
    {
        public static DragonflyAnimator Ensure(GameObject body)
        {
            if (body == null) return null;
            return body.TryGetComponent(out DragonflyAnimator found) ? found : body.AddComponent<DragonflyAnimator>();
        }
    }
}
