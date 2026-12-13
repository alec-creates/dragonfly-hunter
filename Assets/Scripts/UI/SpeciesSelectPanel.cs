using System;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// IMGUI Species Select: one card per <see cref="SpeciesCatalog"/> entry with its role, diet, summary
    /// and life goal. Locked species show their Eco-Point cost and unlock through
    /// <see cref="AccountProgressionService"/>; unlocked species without a marsh body yet show "Coming soon".
    /// Plain C#: whoever needs a pick (joining a marsh, a new lineage) owns one and calls <see cref="Draw"/>.
    /// </summary>
    public sealed class SpeciesSelectPanel
    {
        private const float CardWidth = 250f;
        private const float CardHeight = 270f;

        private GUIStyle title;
        private GUIStyle name;
        private GUIStyle body;
        private GUIStyle box;
        private string message = "";

        /// <summary>
        /// Draws the cards inside <paramref name="area"/>. Returns true on the frame a playable, unlocked
        /// species is picked. Unlocking spends Eco-Points and saves through <paramref name="saveAccount"/>.
        /// <paramref name="current"/> marks the species played last as the default, kept with R.
        /// </summary>
        public bool Draw(Rect area, string heading, AccountProgressionService account, Func<SpeciesId, bool> isPlayable,
                         Action saveAccount, SpeciesId? current, out SpeciesId picked)
        {
            picked = SpeciesId.Dragonfly;
            MakeStyles();
            bool chose = false;

            GUILayout.BeginArea(area, box);
            GUILayout.Label(heading, title);
            GUILayout.Label("Eco-Points: " + account.EcoPoints, body);
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            SpeciesDefinition[] all = SpeciesCatalog.All;
            for (int i = 0; i < all.Length; i++)
            {
                if (DrawCard(all[i], account, isPlayable, saveAccount, current == all[i].Id))
                {
                    picked = all[i].Id;
                    chose = true;
                }
            }
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(message)) GUILayout.Label(message, body);
            GUILayout.EndArea();
            return chose;
        }

        private bool DrawCard(SpeciesDefinition species, AccountProgressionService account, Func<SpeciesId, bool> isPlayable,
                              Action saveAccount, bool isCurrent)
        {
            bool chose = false;
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(CardWidth), GUILayout.Height(CardHeight));
            GUILayout.Label(species.Name, name);
            GUILayout.Label(species.Role + " · " + species.Diet, body);
            GUILayout.Label(species.Summary, body);
            GUILayout.Label("Goal: " + species.LifeGoalSummary, body);
            GUILayout.FlexibleSpace();

            if (!account.IsSpeciesUnlocked(species.Id))
            {
                GUI.enabled = account.CanUnlockSpecies(species.Id);
                if (GUILayout.Button("Unlock (" + species.UnlockCost + " Eco-Points)", GUILayout.Height(36f)))
                {
                    if (account.TryUnlockSpecies(species.Id))
                    {
                        saveAccount();
                        message = species.Name + " unlocked.";
                    }
                }
                GUI.enabled = true;
            }
            else if (!isPlayable(species.Id))
            {
                GUI.enabled = false;
                GUILayout.Button("Coming soon", GUILayout.Height(36f));
                GUI.enabled = true;
            }
            else if (GUILayout.Button(isCurrent ? "Keep " + species.Name + "  (R)" : "Play " + species.Name, GUILayout.Height(36f)))
            {
                chose = true;
            }

            GUILayout.EndVertical();
            return chose;
        }

        private void MakeStyles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
            name = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            body = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(16, 16, 12, 12) };
        }
    }
}
