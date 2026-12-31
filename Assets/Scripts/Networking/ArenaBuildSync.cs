using System;
using System.Collections.Generic;
using DragonflyHunter.Core;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// An Arena build on the wire: part ids in slot order, comma separated (a few dozen bytes; every machine looks the parts
    /// up in its own <see cref="PartCatalog"/>). The Arena is the only place with build choices, and the host's
    /// <see cref="ArenaMatch"/> decides them. A marsh bug sends nothing and gets its species' default parts.
    /// </summary>
    public static class ArenaBuildSync
    {
        private const char Separator = ',';

        public static string Join(IEnumerable<string> partIds) => partIds == null ? "" : string.Join(Separator.ToString(), partIds);

        public static string[] Split(string ids) => string.IsNullOrEmpty(ids) ? Array.Empty<string>() : ids.Split(Separator);

        /// <summary>The build a bug fights with, from the ids the host put on it; the species' default parts for none.</summary>
        public static PartBuild Resolve(SpeciesId species, string ids) =>
            string.IsNullOrEmpty(ids) ? PartsEvolutionService.DefaultBuild(species) : ArenaMatch.BuildFromIds(species, Split(ids));
    }
}
