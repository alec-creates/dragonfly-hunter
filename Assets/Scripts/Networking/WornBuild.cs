using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The parts build a networked player bug wears, from the ids the host replicated: resolved once per change and shown
    /// with <see cref="PartLooks"/> (and the body's <see cref="CreatureSize"/> re-measured). Shared by the networked bugs, whose
    /// NetworkVariables carry the ids. Plain C#.
    /// </summary>
    public sealed class WornBuild
    {
        private readonly GameObject body;
        private PartBuild build;
        private string shown;

        public WornBuild(GameObject body) => this.body = body;

        /// <summary>The build on show, or the species defaults before one arrives.</summary>
        public PartBuild Build(SpeciesId species)
        {
            if (build == null || build.Species != species) build = PartsEvolutionService.DefaultBuild(species);
            return build;
        }

        /// <summary>Shows <paramref name="ids"/> on the body. The host already checked them; this only resolves them.</summary>
        public void Show(SpeciesId species, string ids)
        {
            if (build != null && build.Species == species && ids == shown) return;
            shown = ids;
            // Arena builds skip the budget and unlocks (the host's match decided them), so they resolve without the marsh checks.
            build = GameSession.Exists && GameSession.Instance.InArena
                ? ArenaMatch.BuildFromIds(species, PartBuildSync.Split(ids))
                : PartBuildSync.Validate(species, ids, out _);
            PartLooks.Ensure(body).Apply(species, PartBuildSync.Split(PartBuildSync.Write(build)));
            // New part pieces can change the body's size: the follow camera measures it again.
            CreatureSize.Invalidate(body);
        }

        /// <summary>Owner: says which of its chosen parts the host swapped back to the default, if any.</summary>
        public void TellOwnerAboutSwaps(string kept)
        {
            if (!GameSession.Exists || GameSession.Instance.InArena) return;
            string dropped = PartBuildSync.Dropped(PartBuildSync.Write(GameSession.Instance.LocalBuild), kept);
            if (dropped.Length == 0) return;
            LocalCombat local = Object.FindAnyObjectByType<LocalCombat>();
            if (local != null) local.Say("The host swapped back to default: " + dropped, false);
        }
    }
}
