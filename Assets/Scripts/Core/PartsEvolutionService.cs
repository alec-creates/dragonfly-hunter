using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Parts evolution for one account: per-species XP and levels, the permanent unlocked part list, build validation
    /// and per-lineage loadouts. Rules follow docs/design/parts-evolution.md. Construct with <c>new</c> over the same <see cref="AccountProgressionData"/> that
    /// <see cref="AccountProgressionService"/> uses; there is no singleton. Not thread-safe.
    /// </summary>
    public sealed class PartsEvolutionService
    {
        private readonly AccountProgressionData data;

        public PartsEvolutionService(AccountProgressionData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            AccountProgressionData.Normalize(data);
            this.data = data;
        }

        public int XpFor(SpeciesId species)
        {
            SpeciesEvolutionRecord record = FindEvolution(species);
            return record == null ? 0 : record.Xp;
        }

        public int LevelFor(SpeciesId species) => PartsEvolutionRules.LevelForXp(XpFor(species));

        /// <summary>
        /// Banks one finished life's Eco-Points as evolution XP for <paramref name="species"/> and adds every part of that
        /// species at or under the new level to the account. Defaults unlock on the first call, which is what lets other
        /// species borrow them. Arena lives earn nothing. Call once per life; a second call pays again.
        /// </summary>
        public PartsEvolutionReward RecordFinishedLife(SpeciesId species, int ecoPointsEarned, EvolutionXpSource source,
            List<string> newlyUnlocked = null)
        {
            newlyUnlocked?.Clear();
            if (SpeciesCatalog.Get(species) == null) return new PartsEvolutionReward(species, 0, 0, 1, 1, 0);
            if (source != EvolutionXpSource.Marsh)
            {
                int xp = XpFor(species);
                int current = PartsEvolutionRules.LevelForXp(xp);
                return new PartsEvolutionReward(species, 0, xp, current, current, 0);
            }

            int gained = ecoPointsEarned < 0 ? 0 : ecoPointsEarned;
            SpeciesEvolutionRecord record = FindEvolution(species);
            if (record == null)
            {
                record = new SpeciesEvolutionRecord { Species = (int)species };
                data.SpeciesEvolution.Add(record);
            }

            int previousLevel = PartsEvolutionRules.LevelForXp(record.Xp);
            long total = (long)record.Xp + gained;
            record.Xp = total > int.MaxValue ? int.MaxValue : (int)total;
            int level = PartsEvolutionRules.LevelForXp(record.Xp);

            int unlocked = 0;
            for (int i = 0; i < PartCatalog.All.Length; i++)
            {
                CatalogPart part = PartCatalog.All[i];
                if (part.SourceSpecies != species || part.UnlockLevel > level || IsPartUnlocked(part.Id)) continue;
                data.UnlockedPartIds.Add(part.Id);
                newlyUnlocked?.Add(part.Id);
                unlocked++;
            }

            return new PartsEvolutionReward(species, gained, record.Xp, previousLevel, level, unlocked);
        }

        /// <summary>Same as the Eco-Point overload, reading what <see cref="AccountProgressionService.RecordLifeCompleted"/> banked.</summary>
        public PartsEvolutionReward RecordFinishedLife(SpeciesId species, in LifeReward reward, EvolutionXpSource source,
            List<string> newlyUnlocked = null) =>
            RecordFinishedLife(species, reward.EcoPointsAwarded, source, newlyUnlocked);

        /// <summary>True when the part is on the account's permanent list.</summary>
        public bool IsPartUnlocked(string partId)
        {
            if (string.IsNullOrEmpty(partId)) return false;
            List<string> owned = data.UnlockedPartIds;
            for (int i = 0; i < owned.Count; i++)
                if (owned[i] == partId) return true;
            return false;
        }

        /// <summary>A species can always wear its own defaults; anything else must be unlocked.</summary>
        public bool CanUse(SpeciesId species, CatalogPart part)
        {
            if (part == null) return false;
            if (part.IsDefault && part.SourceSpecies == species) return true;
            return IsPartUnlocked(part.Id);
        }

        /// <summary>Every default part for <paramref name="species"/>.</summary>
        public static PartBuild DefaultBuild(SpeciesId species)
        {
            if (SpeciesCatalog.Get(species) == null) throw new ArgumentOutOfRangeException(nameof(species));
            var parts = new CatalogPart[PartCatalog.SlotCount];
            for (int i = 0; i < parts.Length; i++)
                parts[i] = PartCatalog.GetDefault(species, (PartSlot)i);
            return new PartBuild(species, parts);
        }

        /// <summary>
        /// Turns requested part ids into a legal build. Earlier ids win: one part per slot, the first
        /// <see cref="PartsEvolutionRules.MaxForeignParts"/> foreign parts, and parts in order until the complexity
        /// budget is spent. Anything dropped is reported and its slot keeps the species default, as do slots nobody asked for.
        /// </summary>
        public PartBuildResult Resolve(SpeciesId species, IReadOnlyList<string> requestedPartIds)
        {
            if (SpeciesCatalog.Get(species) == null) throw new ArgumentOutOfRangeException(nameof(species));

            var chosen = new CatalogPart[PartCatalog.SlotCount];
            var issues = new List<PartBuildIssue>();
            int foreign = 0;
            int complexity = 0;

            int count = requestedPartIds == null ? 0 : requestedPartIds.Count;
            for (int i = 0; i < count; i++)
            {
                string id = requestedPartIds[i];
                CatalogPart part = PartCatalog.Get(id);
                PartBuildIssueKind? problem = null;
                bool isForeign = part != null && part.IsForeignOn(species);
                int cost = part == null ? 0 : part.ComplexityOn(species);

                if (part == null) problem = PartBuildIssueKind.UnknownPart;
                else if (chosen[(int)part.Slot] != null) problem = PartBuildIssueKind.SlotTaken;
                else if (!part.FitsSpecies(species)) problem = PartBuildIssueKind.DoesNotFit;
                else if (!CanUse(species, part)) problem = PartBuildIssueKind.Locked;
                else if (isForeign && foreign >= PartsEvolutionRules.MaxForeignParts) problem = PartBuildIssueKind.TooManyForeign;
                else if (complexity + cost > PartsEvolutionRules.ComplexityBudget) problem = PartBuildIssueKind.OverComplexity;

                if (problem.HasValue)
                {
                    issues.Add(new PartBuildIssue(problem.Value, id));
                    continue;
                }

                chosen[(int)part.Slot] = part;
                complexity += cost;
                if (isForeign) foreign++;
            }

            for (int i = 0; i < chosen.Length; i++)
                if (chosen[i] == null) chosen[i] = PartCatalog.GetDefault(species, (PartSlot)i);

            return new PartBuildResult(new PartBuild(species, chosen), issues);
        }

        /// <summary>Remembers <paramref name="build"/> as the lineage's last build for its species.</summary>
        public static void SaveLoadout(LineageData lineage, PartBuild build)
        {
            if (lineage == null) throw new ArgumentNullException(nameof(lineage));
            if (build == null) throw new ArgumentNullException(nameof(build));
            if (lineage.PartLoadouts == null) lineage.PartLoadouts = new List<SpeciesLoadoutRecord>();
            SpeciesLoadoutRecord record = FindLoadout(lineage, build.Species);
            if (record == null)
            {
                record = new SpeciesLoadoutRecord { Species = (int)build.Species };
                lineage.PartLoadouts.Add(record);
            }
            build.CopyPartIds(record.PartIds);
        }

        /// <summary>
        /// The lineage's last build for <paramref name="species"/>, re-checked against today's catalog and this account's
        /// unlocks. No saved build (an old save or a new lineage) gives the defaults.
        /// </summary>
        public PartBuildResult LoadLoadout(LineageData lineage, SpeciesId species)
        {
            SpeciesLoadoutRecord record = lineage == null ? null : FindLoadout(lineage, species);
            return Resolve(species, record?.PartIds);
        }

        private SpeciesEvolutionRecord FindEvolution(SpeciesId species)
        {
            List<SpeciesEvolutionRecord> records = data.SpeciesEvolution;
            for (int i = 0; i < records.Count; i++)
                if (records[i].Species == (int)species) return records[i];
            return null;
        }

        private static SpeciesLoadoutRecord FindLoadout(LineageData lineage, SpeciesId species)
        {
            List<SpeciesLoadoutRecord> records = lineage.PartLoadouts;
            if (records == null) return null;
            for (int i = 0; i < records.Count; i++)
                if (records[i] != null && records[i].Species == (int)species) return records[i];
            return null;
        }
    }
}
