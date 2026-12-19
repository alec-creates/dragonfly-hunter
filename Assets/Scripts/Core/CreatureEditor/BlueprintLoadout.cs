using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Reads a slot-based parts loadout out of a freely built <see cref="CreatureBlueprint"/>, so a creature's looks can
    /// never buy more than a legal <see cref="PartBuild"/>. However many eyes, wings or legs are placed, each slot counts
    /// once: the <see cref="PartCatalog"/> part placed most often in that slot (mirrored pairs count twice, the first placed
    /// wins a tie), and the body pattern for <see cref="PartSlot.Coloration"/>. Empty slots are left out, so the species
    /// defaults fill them, and <see cref="Check"/> runs the result through the host's <see cref="LoadoutCheck"/>
    /// (fit, unlocks, complexity budget, foreign cap). Plain C#, once per spawn.
    /// </summary>
    public static class BlueprintLoadout
    {
        /// <summary>The part ids <paramref name="blueprint"/> asks for, in slot order, at most one per slot.</summary>
        public static List<string> RequestedIds(CreatureBlueprint blueprint)
        {
            if (blueprint == null) throw new ArgumentNullException(nameof(blueprint));
            var best = new string[PartCatalog.SlotCount];
            var bestCount = new int[PartCatalog.SlotCount];
            for (int i = 0; i < blueprint.AttachmentCount; i++)
            {
                string id = blueprint.Attachments[i].PartId;
                CatalogPart part = PartCatalog.Get(id);
                if (part == null || part.Slot == PartSlot.Coloration) continue;
                int slot = (int)part.Slot;
                if (best[slot] == id) continue;
                int count = blueprint.CountPlaced(id);
                if (count > bestCount[slot])
                {
                    best[slot] = id;
                    bestCount[slot] = count;
                }
            }
            string pattern = blueprint.BodyPatternId;
            if (!string.IsNullOrEmpty(pattern)) best[(int)PartSlot.Coloration] = pattern;

            var ids = new List<string>(PartCatalog.SlotCount);
            for (int i = 0; i < best.Length; i++)
                if (best[i] != null) ids.Add(best[i]);
            return ids;
        }

        /// <summary>
        /// The legal build <paramref name="blueprint"/>'s parts map to on <paramref name="species"/> for a player with
        /// <paramref name="claim"/>'s unlocks: <see cref="LoadoutCheck.Check"/> on <see cref="RequestedIds"/>, so a part
        /// that does not fit, is locked or breaks the budget falls back to the species default.
        /// </summary>
        public static LoadoutVerdict Check(CreatureBlueprint blueprint, SpeciesId species, UnlockClaim claim) =>
            LoadoutCheck.Check(species, RequestedIds(blueprint), claim);
    }
}
