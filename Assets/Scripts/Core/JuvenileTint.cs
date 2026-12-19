using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Colours a juvenile in its lineage's Adult Blueprint, so the larva already looks like the creature it molts into:
    /// the body's main material takes the blueprint's <see cref="CreatureBlueprint.BodyBaseColor"/> and every other
    /// material (a head, a jaw) its <see cref="CreatureBlueprint.BodyAccentColor"/>. Also packs the two colours into one
    /// number for the network copy others see. Data and maths only.
    /// </summary>
    public static class JuvenileTint
    {
        /// <summary>No tint: the juvenile keeps its species' own colours (the default model is worn).</summary>
        public const ulong None = 0;

        /// <summary>
        /// Which renderers take the accent colour. <paramref name="materialKeys"/> names each renderer's original
        /// material (any id); the material most renderers share is the body (base colour), ties going to the first
        /// renderer's, and the rest are accents. <paramref name="accent"/> is cleared and filled in the same order.
        /// </summary>
        public static void Roles(IReadOnlyList<int> materialKeys, List<bool> accent)
        {
            accent.Clear();
            if (materialKeys == null || materialKeys.Count == 0) return;
            int body = materialKeys[0];
            int best = 0;
            for (int i = 0; i < materialKeys.Count; i++)
            {
                int count = 0;
                for (int j = 0; j < materialKeys.Count; j++)
                    if (materialKeys[j] == materialKeys[i]) count++;
                if (count > best)
                {
                    best = count;
                    body = materialKeys[i];
                }
            }
            for (int i = 0; i < materialKeys.Count; i++) accent.Add(materialKeys[i] != body);
        }

        /// <summary>Both colours in one number, fully opaque, so a tinted juvenile is never <see cref="None"/>.</summary>
        public static ulong Pack(Color32 baseColor, Color32 accentColor) => (ulong)Rgb(accentColor) << 32 | Rgb(baseColor);

        /// <summary>The colours <see cref="Pack"/> stored. False for <see cref="None"/>.</summary>
        public static bool TryUnpack(ulong packed, out Color32 baseColor, out Color32 accentColor)
        {
            baseColor = Color(packed & 0xFFFFFFFFu);
            accentColor = Color(packed >> 32);
            return packed != None;
        }

        private static uint Rgb(Color32 c) => 0xFF000000u | (uint)c.r << 16 | (uint)c.g << 8 | c.b;

        private static Color32 Color(ulong rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
