using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The run loadout a player hatches with: the species' default model with the lineage's slot build, or a saved
    /// Creature Editor build. The pick is the store's worn pointer per species (<see cref="CreatureBuildStore.SetWorn"/>),
    /// so it is remembered per species across lives, lineages and restarts, and picking only ever writes that pointer:
    /// a saved build's JSON is never rewritten or deleted by a pick, a run or a death.
    /// Stats come from <see cref="Resolve"/>, which runs whichever ids apply through the host's own
    /// <see cref="LoadoutCheck"/> with the player's <see cref="UnlockClaim"/>. The owner's build is therefore already the
    /// checked build, and the host's check on the ids it is sent gives back the same parts, so local and replicated stats
    /// match. A build counts only when it would also show online (<see cref="TryLoadWearable"/>): a creature too big to
    /// send plays as the default model with the slot build everywhere. Plain C#, read once per species change or spawn.
    /// </summary>
    public static class BlueprintRunLoadout
    {
        public const string DefaultName = "Default";

        /// <summary>
        /// The picker's choices for <paramref name="species"/>: the default model first (with <paramref name="slotIds"/>),
        /// then every readable saved build of that species, A to Z. Builds of other species and broken files are left out.
        /// </summary>
        public static List<BlueprintLoadoutOption> Options(CreatureBuildStore store, SpeciesId species, IReadOnlyList<string> slotIds, UnlockClaim claim)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            var options = new List<BlueprintLoadoutOption>
            {
                new BlueprintLoadoutOption("", DefaultName, 0, Resolve(species, null, slotIds, claim)),
            };
            List<string> keys = store.ListNames();
            for (int i = 0; i < keys.Count; i++)
            {
                if (!store.TryLoad(keys[i], out CreatureBlueprint blueprint) || blueprint.Species != species) continue;
                options.Add(new BlueprintLoadoutOption(keys[i], blueprint.Name, blueprint.PlacementCount, Resolve(species, blueprint, slotIds, claim)));
            }
            return options;
        }

        /// <summary>
        /// Makes <paramref name="key"/> the run loadout for <paramref name="species"/> (empty for the default model).
        /// False, and nothing changes, when that build is missing, unreadable or of another species.
        /// </summary>
        public static bool Select(CreatureBuildStore store, SpeciesId species, string key)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (string.IsNullOrEmpty(key))
            {
                store.ClearWorn(species);
                return true;
            }
            if (!store.TryLoad(key, out CreatureBlueprint blueprint) || blueprint.Species != species) return false;
            store.SetWorn(species, key);
            return true;
        }

        /// <summary>The key of the build <paramref name="species"/> hatches with, or empty for the default model.</summary>
        public static string SelectedKey(CreatureBuildStore store, SpeciesId species) =>
            store != null && store.TryLoadWorn(species, out _) ? store.WornKey(species) : "";

        /// <summary>
        /// The build <paramref name="species"/> wears and its <see cref="BlueprintPayload"/>, when one is picked and can be
        /// sent. False for the default model; <paramref name="problem"/> says why a picked build cannot be worn, else empty.
        /// </summary>
        public static bool TryLoadWearable(CreatureBuildStore store, SpeciesId species, out CreatureBlueprint blueprint, out string payload, out string problem)
        {
            blueprint = null;
            payload = "";
            problem = "";
            CreatureBlueprint worn;
            try
            {
                if (store == null || !store.TryLoadWorn(species, out worn)) return false;
            }
            catch (Exception)
            {
                return false;
            }
            if (!BlueprintPayload.TryEncode(worn, out payload, out problem))
            {
                problem = "\"" + worn.Name + "\" shows the default model because " + problem;
                payload = "";
                return false;
            }
            blueprint = worn;
            return true;
        }

        /// <summary>
        /// The checked build a life plays with: <paramref name="worn"/>'s parts (<see cref="BlueprintLoadout.RequestedIds"/>)
        /// when it is a build of <paramref name="species"/>, otherwise <paramref name="slotIds"/>, through
        /// <see cref="LoadoutCheck"/> with <paramref name="claim"/>: exactly what the host does with a spawn request.
        /// </summary>
        public static PartBuild Resolve(SpeciesId species, CreatureBlueprint worn, IReadOnlyList<string> slotIds, UnlockClaim claim)
        {
            if (claim == null) throw new ArgumentNullException(nameof(claim));
            IReadOnlyList<string> ids = worn != null && worn.Species == species ? BlueprintLoadout.RequestedIds(worn) : slotIds;
            return LoadoutCheck.Check(species, ids, claim).Build;
        }

        /// <summary><see cref="Resolve"/> with whatever <paramref name="store"/> says <paramref name="species"/> wears.</summary>
        public static PartBuild ResolveWorn(CreatureBuildStore store, SpeciesId species, IReadOnlyList<string> slotIds, UnlockClaim claim)
        {
            TryLoadWearable(store, species, out CreatureBlueprint worn, out _, out _);
            return Resolve(species, worn, slotIds, claim);
        }
    }
}
