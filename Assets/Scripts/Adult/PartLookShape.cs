namespace DragonflyHunter.Adult
{
    /// <summary>The detail <see cref="PartLooks"/> adds on top of a part's basic shape, so similar parts still read apart.</summary>
    public enum PartLookShape
    {
        Plain,
        /// <summary>Wings: a bright strip along the leading edge.</summary>
        EdgedWing,
        /// <summary>Wings: a narrow, swept blade with a pointed tip.</summary>
        PointedWing,
        /// <summary>Wings: a comb of feather-like fringes on the trailing edge.</summary>
        FringedWing,
        /// <summary>Eyes: flattened and tilted, under a dark brow ridge.</summary>
        BrowEyes,
        /// <summary>Eyes: small, high on a thin neck.</summary>
        StalkEyes,
        /// <summary>Mouth: two jaws angled together.</summary>
        Jaws,
        /// <summary>Mouth: a curled tube.</summary>
        Coil,
        /// <summary>Mouth: a long straight tube.</summary>
        Tube,
        /// <summary>Forelegs: hooked tips.</summary>
        HookedLegs,
        /// <summary>Forelegs: folded, spined, held up in front.</summary>
        RaptorLegs,
        /// <summary>Abdomen: a long thin cube.</summary>
        Slender,
        /// <summary>Abdomen: a plump oval.</summary>
        Plump,
        /// <summary>Abdomen: a thick cube with coloured bands.</summary>
        Banded,
        /// <summary>Abdomen: a flat leaf.</summary>
        Leaf,
        /// <summary>Coloration: spots of the accent colour on the body and wings.</summary>
        Spots,
        /// <summary>Coloration: the accent colour along the wing edges.</summary>
        Veins,
        /// <summary>Coloration: large pale eyespots on the wings.</summary>
        Eyespots,
        /// <summary>Eyes: big faceted compound eyes at the outer top corners of a triangular head (the mantis's).</summary>
        CornerEyes,
    }
}
