namespace DragonflyHunter.Core
{
    /// <summary>Who can leave through which zone. Only adults extract: a juvenile has no way to reach either.</summary>
    public static class ExtractionZoneRules
    {
        /// <summary>The channel length: hold still inside a zone this long, unhurt, to extract.</summary>
        public const float ChannelSeconds = 5f;

        public static bool Allows(ExtractionZoneKind kind, SpeciesId species, LifeStageId stage)
        {
            if (stage != LifeStageId.Adult) return false;
            return kind == ExtractionZoneKind.Canopy ? IsFlyer(species) : !IsFlyer(species);
        }

        public static bool IsFlyer(SpeciesId species) => species == SpeciesId.Dragonfly || species == SpeciesId.Moth;

        public static string Name(ExtractionZoneKind kind) => kind == ExtractionZoneKind.Canopy ? "Canopy Perch" : "Burrow";
    }
}
