using System.Collections.Generic;
using DragonflyHunter.Core;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// A build on the wire: part ids in slot order, comma separated (a few dozen bytes; every machine looks the parts
    /// up in its own <see cref="PartCatalog"/>). The host checks a spawn request with Core's <see cref="LoadoutCheck"/>
    /// (see <see cref="MarshPlayerSpawner"/>), including unlocks against the player's <see cref="UnlockClaim"/>.
    /// <see cref="Validate"/> re-resolves ids the host already checked, for display, without the unlock check.
    /// </summary>
    public static class PartBuildSync
    {
        public const char Separator = ',';

        /// <summary>The ids of <paramref name="build"/>, ready to send.</summary>
        public static string Write(PartBuild build)
        {
            if (build == null) return "";
            var ids = new List<string>(PartCatalog.SlotCount);
            build.CopyPartIds(ids);
            return string.Join(Separator.ToString(), ids);
        }

        /// <summary>
        /// Turns ids into a legal build for <paramref name="species"/>, trusting that every part is unlocked. <paramref name="rejected"/>
        /// names every part swapped back to the default, and why, or is empty when the request was taken as asked.
        /// </summary>
        public static PartBuild Validate(SpeciesId species, string requested, out string rejected)
        {
            string[] ids = Split(requested);
            var claimed = new AccountProgressionData();
            claimed.UnlockedPartIds.AddRange(ids);
            PartBuildResult result = new PartsEvolutionService(claimed).Resolve(species, ids);
            rejected = "";
            for (int i = 0; i < result.Issues.Count; i++)
            {
                PartBuildIssue issue = result.Issues[i];
                rejected += (rejected.Length > 0 ? ", " : "") + issue.PartId + " (" + issue.Kind + ")";
            }
            return result.Build;
        }

        /// <summary>The ids in a replicated build, for <see cref="Adult.PartLooks.Apply"/>.</summary>
        public static string[] Split(string ids) =>
            string.IsNullOrEmpty(ids) ? System.Array.Empty<string>() : ids.Split(Separator);

        /// <summary>Names of the parts in <paramref name="ids"/> that are not in <paramref name="kept"/>, for the owner's message.</summary>
        public static string Dropped(string ids, string kept)
        {
            string[] asked = Split(ids);
            string[] have = Split(kept);
            string names = "";
            for (int i = 0; i < asked.Length; i++)
            {
                if (System.Array.IndexOf(have, asked[i]) >= 0) continue;
                CatalogPart part = PartCatalog.Get(asked[i]);
                names += (names.Length > 0 ? ", " : "") + (part != null ? part.Name : asked[i]);
            }
            return names;
        }
    }
}
