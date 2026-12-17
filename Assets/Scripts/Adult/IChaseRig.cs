using DragonflyHunter.Core;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// A chase target that wants its own close camera instead of the dragonfly's chase settings: the walking mantis.
    /// <see cref="ChaseCamera"/> uses the rig's distance, height, look-ahead, smoothing and field of view, and pulls in
    /// against anything solid between it and the target.
    /// </summary>
    public interface IChaseRig
    {
        /// <summary>The rig for this frame, or false to use the chase camera's own numbers.</summary>
        bool TryGetRig(out ChaseRig rig);
    }
}
