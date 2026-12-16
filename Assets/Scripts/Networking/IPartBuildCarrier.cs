using DragonflyHunter.Core;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// A bug that wears a parts build: the networked dragonfly and moth, the offline adult, and the marsh NPCs
    /// (<see cref="NpcPartLooks"/>, always their species' defaults).
    /// </summary>
    public interface IPartBuildCarrier
    {
        /// <summary>The build this bug spawned with. Never null: the species defaults until a build arrives.</summary>
        PartBuild Build { get; }
    }
}
