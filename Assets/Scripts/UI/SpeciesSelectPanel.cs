using System;
using System.Collections.Generic;
using System.Text;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Species Select as a row of cards, one per <see cref="SpeciesCatalog"/> entry: the species' silhouette (rendered
    /// from its model by the main menu builder into Resources/UI/Species), name, role and diet, and a short summary.
    /// Locked species show their Eco-Point cost and unlock through <see cref="AccountProgressionService"/>;
    /// unlocked species without a marsh body yet show "Coming soon".
    /// Plain C#: whoever needs a pick (a new lineage) owns one and calls <see cref="Draw"/> from OnGUI.
    /// </summary>
    public sealed class SpeciesSelectPanel
    {
        private const float CardWidth = 320f;
        private const float CardHeight = 470f;
        private const float CardGap = 20f;
        private const float ArtHeight = 170f;

        private static readonly Dictionary<SpeciesId, Texture2D> art = new Dictionary<SpeciesId, Texture2D>();
        private string message = "";

        /// <summary>
        /// Draws the cards centred on screen. Returns true on the frame a playable, unlocked species is picked.
        /// Unlocking spends Eco-Points and saves through <paramref name="saveAccount"/>.
        /// <paramref name="current"/> marks the species played last as the default, kept with R.
        /// </summary>
        public bool Draw(UiNav nav, string heading, AccountProgressionService account, Func<SpeciesId, bool> isPlayable,
                         Action saveAccount, SpeciesId? current, out SpeciesId picked)
        {
            picked = SpeciesId.Dragonfly;
            bool chose = false;
            SpeciesDefinition[] all = SpeciesCatalog.All;

            float cardWidth = UiTheme.S(CardWidth);
            float cardHeight = UiTheme.S(CardHeight);
            float gap = UiTheme.S(CardGap);
            float rowWidth = all.Length * cardWidth + (all.Length - 1) * gap;
            float blockHeight = UiTheme.S(76f) + cardHeight + UiTheme.S(48f);
            float x = (Screen.width - rowWidth) * 0.5f;
            float y = Mathf.Max(UiTheme.S(40f), (Screen.height - blockHeight) * 0.5f);

            GUI.Label(new Rect(x, y, rowWidth, UiTheme.S(40f)), heading, UiTheme.Heading);
            UiTheme.Label(new Rect(x, y + UiTheme.S(10f), rowWidth, UiTheme.S(30f)), "Eco-Points  " + account.EcoPoints, UiTheme.BodyRight, UiTheme.Muted);
            y += UiTheme.S(76f);

            nav.BeginPass();
            for (int i = 0; i < all.Length; i++)
            {
                var card = new Rect(x + i * (cardWidth + gap), y, cardWidth, cardHeight);
                if (DrawCard(nav, card, all[i], account, isPlayable, saveAccount, current == all[i].Id, all.Length))
                {
                    picked = all[i].Id;
                    chose = true;
                }
            }
            nav.EndPass();

            string footer = !string.IsNullOrEmpty(message) ? message
                : current.HasValue ? "Press R to keep your last species." : "";
            if (footer.Length > 0)
                GUI.Label(new Rect(x, y + cardHeight + UiTheme.S(20f), rowWidth, UiTheme.S(24f)), footer, UiTheme.Muted16);
            return chose;
        }

        private bool DrawCard(UiNav nav, Rect card, SpeciesDefinition species, AccountProgressionService account,
                              Func<SpeciesId, bool> isPlayable, Action saveAccount, bool isCurrent, int cardCount)
        {
            bool unlocked = account.IsSpeciesUnlocked(species.Id);
            bool playable = unlocked && isPlayable(species.Id);
            UiTheme.Fill(card, UiTheme.PanelSolid, UiTheme.S(12f), isCurrent ? UiTheme.LineStrong : UiTheme.Line);

            float pad = UiTheme.S(24f);
            var artRect = new Rect(card.x + 1f, card.y + 1f, card.width - 2f, UiTheme.S(ArtHeight));
            UiTheme.Fill(artRect, UiTheme.Ink, UiTheme.S(11f));
            Texture2D silhouette = Art(species.Id);
            if (silhouette != null && Event.current.type == EventType.Repaint)
            {
                var inner = new Rect(artRect.x + pad, artRect.y + UiTheme.S(18f), artRect.width - pad * 2f, artRect.height - UiTheme.S(36f));
                Color tint = playable ? UiTheme.Text : UiTheme.Faint;
                GUI.DrawTexture(inner, silhouette, ScaleMode.ScaleToFit, true, 0f, tint * GUI.color, 0f, 0f);
            }
            if (isCurrent)
                GUI.Label(new Rect(artRect.x + UiTheme.S(16f), artRect.y + UiTheme.S(14f), artRect.width, UiTheme.S(20f)), "LAST PLAYED", UiTheme.Eyebrow);

            float x = card.x + pad;
            float width = card.width - pad * 2f;
            float y = artRect.yMax + UiTheme.S(22f);
            GUI.Label(new Rect(x, y, width, UiTheme.S(30f)), species.Name, UiTheme.Subheading);
            y += UiTheme.S(32f);
            GUI.Label(new Rect(x, y, width, UiTheme.S(20f)), Words(species.Role.ToString()), UiTheme.Small);
            y += UiTheme.S(20f);
            GUI.Label(new Rect(x, y, width, UiTheme.S(20f)), Diet(species.Diet), UiTheme.Small);
            y += UiTheme.S(32f);
            float summaryHeight = UiTheme.Height(UiTheme.Muted16, species.Summary, width);
            GUI.Label(new Rect(x, y, width, summaryHeight), species.Summary, UiTheme.Muted16);

            float buttonHeight = UiTheme.S(46f);
            var button = new Rect(x, card.yMax - pad - buttonHeight, width, buttonHeight);
            // Left and right walk between the cards (the button is the card's focus point).
            int id = nav.NextId;
            int side = nav.Horizontal(id);
            if (side != 0) nav.SetFocus(Mathf.Clamp(id + side, 0, cardCount - 1));

            if (!unlocked)
            {
                bool affordable = account.CanUnlockSpecies(species.Id);
                if (UiWidgets.Button(nav, button, "Unlock  ·  " + species.UnlockCost + " Eco-Points", affordable) &&
                    account.TryUnlockSpecies(species.Id))
                {
                    saveAccount();
                    message = species.Name + " unlocked.";
                }
                return false;
            }
            if (!playable)
            {
                UiWidgets.Button(nav, button, "Coming soon", false);
                return false;
            }
            return UiWidgets.Button(nav, button, isCurrent ? "Keep " + species.Name : "Play " + species.Name, true, true);
        }

        private static Texture2D Art(SpeciesId species)
        {
            if (art.TryGetValue(species, out Texture2D tex) && tex != null) return tex;
            tex = Resources.Load<Texture2D>("UI/Species/" + species);
            art[species] = tex;
            return tex;
        }

        /// <summary>"AerialPredator" becomes "Aerial predator".</summary>
        private static string Words(string name)
        {
            var text = new StringBuilder(name.Length + 4);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (i > 0 && char.IsUpper(c))
                {
                    text.Append(' ');
                    c = char.ToLowerInvariant(c);
                }
                text.Append(c);
            }
            return text.ToString();
        }

        private static string Diet(DietType diet)
        {
            if ((diet & DietType.NectarPollen) != 0) return "Feeds on nectar and pollen";
            if ((diet & DietType.PlayerBugs) != 0) return "Hunts bugs and other players";
            if ((diet & DietType.SmallPrey) != 0) return "Hunts small prey";
            return Words(diet.ToString());
        }
    }
}
