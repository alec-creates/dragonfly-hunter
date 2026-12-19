using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The juvenile camera's land view (the moth larva's grass, the mantis nymph's reeds, the nymph above water): a crisp
    /// top-down framing close enough to read the juvenile, the food around it and rival juveniles, instead of the old
    /// 14 m up / 8 m back (about 16 m away). Under water the camera uses <see cref="UnderwaterView"/>. Data and maths only.
    /// </summary>
    public static class JuvenileView
    {
        /// <summary>Default metres the camera sits above the juvenile.</summary>
        public const float DefaultHeight = 9f;

        /// <summary>Default metres the camera sits behind (-Z) the juvenile.</summary>
        public const float DefaultDistanceBehind = 4.5f;

        /// <summary>
        /// Metres above the mantis nymph. It is a few centimetres long and hunts springtails under a metre away, so the
        /// 9 m pond framing left the nymph, the reeds and its prey as specks; about 3.6 m away they read clearly.
        /// </summary>
        public const float MantisNymphHeight = 3.2f;

        /// <summary>Metres behind the mantis nymph.</summary>
        public const float MantisNymphDistanceBehind = 1.6f;

        /// <summary>Metres above <paramref name="species"/>' juvenile on land: the mantis nymph close, the others the default.</summary>
        public static float HeightFor(SpeciesId species) => species == SpeciesId.PrayingMantis ? MantisNymphHeight : DefaultHeight;

        /// <summary>Metres behind <paramref name="species"/>' juvenile on land.</summary>
        public static float DistanceBehindFor(SpeciesId species) =>
            species == SpeciesId.PrayingMantis ? MantisNymphDistanceBehind : DefaultDistanceBehind;

        /// <summary>The camera's offset from its target: up and behind, so it keeps facing +Z and controls stay put.</summary>
        public static Vector3 Offset(float height, float distanceBehind) => new Vector3(0f, height, -distanceBehind);

        /// <summary>Metres from the camera to the juvenile.</summary>
        public static float Distance(float height, float distanceBehind) => Offset(height, distanceBehind).magnitude;

        /// <summary>Degrees below the horizon the camera looks down at the juvenile.</summary>
        public static float Pitch(float height, float distanceBehind) => Mathf.Atan2(height, distanceBehind) * Mathf.Rad2Deg;
    }
}
