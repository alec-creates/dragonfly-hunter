using DragonflyHunter.Core;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// A marsh bug that knows its own camouflage, parts and stillness terms for <see cref="MarshSight"/> (an NPC with a
    /// <see cref="StillnessTracker"/>, a player mantis reporting <see cref="MantisCamouflage.SightFactors"/>). Bugs without
    /// it get their parts from <see cref="IPartBuildCarrier"/> and no stillness. Cover and weather are added by
    /// <see cref="MarshSight"/>, so do not fold them in here.
    /// </summary>
    public interface ISightFactors
    {
        VisibilityFactors SightFactors { get; }
    }
}
