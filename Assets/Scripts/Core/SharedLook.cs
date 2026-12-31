namespace DragonflyHunter.Core
{
    /// <summary>
    /// How an adult's looks travel to the other players: its growth stage and its morph, one byte each. The numbers go over
    /// the network, so never change or reuse one; a new morph takes the next free number. The owner may send anything, so
    /// reading always ends in something a player could really look like: a young adult and the species' own colours for
    /// whatever it does not know (a newer build's morph, another species' morph). Looks only: no rule may read them.
    /// </summary>
    public static class SharedLook
    {
        /// <summary>The owner has not told its stage yet (<see cref="SharedStageWait"/>). Never sent by an honest one.</summary>
        public const byte NotSent = 0;
        public const byte YoungAdult = 1;
        public const byte Prime = 2;
        public const byte ApexElder = 3;

        public const byte DefaultMorph = 0;

        /// <summary>A Nymph has no adult body, so an adult caught between two lives goes out as a young one.</summary>
        public static byte EncodeStage(GrowthStage stage)
        {
            switch (stage)
            {
                case GrowthStage.Prime: return Prime;
                case GrowthStage.ApexElder: return ApexElder;
                default: return YoungAdult;
            }
        }

        public static GrowthStage DecodeStage(byte code)
        {
            switch (code)
            {
                case Prime: return GrowthStage.Prime;
                case ApexElder: return GrowthStage.ApexElder;
                default: return GrowthStage.YoungAdult;
            }
        }

        /// <summary><paramref name="morph"/>'s number; <see cref="DefaultMorph"/> for null (the default look).</summary>
        public static byte EncodeMorph(MorphDefinition morph)
        {
            switch (morph?.Id)
            {
                case MorphCatalog.CrimsonDarner: return 1;
                case MorphCatalog.EmperorBlue: return 2;
                case MorphCatalog.ObsidianShadowwing: return 3;
                case MorphCatalog.OrchidMantis: return 4;
                default: return DefaultMorph;
            }
        }

        /// <summary>The morph of <paramref name="species"/> with this number, or null for the default look.</summary>
        public static MorphDefinition DecodeMorph(byte code, SpeciesId species)
        {
            if (code == DefaultMorph) return null;
            MorphDefinition[] morphs = MorphCatalog.For(species);
            for (int i = 0; i < morphs.Length; i++)
                if (EncodeMorph(morphs[i]) == code) return morphs[i];
            return null;
        }
    }
}
