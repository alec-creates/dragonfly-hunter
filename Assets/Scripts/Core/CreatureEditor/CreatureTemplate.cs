using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Starter bodies for the creature editor, matching each species' current in-game model (the builders' primitive
    /// proportions, body space +Z forward): a long-tailed dragonfly, a short plump moth, and a mantis with a rearing
    /// thorax and a wide head. Pegs run tail tip to head tip.
    /// </summary>
    public static class CreatureTemplate
    {
        /// <summary>A fresh copy of <paramref name="species"/>' starter spine; unknown species get the dragonfly's.</summary>
        public static BodySpine SpineFor(SpeciesId species)
        {
            switch (species)
            {
                case SpeciesId.Moth:
                    return new BodySpine(new[]
                    {
                        new BodyPeg(new Vector3(0f, -0.01f, -0.24f), 0.03f, 0.03f),
                        new BodyPeg(new Vector3(0f, 0f, -0.15f), 0.07f, 0.065f),
                        new BodyPeg(new Vector3(0f, 0f, -0.02f), 0.075f, 0.07f),
                        new BodyPeg(new Vector3(0f, 0.01f, 0.11f), 0.07f, 0.07f),
                        new BodyPeg(new Vector3(0f, 0.02f, 0.17f), 0.04f, 0.04f),
                        new BodyPeg(new Vector3(0f, 0.02f, 0.22f), 0.055f, 0.055f),
                        new BodyPeg(new Vector3(0f, 0.02f, 0.27f), 0.025f, 0.025f),
                    });
                case SpeciesId.PrayingMantis:
                    return new BodySpine(new[]
                    {
                        new BodyPeg(new Vector3(0f, -0.05f, -1.0f), 0.03f, 0.025f),
                        new BodyPeg(new Vector3(0f, -0.03f, -0.7f), 0.06f, 0.045f),
                        new BodyPeg(new Vector3(0f, -0.02f, -0.4f), 0.065f, 0.045f),
                        new BodyPeg(new Vector3(0f, 0f, -0.2f), 0.06f, 0.045f),
                        new BodyPeg(new Vector3(0f, 0.08f, 0.05f), 0.05f, 0.05f),
                        new BodyPeg(new Vector3(0f, 0.2f, 0.3f), 0.045f, 0.045f),
                        new BodyPeg(new Vector3(0f, 0.3f, 0.48f), 0.04f, 0.04f),
                        new BodyPeg(new Vector3(0f, 0.33f, 0.55f), 0.14f, 0.08f),
                        new BodyPeg(new Vector3(0f, 0.34f, 0.62f), 0.05f, 0.04f),
                    });
                default:
                    return new BodySpine(new[]
                    {
                        new BodyPeg(new Vector3(0f, 0f, -1.3f), 0.025f, 0.025f),
                        new BodyPeg(new Vector3(0f, 0f, -1.0f), 0.035f, 0.035f),
                        new BodyPeg(new Vector3(0f, 0f, -0.6f), 0.038f, 0.038f),
                        new BodyPeg(new Vector3(0f, 0f, -0.25f), 0.05f, 0.05f),
                        new BodyPeg(new Vector3(0f, 0f, -0.05f), 0.11f, 0.11f),
                        new BodyPeg(new Vector3(0f, 0.01f, 0.2f), 0.11f, 0.11f),
                        new BodyPeg(new Vector3(0f, 0.02f, 0.32f), 0.07f, 0.06f),
                        new BodyPeg(new Vector3(0f, 0.02f, 0.45f), 0.15f, 0.11f),
                        new BodyPeg(new Vector3(0f, 0.02f, 0.53f), 0.06f, 0.05f),
                    });
            }
        }

        /// <summary>
        /// A bare starter blueprint for <paramref name="species"/>: just its sculpted spine in the species' body colours,
        /// with no parts, so players start from a clean canvas and add and colour every wing, eye and leg themselves.
        /// </summary>
        public static CreatureBlueprint Create(SpeciesId species) => new CreatureBlueprint(null, species, null);

        /// <summary>The body base colour a fresh <paramref name="species"/> starts with.</summary>
        public static Color32 BaseColorFor(SpeciesId species)
        {
            switch (species)
            {
                case SpeciesId.Moth: return new Color32(150, 120, 86, 255);
                case SpeciesId.PrayingMantis: return new Color32(112, 150, 72, 255);
                default: return new Color32(52, 120, 132, 255);
            }
        }

        /// <summary>The body accent colour a fresh <paramref name="species"/> starts with.</summary>
        public static Color32 AccentColorFor(SpeciesId species)
        {
            switch (species)
            {
                case SpeciesId.Moth: return new Color32(92, 70, 50, 255);
                case SpeciesId.PrayingMantis: return new Color32(176, 196, 104, 255);
                default: return new Color32(32, 58, 74, 255);
            }
        }
    }
}
