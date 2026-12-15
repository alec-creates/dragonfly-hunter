using DragonflyHunter.Core;

namespace DragonflyHunter.Networking
{
    /// <summary>A player bug that wears a parts build: the networked dragonfly and moth, and the offline adult.</summary>
    public interface IPartBuildCarrier
    {
        /// <summary>The build this bug spawned with. Never null: the species defaults until a build arrives.</summary>
        PartBuild Build { get; }
    }
}
