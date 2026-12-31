using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>The two-colour swatch each part shows on the Arena's pick cards, by <see cref="CatalogPart.LookId"/>.</summary>
    public static class ArenaPartColors
    {
        private static readonly MarshPalette Palette = MarshPalette.Load();
        private static readonly Color Clear = new Color(Palette.dragonflyWing.r, Palette.dragonflyWing.g, Palette.dragonflyWing.b, 1f);
        private static readonly Color DragonflyTeal = Palette.dragonflyBody;
        private static readonly Color MothTan = new Color(0.80f, 0.72f, 0.55f);
        private static readonly Color MothBrown = new Color(0.55f, 0.45f, 0.32f);
        private static readonly Color MantisGreen = Palette.mantisBody;
        private static readonly Color MantisWing = Palette.mantisWing;
        private static readonly Color Dark = new Color(0.12f, 0.10f, 0.09f);

        private static readonly Dictionary<string, (Color Main, Color Accent)> colors = new Dictionary<string, (Color, Color)>
        {
            ["dragonfly_wings_clear"] = (Clear, new Color(0.55f, 0.62f, 0.66f)),
            ["dragonfly_wings_speedy"] = (new Color(0.78f, 0.90f, 1f), new Color(0.30f, 0.62f, 0.95f)),
            ["dragonfly_wings_razor"] = (new Color(0.62f, 0.66f, 0.72f), new Color(0.96f, 0.98f, 1f)),
            ["dragonfly_eyes_compound"] = (Palette.dragonflyEyes, Dark),
            ["dragonfly_eyes_hawk"] = (new Color(0.95f, 0.62f, 0.12f), Dark),
            ["dragonfly_mouth_hunter"] = (new Color(0.30f, 0.22f, 0.12f), Dark),
            ["dragonfly_mouth_snapping"] = (new Color(0.85f, 0.85f, 0.78f), Dark),
            ["dragonfly_forelegs_basket"] = (Dark, Dark),
            ["dragonfly_forelegs_gripping"] = (new Color(0.35f, 0.22f, 0.10f), new Color(0.9f, 0.75f, 0.4f)),
            ["dragonfly_abdomen_slender"] = (DragonflyTeal, Dark),
            ["dragonfly_abdomen_fuel"] = (DragonflyTeal, new Color(0.95f, 0.62f, 0.15f)),
            ["dragonfly_coloration_blue_sheen"] = (DragonflyTeal, DragonflyTeal),
            ["dragonfly_coloration_iridescent_veins"] = (new Color(0.22f, 0.40f, 0.62f), new Color(0.62f, 0.30f, 0.95f)),
            ["moth_wings_scaled"] = (MothTan, MothBrown),
            ["moth_wings_silent"] = (new Color(0.72f, 0.68f, 0.60f), new Color(0.92f, 0.90f, 0.84f)),
            ["moth_eyes_soft"] = (new Color(0.08f, 0.07f, 0.07f), Dark),
            ["moth_eyes_night_vision"] = (new Color(0.05f, 0.9f, 0.15f), Dark),
            ["moth_mouth_coiled_proboscis"] = (new Color(0.45f, 0.30f, 0.18f), Dark),
            ["moth_mouth_long_proboscis"] = (new Color(0.45f, 0.30f, 0.18f), Dark),
            ["moth_forelegs_clinging"] = (new Color(0.30f, 0.24f, 0.18f), new Color(0.30f, 0.24f, 0.18f)),
            ["moth_forelegs_scale_dust"] = (new Color(0.92f, 0.90f, 0.80f), Dark),
            ["moth_abdomen_fuzzy"] = (MothBrown, Dark),
            ["moth_abdomen_pollen"] = (MothBrown, new Color(1f, 0.85f, 0.15f)),
            ["moth_coloration_mottled_brown"] = (MothBrown, new Color(0.30f, 0.22f, 0.14f)),
            ["moth_coloration_bark_camo"] = (new Color(0.48f, 0.47f, 0.44f), new Color(0.20f, 0.19f, 0.18f)),
            ["moth_coloration_luna_eyespots"] = (new Color(0.70f, 0.85f, 0.70f), new Color(0.95f, 0.95f, 0.85f)),
            ["mantis_wings_folded"] = (MantisWing, MantisGreen),
            ["mantis_wings_gliding"] = (new Color(0.70f, 0.85f, 0.55f), MantisGreen),
            ["mantis_eyes_triangle"] = (Palette.mantisEyes, Dark),
            ["mantis_eyes_swivel_head"] = (Palette.mantisEyes, MantisGreen),
            ["mantis_mouth_cutting"] = (new Color(0.35f, 0.45f, 0.15f), Dark),
            ["mantis_mouth_crushing"] = (new Color(0.30f, 0.38f, 0.12f), Dark),
            ["mantis_forelegs_grasping"] = (MantisGreen, new Color(0.25f, 0.35f, 0.10f)),
            ["mantis_forelegs_raptorial"] = (new Color(0.55f, 0.75f, 0.25f), new Color(0.9f, 0.9f, 0.7f)),
            ["mantis_abdomen_leaf"] = (MantisGreen, Dark),
            ["mantis_abdomen_reed"] = (new Color(0.42f, 0.55f, 0.25f), new Color(0.25f, 0.32f, 0.12f)),
            ["mantis_coloration_leaf_green"] = (MantisGreen, MantisGreen),
            ["mantis_coloration_lichen_shell"] = (new Color(0.55f, 0.66f, 0.45f), new Color(0.82f, 0.88f, 0.70f)),
        };

        /// <summary>The colours for a look id, or plain grey for one without its own.</summary>
        public static (Color Main, Color Accent) For(string lookId) =>
            lookId != null && colors.TryGetValue(lookId, out (Color, Color) found) ? found : (Color.grey, Color.grey);
    }
}
