using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>A flyer the chase camera can follow: the dragonfly or the moth.</summary>
    public interface IChaseTarget
    {
        Transform transform { get; }
        Quaternion LookRotation { get; }
        float Bank { get; }
        bool IsDarting { get; }
        Vector3 Velocity { get; }
    }
}
