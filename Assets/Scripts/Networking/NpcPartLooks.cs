using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Shows the parts an NPC bug wears on its model, with the same <see cref="PartLooks"/> the players' bugs use, so a
    /// marsh NPC reads like any other bug of its species: eyes, wings, mouth, forelegs, abdomen and coloration. NPCs
    /// wear their species' default parts, because the brain plays with the species' own stats; showing an unlockable
    /// part it does not actually use would lie about what the bug can do. Every machine dresses its own copy (the
    /// defaults are the same everywhere), so nothing is sent. The NPC prefab builder adds this next to <see cref="NpcBug"/>.
    /// </summary>
    [RequireComponent(typeof(NpcBug))]
    public class NpcPartLooks : MonoBehaviour, IPartBuildCarrier
    {
        private readonly List<string> ids = new List<string>(6);
        private PartBuild build;

        /// <summary>The build this NPC wears: its species' defaults.</summary>
        public PartBuild Build => build ??= PartsEvolutionService.DefaultBuild(GetComponent<NpcBug>().Species);

        private void Start()
        {
            NpcBug bug = GetComponent<NpcBug>();
            Build.CopyPartIds(ids);
            PartLooks.Ensure(gameObject).Apply(bug.Species, ids);
        }
    }
}
