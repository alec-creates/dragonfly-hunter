using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>One fixed arena build: a name players pick by, a one-line pitch, and the parts it swaps in.</summary>
    public sealed class ArenaPreset
    {
        public ArenaPreset(string name, string summary, params string[] partIds)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Summary = summary ?? "";
            PartIds = partIds ?? Array.Empty<string>();
        }

        public string Name { get; }
        public string Summary { get; }
        /// <summary>The non-default parts; every other slot wears the species default.</summary>
        public IReadOnlyList<string> PartIds { get; }
    }
}
