using System;
using System.Collections.Generic;
using System.Text;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The evolution level a player says each species has reached, sent with a spawn request so the host can check
    /// that every part in the loadout is one those levels unlock. Level 0 means the species was never played, so even
    /// its default parts are locked on other bodies. Unlocks live on each player's machine, so this is still the
    /// player's word, but the host no longer takes "this part is unlocked" on faith: a level-1 Moth cannot wear Luna
    /// Eyespots. Wire form: one level per <see cref="SpeciesId"/>, comma separated ("2,1,0").
    /// </summary>
    public sealed class UnlockClaim
    {
        public const char Separator = ',';

        private readonly int[] levels = new int[SpeciesCatalog.Count];

        /// <param name="levelsBySpecies">Indexed by <see cref="SpeciesId"/>. Missing entries are 0; each is clamped to 0 to <see cref="PartsEvolutionRules.MaxLevel"/>.</param>
        public UnlockClaim(IReadOnlyList<int> levelsBySpecies)
        {
            int count = levelsBySpecies == null ? 0 : Math.Min(levelsBySpecies.Count, levels.Length);
            for (int i = 0; i < count; i++)
                levels[i] = Clamp(levelsBySpecies[i]);
        }

        /// <summary>What this account can honestly claim: its level for every species it has finished a marsh life as.</summary>
        public static UnlockClaim From(PartsEvolutionService parts)
        {
            if (parts == null) throw new ArgumentNullException(nameof(parts));
            var claimed = new int[SpeciesCatalog.Count];
            for (int i = 0; i < claimed.Length; i++)
            {
                var species = (SpeciesId)i;
                // A species' defaults go on the account with its first finished life, the same moment it earns a level.
                bool played = parts.IsPartUnlocked(PartCatalog.GetDefault(species, PartSlot.Wings).Id);
                claimed[i] = played ? parts.LevelFor(species) : 0;
            }
            return new UnlockClaim(claimed);
        }

        /// <summary>Reads <see cref="Write"/>'s form. Anything that is not a number counts as 0, so a bad claim unlocks nothing.</summary>
        public static UnlockClaim Parse(string text)
        {
            var claimed = new int[SpeciesCatalog.Count];
            if (!string.IsNullOrEmpty(text))
            {
                string[] parts = text.Split(Separator);
                int count = Math.Min(parts.Length, claimed.Length);
                for (int i = 0; i < count; i++)
                    claimed[i] = int.TryParse(parts[i], out int level) ? level : 0;
            }
            return new UnlockClaim(claimed);
        }

        public string Write()
        {
            var text = new StringBuilder(levels.Length * 2);
            for (int i = 0; i < levels.Length; i++)
            {
                if (i > 0) text.Append(Separator);
                text.Append(levels[i]);
            }
            return text.ToString();
        }

        /// <summary>The claimed level for <paramref name="species"/>, 0 when never played or unknown.</summary>
        public int LevelOf(SpeciesId species) => (uint)species < (uint)levels.Length ? levels[(int)species] : 0;

        /// <summary>
        /// True when the claimed levels unlock <paramref name="part"/> for a <paramref name="body"/>: a species' own defaults
        /// always, anything else once its source species has been played to the part's level.
        /// </summary>
        public bool Allows(SpeciesId body, CatalogPart part)
        {
            if (part == null) return false;
            if (part.IsDefault && part.SourceSpecies == body) return true;
            int level = LevelOf(part.SourceSpecies);
            return level > 0 && part.UnlockLevel <= level;
        }

        private static int Clamp(int level) =>
            level < 0 ? 0 : level > PartsEvolutionRules.MaxLevel ? PartsEvolutionRules.MaxLevel : level;
    }
}
