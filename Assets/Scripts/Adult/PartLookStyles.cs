using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Placeholder looks for every <see cref="CatalogPart.LookId"/>, built from primitives by <see cref="PartLooks"/>. The cue
    /// that has to read at gameplay distance comes first: eye colour and shape, wing outline and finish, and body colour.
    /// Shape numbers are relative to the body wearing the part, so a dragonfly's wings on a moth keep their outline at moth
    /// size. Wings: Length is span, Width is chord, Angle is sweep. Eyes: Length is size against the head, Angle is tilt.
    /// Mouth and forelegs: Length and Width in body units, Angle is how far forward they reach. Abdomen: Length and Width
    /// against the body. Coloration: Color tints the body, Accent is the pattern.
    /// </summary>
    public static class PartLookStyles
    {
        // Style B: the default dragonfly and mantis colours come from the marsh palette (muted, with the sheen on the
        // wings coming from the wing material itself).
        private static readonly MarshPalette Palette = MarshPalette.Load();
        private static readonly Color Clear = Opaque(Palette.dragonflyWing);
        private static readonly Color DragonflyTeal = Palette.dragonflyBody;
        private static readonly Color MothTan = new Color(0.80f, 0.72f, 0.55f);
        private static readonly Color MothBrown = new Color(0.55f, 0.45f, 0.32f);
        private static readonly Color MantisGreen = Palette.mantisBody;
        private static readonly Color MantisWing = Palette.mantisWing;
        private static readonly Color Dark = new Color(0.12f, 0.10f, 0.09f);

        private static readonly Dictionary<string, PartLookStyle> styles = new Dictionary<string, PartLookStyle>
        {
            // Dragonfly
            ["dragonfly_wings_clear"] = new PartLookStyle(PartLookShape.Plain, Clear, new Color(0.55f, 0.62f, 0.66f), 1f, 1f),
            ["dragonfly_wings_speedy"] = new PartLookStyle(PartLookShape.PointedWing, new Color(0.78f, 0.90f, 1f), new Color(0.30f, 0.62f, 0.95f), 1.1f, 0.55f, 24f),
            ["dragonfly_wings_razor"] = new PartLookStyle(PartLookShape.EdgedWing, new Color(0.62f, 0.66f, 0.72f), new Color(0.96f, 0.98f, 1f), 1f, 0.85f, 8f, 0.6f, 0.9f),
            ["dragonfly_eyes_compound"] = new PartLookStyle(PartLookShape.Plain, Palette.dragonflyEyes, Dark, 0.62f),
            ["dragonfly_eyes_hawk"] = new PartLookStyle(PartLookShape.BrowEyes, new Color(0.95f, 0.62f, 0.12f), Dark, 0.5f, 1f, 22f),
            ["dragonfly_mouth_hunter"] = new PartLookStyle(PartLookShape.Jaws, new Color(0.30f, 0.22f, 0.12f), Dark, 0.10f, 0.04f, 20f),
            ["dragonfly_mouth_snapping"] = new PartLookStyle(PartLookShape.Jaws, new Color(0.85f, 0.85f, 0.78f), Dark, 0.16f, 0.06f, 38f),
            ["dragonfly_forelegs_basket"] = new PartLookStyle(PartLookShape.Plain, Dark, Dark, 0.30f, 0.025f, 55f),
            ["dragonfly_forelegs_gripping"] = new PartLookStyle(PartLookShape.HookedLegs, new Color(0.35f, 0.22f, 0.10f), new Color(0.9f, 0.75f, 0.4f), 0.32f, 0.035f, 50f),
            ["dragonfly_abdomen_slender"] = new PartLookStyle(PartLookShape.Slender, DragonflyTeal, Dark, 1f, 1f),
            ["dragonfly_abdomen_fuel"] = new PartLookStyle(PartLookShape.Banded, DragonflyTeal, new Color(0.95f, 0.62f, 0.15f), 0.9f, 1.9f),
            ["dragonfly_coloration_blue_sheen"] = new PartLookStyle(PartLookShape.Plain, DragonflyTeal, DragonflyTeal, glow: 0.05f, metal: 0.6f),
            ["dragonfly_coloration_iridescent_veins"] = new PartLookStyle(PartLookShape.Veins, new Color(0.22f, 0.40f, 0.62f), new Color(0.62f, 0.30f, 0.95f), glow: 0.5f, metal: 0.6f),

            // Moth
            ["moth_wings_scaled"] = new PartLookStyle(PartLookShape.Plain, MothTan, MothBrown, 0.85f, 1.6f),
            ["moth_wings_silent"] = new PartLookStyle(PartLookShape.FringedWing, new Color(0.72f, 0.68f, 0.60f), new Color(0.92f, 0.90f, 0.84f), 0.85f, 1.5f),
            ["moth_eyes_soft"] = new PartLookStyle(PartLookShape.Plain, new Color(0.08f, 0.07f, 0.07f), Dark, 0.42f),
            ["moth_eyes_night_vision"] = new PartLookStyle(PartLookShape.Plain, new Color(0.05f, 0.9f, 0.15f), Dark, 0.5f, glow: 0.8f),
            ["moth_mouth_coiled_proboscis"] = new PartLookStyle(PartLookShape.Coil, new Color(0.45f, 0.30f, 0.18f), Dark, 0.08f, 0.02f),
            ["moth_mouth_long_proboscis"] = new PartLookStyle(PartLookShape.Tube, new Color(0.45f, 0.30f, 0.18f), Dark, 0.32f, 0.02f, 25f),
            ["moth_forelegs_clinging"] = new PartLookStyle(PartLookShape.HookedLegs, new Color(0.30f, 0.24f, 0.18f), new Color(0.30f, 0.24f, 0.18f), 0.22f, 0.015f, 30f),
            ["moth_forelegs_scale_dust"] = new PartLookStyle(PartLookShape.Plain, new Color(0.92f, 0.90f, 0.80f), Dark, 0.22f, 0.03f, 30f, 0.2f),
            ["moth_abdomen_fuzzy"] = new PartLookStyle(PartLookShape.Plump, MothBrown, Dark, 1f, 1f),
            ["moth_abdomen_pollen"] = new PartLookStyle(PartLookShape.Plump, MothBrown, new Color(1f, 0.85f, 0.15f), 1f, 1f, glow: 0.3f),
            ["moth_coloration_mottled_brown"] = new PartLookStyle(PartLookShape.Spots, MothBrown, new Color(0.30f, 0.22f, 0.14f)),
            ["moth_coloration_bark_camo"] = new PartLookStyle(PartLookShape.Spots, new Color(0.48f, 0.47f, 0.44f), new Color(0.20f, 0.19f, 0.18f)),
            ["moth_coloration_luna_eyespots"] = new PartLookStyle(PartLookShape.Eyespots, new Color(0.70f, 0.85f, 0.70f), new Color(0.95f, 0.95f, 0.85f), glow: 0.2f),

            // Mantis (Phase C makes these unlockable; the looks are ready so a hybrid never shows a gap)
            ["mantis_wings_folded"] = new PartLookStyle(PartLookShape.Plain, MantisWing, MantisGreen, 0.45f, 0.9f, 55f),
            ["mantis_wings_gliding"] = new PartLookStyle(PartLookShape.Plain, new Color(0.70f, 0.85f, 0.55f), MantisGreen, 1.15f, 1.5f),
            // Style B: big faceted olive compound eyes at the top corners of the triangular head; the glint comes from EyeGlints.
            ["mantis_eyes_triangle"] = new PartLookStyle(PartLookShape.CornerEyes, Palette.mantisEyes, Dark, 0.36f, 1f, -14f),
            ["mantis_eyes_swivel_head"] = new PartLookStyle(PartLookShape.StalkEyes, Palette.mantisEyes, MantisGreen, 0.28f),
            ["mantis_mouth_cutting"] = new PartLookStyle(PartLookShape.Jaws, new Color(0.35f, 0.45f, 0.15f), Dark, 0.12f, 0.05f, 30f),
            ["mantis_mouth_crushing"] = new PartLookStyle(PartLookShape.Jaws, new Color(0.30f, 0.38f, 0.12f), Dark, 0.12f, 0.10f, 15f),
            ["mantis_forelegs_grasping"] = new PartLookStyle(PartLookShape.RaptorLegs, MantisGreen, new Color(0.25f, 0.35f, 0.10f), 0.34f, 0.05f, 70f),
            ["mantis_forelegs_raptorial"] = new PartLookStyle(PartLookShape.RaptorLegs, new Color(0.55f, 0.75f, 0.25f), new Color(0.9f, 0.9f, 0.7f), 0.48f, 0.06f, 55f),
            ["mantis_abdomen_leaf"] = new PartLookStyle(PartLookShape.Leaf, MantisGreen, Dark, 0.8f, 2.6f),
            ["mantis_abdomen_reed"] = new PartLookStyle(PartLookShape.Banded, new Color(0.42f, 0.55f, 0.25f), new Color(0.25f, 0.32f, 0.12f), 0.85f, 2.2f),
            ["mantis_coloration_leaf_green"] = new PartLookStyle(PartLookShape.Plain, MantisGreen, MantisGreen),
            ["mantis_coloration_lichen_shell"] = new PartLookStyle(PartLookShape.Spots, new Color(0.55f, 0.66f, 0.45f), new Color(0.82f, 0.88f, 0.70f)),
        };

        private static Color Opaque(Color c) => new Color(c.r, c.g, c.b, 1f);

        /// <summary>Eyes that only glint (a subtle catch-light, brighter at night) instead of showing a flat colour: the mantis's.</summary>
        public static bool GlintsAtNight(string lookId) => lookId != null && lookId.StartsWith("mantis_eyes");

        /// <summary>The style for a look id, or a plain grey one so an unknown id still shows something.</summary>
        public static PartLookStyle For(string lookId) =>
            lookId != null && styles.TryGetValue(lookId, out PartLookStyle style)
                ? style
                : new PartLookStyle(PartLookShape.Plain, Color.grey, Color.grey);
    }
}
