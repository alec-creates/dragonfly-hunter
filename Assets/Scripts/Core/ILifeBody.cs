using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A local player body that <see cref="LiveMarsh"/> switches on for one life stage, such as the nymph in the
    /// pond or the adult dragonfly. Lets the live marsh place and reset a body without knowing its gameplay code.
    /// </summary>
    public interface ILifeBody
    {
        /// <summary>Starts this body's stage here: clear motion, timers and per-life counters, then stand at the pose.</summary>
        void BeginLife(Vector3 position, Quaternion rotation);
    }
}
