using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>What is left of a bug that just died: a copy of its looks that curls up, drops and is gone. Looks only.</summary>
    public sealed class BugCorpse : MonoBehaviour
    {
        /// <summary>Drops a corpse where <paramref name="model"/> is now, drifting on with <paramref name="velocity"/>. Call it before the bug is hidden.</summary>
        public static void Drop(Transform model, Vector3 velocity)
        {
        }
    }
}
