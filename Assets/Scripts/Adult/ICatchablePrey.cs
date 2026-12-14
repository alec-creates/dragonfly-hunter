using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>Something a player's catch basket can take: a fly, an NPC moth, or another player's moth.</summary>
    public interface ICatchablePrey
    {
        /// <summary>
        /// Tries to be caught by a hunter of this species standing here. Returns the EP the hunter earns, or
        /// a negative number when this prey cannot be taken (not legal prey for that hunter, or not in play).
        /// </summary>
        int TryCatch(SpeciesId hunter, Vector3 hunterPosition);
    }
}
