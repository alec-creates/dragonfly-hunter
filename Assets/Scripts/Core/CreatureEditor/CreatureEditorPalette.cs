using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// What the sandbox creature editor offers: every <see cref="PartCatalog"/> part, unlocked, browsable by category,
    /// the body patterns (the <see cref="PartSlot.Coloration"/> parts, painted on the body rather than placed) and a set
    /// of colour swatches for parts and the body.
    /// </summary>
    public static class CreatureEditorPalette
    {
        /// <summary>Placeable part tabs in the order they are shown (Coloration is the body pattern picker instead).</summary>
        public static readonly PartSlot[] Categories =
        {
            PartSlot.Wings, PartSlot.Eyes, PartSlot.Mouth, PartSlot.Forelegs, PartSlot.Abdomen,
        };

        /// <summary>Quick colours for the part and body colour pickers.</summary>
        public static readonly Color32[] Swatches =
        {
            new Color32(232, 226, 210, 255), new Color32(40, 38, 36, 255), new Color32(52, 120, 132, 255), new Color32(32, 58, 74, 255),
            new Color32(150, 120, 86, 255), new Color32(92, 70, 50, 255), new Color32(112, 150, 72, 255), new Color32(176, 196, 104, 255),
            new Color32(214, 160, 60, 255), new Color32(196, 84, 52, 255), new Color32(150, 44, 60, 255), new Color32(110, 70, 150, 255),
            new Color32(70, 110, 190, 255), new Color32(120, 196, 210, 255), new Color32(236, 206, 110, 255), new Color32(244, 244, 236, 255),
        };

        /// <summary>The tab label for a category ("Patterns" for <see cref="PartSlot.Coloration"/>).</summary>
        public static string CategoryLabel(PartSlot slot) => slot == PartSlot.Coloration ? "Patterns" : slot.ToString();

        /// <summary>
        /// Fills <paramref name="into"/> with the body pattern choices: <see cref="CreatureBodyPattern.PlainId"/> first,
        /// then every <see cref="PartSlot.Coloration"/> part id in catalog order.
        /// </summary>
        public static void Patterns(List<string> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            into.Add(CreatureBodyPattern.PlainId);
            for (int i = 0; i < PartCatalog.All.Length; i++)
                if (PartCatalog.All[i].Slot == PartSlot.Coloration) into.Add(PartCatalog.All[i].Id);
        }

        /// <summary>Fills <paramref name="into"/> with every part in <paramref name="slot"/>, all species, in catalog order.</summary>
        public static void PartsIn(PartSlot slot, List<CatalogPart> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            for (int i = 0; i < PartCatalog.All.Length; i++)
                if (PartCatalog.All[i].Slot == slot) into.Add(PartCatalog.All[i]);
        }
    }
}
