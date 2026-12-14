using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Screens shared by every scene, drawn over the HUDs: the evolution screen after eggs are laid,
    /// the instar and emergence perk cards, the rare-gene discovery toast, the lineage-over screen after death, and the shield flash.
    /// Created automatically and kept across scene loads. IMGUI so the cards need no scene wiring.
    /// </summary>
    public class RunScreens : MonoBehaviour
    {
        private const float PanelWidth = 860f;
        private const float DiscoveryToastSeconds = 4.5f;
        private const float RareCatchToastSeconds = 2.3f;

        private GUIStyle title;
        private GUIStyle heading;
        private GUIStyle body;
        private GUIStyle quiet;
        private GUIStyle button;
        private GUIStyle bigButton;
        private GUIStyle toastStyle;
        private GUIStyle toastQuietStyle;
        private Vector2 historyScroll;
        private bool listening;
        private string toastText;
        private float toastUntil;
        private bool toastIsFirst;
        private readonly UiNav deathNav = new UiNav();
        private float deathShownAt = -1f;
        private const float CountUpSeconds = 1.2f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("RunScreens");
            go.AddComponent<RunScreens>();
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
            TrackDeathScreen();
            if (listening || !GameSession.Exists) return;
            GameSession.Instance.OnGeneDiscovered += HandleGeneDiscovered;
            listening = true;
        }

        private void OnDestroy()
        {
            if (!listening || !GameSession.Exists) return;
            GameSession.Instance.OnGeneDiscovered -= HandleGeneDiscovered;
            listening = false;
        }

        private void OnGUI()
        {
            if (!GameSession.Exists) return;
            GameSession session = GameSession.Instance;
            if (session.IsTransitioning) return;

            UiTheme.Begin();
            GUI.depth = -50; // above scene HUDs, below the fade
            MakeStyles();

            RunState run = RunState.Instance;
            if (run != null && run.IsDead) DrawLineageOver(session, run);
            else if (session.GenerationComplete) DrawEvolution(session);
            else if (session.MidRunChoiceOpen) DrawMidRunChoice(session);

            if (run != null && Time.unscaledTime - run.LastShieldTime < 1.5f) DrawShieldFlash(run);
            DrawDiscoveryToast();
        }

        // ---------- Evolution ----------

        private void DrawEvolution(GameSession session)
        {
            Dim(0.75f);
            LineageData lineage = session.Lineage;

            GUILayout.BeginArea(new Rect((Screen.width - PanelWidth) / 2f, 30, PanelWidth, Screen.height - 60));
            GUILayout.Label($"Generation {lineage.Generation} complete", title);
            GUILayout.Label("Your eggs are safe in a better pond. Evolve the next generation.", quiet);
            if (!string.IsNullOrEmpty(lineage.InstarPerkId) || !string.IsNullOrEmpty(lineage.EmergencePerkId))
                GUILayout.Label("Instar and emergence perks end when you hatch. They are not lineage mutations.", quiet);
            GUILayout.Space(8);
            GUILayout.Label($"Evolution points: {lineage.EvolutionPoints}", heading);
            LifeReward reward = session.LastLifeReward;
            if (reward.EcoPointsAwarded > 0)
                GUILayout.Label($"Eco-Points +{reward.EcoPointsAwarded}  (total {reward.EcoPointsTotal}), spent on new species", quiet);
            DrawLifeRecap(session);
            GUILayout.Space(6);

            // Body parts
            GUILayout.Label("Body parts", heading);
            foreach (PartDefinition part in EvolutionCatalog.Parts)
            {
                int tier = lineage.TierOf(part.Part);
                int cost = session.NextTierCost(part.Part);

                GUILayout.BeginHorizontal();
                GUILayout.Label(part.Name, body, GUILayout.Width(80));
                GUILayout.Label(Pips(tier), body, GUILayout.Width(90));
                GUILayout.Label(part.Summary, quiet, GUILayout.Width(470));
                if (cost < 0)
                {
                    GUILayout.Label("Max", body, GUILayout.Width(170));
                }
                else
                {
                    GUI.enabled = lineage.EvolutionPoints >= cost;
                    if (GUILayout.Button($"Evolve to {GameSession.Roman(tier + 1)} ({cost} EP)", button, GUILayout.Width(170), GUILayout.Height(32)))
                        session.TryBuyPart(part.Part);
                    GUI.enabled = true;
                }
                GUILayout.EndHorizontal();
            }

            // Mutation
            GUILayout.Space(14);
            if (lineage.PendingOffer.Count > 0)
            {
                GUILayout.Label("Pick one mutation", heading);
                GUILayout.BeginHorizontal();
                foreach (string id in lineage.PendingOffer.ToArray())
                {
                    MutationDefinition m = EvolutionCatalog.GetMutation(id);
                    if (m == null) continue;
                    if (GUILayout.Button($"{m.Name}\n\n{m.Description}", button, GUILayout.Width(276), GUILayout.Height(110)))
                        session.PickMutation(id);
                }
                GUILayout.EndHorizontal();
                DrawReroll(session);
            }
            else
            {
                string latest = lineage.Mutations.Count > 0
                    ? EvolutionCatalog.GetMutation(lineage.Mutations[lineage.Mutations.Count - 1])?.Name
                    : null;
                GUILayout.Label(latest != null ? $"Mutation: {latest}" : "Mutation chosen", heading);
            }

            // Hatch
            GUILayout.Space(14);
            GUI.enabled = session.CanHatch;
            string hatch = session.CanHatch ? "Hatch the next generation  (R)" : "Pick a mutation to hatch";
            if (GUILayout.Button(hatch, bigButton, GUILayout.Height(48))) session.NextGeneration();
            GUI.enabled = true;

            // History
            GUILayout.Space(10);
            DrawGeneCodex(session);
            DrawHistory(lineage, 110);
            GUILayout.EndArea();
        }

        private void DrawReroll(GameSession session)
        {
            GUILayout.Space(8);
            string stock = session.MutationRerolls > 0
                ? $"{session.MutationRerolls} free reroll{(session.MutationRerolls == 1 ? "" : "s")} from the clutch"
                : $"No free rerolls. A reroll costs {GameSession.RerollEpCost} EP.";
            GUILayout.Label(stock, quiet);

            GUI.enabled = session.CanRerollMutations;
            string label = session.MutationRerolls > 0
                ? "Reroll the mutation offer"
                : $"Reroll the mutation offer ({GameSession.RerollEpCost} EP)";
            if (GUILayout.Button(label, button, GUILayout.Height(36))) session.TryRerollMutations();
            GUI.enabled = true;

            bool couldPay = session.MutationRerolls > 0 || session.Lineage.EvolutionPoints >= GameSession.RerollEpCost;
            if (!session.CanRerollMutations && couldPay)
                GUILayout.Label("Every mutation still available is already on this offer.", quiet);
        }

        // ---------- Mid-run perk card ----------

        private void DrawMidRunChoice(GameSession session)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Dim(0.72f);

            bool instar = session.ChoosingInstar;
            GUILayout.BeginArea(new Rect((Screen.width - PanelWidth) / 2f, Screen.height * 0.18f, PanelWidth, Screen.height * 0.7f));
            GUILayout.Label(instar ? "Instar molt" : "Emergence", title);
            GUILayout.Label(instar
                ? "Pick one temporary perk for the rest of this generation. It is not a lineage mutation."
                : "Pick one temporary perk for this flight. It is not a lineage mutation.", quiet);
            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            int count = session.MidRunOffer.Count;
            for (int i = 0; i < count; i++)
            {
                string id = session.MidRunOffer[i];
                MidRunPerks.Definition perk = MidRunPerks.Get(id);
                if (perk == null) continue;
                if (GUILayout.Button($"{i + 1}.  {perk.Name}\n\n{perk.Description}", button, GUILayout.Width(276), GUILayout.Height(120)))
                    session.PickMidRunPerk(id);
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            GUILayout.Label("Click a card, or press 1, 2, or 3.", quiet);
            GUILayout.EndArea();
        }

        // ---------- Death ----------

        /// <summary>
        /// The ended life's score from <see cref="LifeScoreRules"/>: each line, what was banked when the kills landed,
        /// and what was banked now. Nothing is shown when no life was scored (the nymph sandbox).
        /// </summary>
        private void DrawLifeRecap(GameSession session)
        {
            LifeRecord life = session.LastLifeRecord;
            if (life == null) return;
            LifeScoreBreakdown score = session.LastLifeScore;
            GUILayout.Space(6);
            GUILayout.Label($"Life score: {score.RecapTotal} Eco-Points", heading);
            string stage = life.HasStage ? life.HighestStage.ToString() : "-";
            if (life.HasStage && life.HighestInstar > 0) stage += " instar " + life.HighestInstar;
            GUILayout.Label(
                $"Time alive {Mathf.FloorToInt(life.SecondsAlive)}s +{score.TimePoints}     Reached {stage} +{score.StagePoints + score.InstarPoints}     " +
                $"Damage dealt {Mathf.RoundToInt(life.DamageDealt)} +{score.DamageDealtPoints}     Damage taken {Mathf.RoundToInt(life.DamageTaken)} +{score.DamageTakenPoints}     " +
                $"Eggs {life.EggsLaid} +{score.EggPoints}", quiet);
            GUILayout.Label(
                $"Eaten: {life.NpcPreyEaten} wild bugs, {life.PlayerPreyEaten} players, {life.PvpKills} rival {life.Species.ToString().ToLowerInvariant()}s " +
                $"+{score.AlreadyBanked} (banked as they landed)", quiet);
            GUILayout.Label($"Banked now: +{score.BankAtDeath} Eco-Points   (account total {session.Account.EcoPoints})", quiet);
        }

        /// <summary>Starts the Eco-Points count-up when the death card appears and polls its keys while it is up.</summary>
        private void TrackDeathScreen()
        {
            RunState run = RunState.Instance;
            bool dead = run != null && run.IsDead && GameSession.Exists && !GameSession.Instance.IsTransitioning;
            if (!dead)
            {
                deathShownAt = -1f;
                return;
            }
            if (deathShownAt < 0f)
            {
                deathShownAt = Time.unscaledTime;
                deathNav.Reset();
            }
            deathNav.Poll();
        }

        /// <summary>
        /// The death card: how the life ended, the Eco-Points it earned counting up, one line per scoring source,
        /// and the button (or R) that starts a new lineage. The family tree and gene codex stay on the evolution screen.
        /// </summary>
        private void DrawLineageOver(GameSession session, RunState run)
        {
            UiTheme.Dim(0.62f);
            LineageData fallen = session.FallenLineage;
            int completed = fallen != null ? fallen.Generation - 1 : 0;
            LifeRecord life = session.LastLifeRecord;
            LifeScoreBreakdown score = session.LastLifeScore;
            float shownAt = deathShownAt >= 0f ? deathShownAt : Time.unscaledTime;

            float rowHeight = UiTheme.S(38f);
            int rows = life != null ? 6 : 0;
            float width = Mathf.Min(UiTheme.S(640f), Screen.width - UiTheme.S(80f));
            float height = UiTheme.S(40f + 22f + 44f + 30f + 28f) + (life != null ? UiTheme.S(26f + 70f + 16f) + rows * rowHeight + UiTheme.S(28f) : 0f)
                           + UiTheme.S(28f + 50f + 26f + 30f + 46f + 40f);
            height = Mathf.Min(height, Screen.height - UiTheme.S(60f));
            var card = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, UiWidgets.FadeIn(shownAt, 0.3f));
            UiWidgets.Panel(card);
            float pad = UiTheme.S(40f);
            float x = card.x + pad;
            float w = card.width - pad * 2f;
            float y = card.y + pad;

            GUI.Label(new Rect(x, y, w, UiTheme.S(20f)), "LINEAGE ENDED", UiTheme.Small);
            y += UiTheme.S(22f);
            GUI.Label(new Rect(x, y, w, UiTheme.S(40f)), run.DeathCause ?? "You died", UiTheme.Heading);
            y += UiTheme.S(44f);
            GUI.Label(new Rect(x, y, w, UiTheme.S(24f)),
                $"Generations completed {completed}   ·   Best ever {session.BestGeneration}", UiTheme.Muted16);
            y += UiTheme.S(30f);
            UiTheme.Divider(x, y + UiTheme.S(12f), w);
            y += UiTheme.S(28f);

            if (life != null)
            {
                GUI.Label(new Rect(x, y, w, UiTheme.S(20f)), "ECO-POINTS EARNED", UiTheme.Small);
                y += UiTheme.S(26f);
                float t = Mathf.Clamp01((Time.unscaledTime - shownAt - 0.25f) / CountUpSeconds);
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                int shown = Mathf.RoundToInt(score.RecapTotal * eased);
                GUI.Label(new Rect(x - UiTheme.S(2f), y, w, UiTheme.S(70f)), "+" + shown, UiTheme.BigNumber);
                y += UiTheme.S(70f + 16f);

                string stage = life.HasStage ? life.HighestStage.ToString() : "-";
                if (life.HasStage && life.HighestInstar > 0) stage += ", instar " + life.HighestInstar;
                y = RecapRow(x, y, w, rowHeight, "Time alive", Mathf.FloorToInt(life.SecondsAlive) + " s", score.TimePoints);
                y = RecapRow(x, y, w, rowHeight, "Reached", stage, score.StagePoints + score.InstarPoints);
                y = RecapRow(x, y, w, rowHeight, "Damage dealt", Mathf.RoundToInt(life.DamageDealt).ToString(), score.DamageDealtPoints);
                y = RecapRow(x, y, w, rowHeight, "Damage taken", Mathf.RoundToInt(life.DamageTaken).ToString(), score.DamageTakenPoints);
                y = RecapRow(x, y, w, rowHeight, "Eggs laid", life.EggsLaid.ToString(), score.EggPoints);
                y = RecapRow(x, y, w, rowHeight, "Hunts",
                    $"{life.NpcPreyEaten} wild, {life.PlayerPreyEaten} players, {life.PvpKills} rivals", score.AlreadyBanked);
                UiTheme.Divider(x, y + UiTheme.S(12f), w);
                y += UiTheme.S(28f);
            }

            GUI.Label(new Rect(x, y, w, UiTheme.S(24f)), $"Account total  {session.Account.EcoPoints} Eco-Points", UiTheme.Body);
            y += UiTheme.S(28f);
            GUI.Label(new Rect(x, y, w, UiTheme.S(44f)),
                $"Genetic memory +{session.MemoryEarned} (total {session.GeneticMemory}). Your next lineage starts with {session.StartingBonus} bonus EP.",
                UiTheme.Muted16);

            float buttonHeight = UiTheme.S(50f);
            var button = new Rect(x, card.yMax - pad - buttonHeight, w, buttonHeight);
            deathNav.BeginPass();
            bool begin = UiWidgets.Button(deathNav, button, "Begin a new lineage", true, true);
            deathNav.EndPass();
            UiWidgets.KeyCaps(button.xMax - UiTheme.S(48f), button.y + (buttonHeight - UiTheme.S(28f)) * 0.5f, new[] { "R" }, UiTheme.S(28f));
            GUI.color = old;
            if (begin) session.NewLineage();
        }

        /// <summary>One recap line: what it is, what happened, and the points it gave.</summary>
        private static float RecapRow(float x, float y, float width, float height, string label, string detail, int points)
        {
            float labelWidth = width * 0.34f;
            float pointsWidth = UiTheme.S(80f);
            var row = new Rect(x, y, width, height);
            UiTheme.Label(new Rect(row.x, row.y, labelWidth, height), label, RowStyle(TextAnchor.MiddleLeft), UiTheme.Text);
            UiTheme.Label(new Rect(row.x + labelWidth, row.y, width - labelWidth - pointsWidth, height), detail, RowStyle(TextAnchor.MiddleLeft), UiTheme.Muted);
            UiTheme.Label(new Rect(row.xMax - pointsWidth, row.y, pointsWidth, height), "+" + points, RowStyle(TextAnchor.MiddleRight), UiTheme.Text);
            return y + height;
        }

        private static GUIStyle rowLeft;
        private static GUIStyle rowRight;
        private static GUIStyle rowSource;

        private static GUIStyle RowStyle(TextAnchor anchor)
        {
            if (rowSource != UiTheme.Body || rowLeft == null)
            {
                rowSource = UiTheme.Body;
                rowLeft = new GUIStyle(UiTheme.Body) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
                rowRight = new GUIStyle(UiTheme.Body) { alignment = TextAnchor.MiddleRight, wordWrap = false };
            }
            return anchor == TextAnchor.MiddleRight ? rowRight : rowLeft;
        }

        // ---------- Pieces ----------

        private void DrawGeneCodex(GameSession session)
        {
            GUILayout.Label($"Genes Discovered ({session.UnlockedGeneCount} / {session.TotalUnlockableGenes})", heading);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < EvolutionCatalog.Mutations.Length; i++)
            {
                MutationDefinition mutation = EvolutionCatalog.Mutations[i];
                if (!mutation.RequiresUnlock) continue;
                bool unlocked = session.IsGeneUnlocked(mutation.Id);
                GUILayout.Label(unlocked ? mutation.Name : "???", unlocked ? body : quiet, GUILayout.MinWidth(80));
            }
            GUILayout.EndHorizontal();
        }

        private void HandleGeneDiscovered(GeneDiscovery discovery)
        {
            toastIsFirst = discovery.IsFirstDiscovery;
            toastText = discovery.IsFirstDiscovery
                ? $"NEW GENE UNLOCKED: {discovery.GeneName} — added to evolution pool! (+{discovery.BonusEp} EP)"
                : $"RARE CATCH: {discovery.SpeciesName} (+{discovery.BonusEp} EP)";
            toastUntil = Time.unscaledTime + (discovery.IsFirstDiscovery ? DiscoveryToastSeconds : RareCatchToastSeconds);
        }

        private void DrawDiscoveryToast()
        {
            if (string.IsNullOrEmpty(toastText) || Time.unscaledTime >= toastUntil) return;

            float remain = toastUntil - Time.unscaledTime;
            float alpha = remain < 0.45f ? remain / 0.45f : 1f;
            float width = toastIsFirst ? Mathf.Min(940f, Screen.width - 32f) : Mathf.Min(560f, Screen.width - 80f);
            float height = toastIsFirst ? 72f : 40f;
            float x = (Screen.width - width) * 0.5f;
            const float y = 16f;

            int previousDepth = GUI.depth;
            Color previous = GUI.color;
            GUI.depth = -80;

            GUI.color = toastIsFirst
                ? new Color(0.12f, 0.07f, 0.02f, 0.92f * alpha)
                : new Color(0.05f, 0.07f, 0.04f, 0.82f * alpha);
            GUI.DrawTexture(new Rect(x - 3f, y - 3f, width + 6f, height + 6f), Texture2D.whiteTexture);

            GUI.color = toastIsFirst
                ? new Color(1f, 0.78f, 0.22f, 0.96f * alpha)
                : new Color(0.45f, 0.62f, 0.32f, 0.92f * alpha);
            GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);

            GUI.color = toastIsFirst
                ? new Color(0.16f, 0.08f, 0.02f, alpha)
                : new Color(0.95f, 0.98f, 0.9f, alpha);
            GUI.Label(new Rect(x + 16f, y + 4f, width - 32f, height - 8f), toastText, toastIsFirst ? toastStyle : toastQuietStyle);

            GUI.color = previous;
            GUI.depth = previousDepth;
        }

        private void DrawHistory(LineageData lineage, float height)
        {
            if (lineage.History.Count == 0) return;
            GUILayout.Label("Family tree", heading);
            historyScroll = GUILayout.BeginScrollView(historyScroll, GUILayout.Height(height));
            for (int i = lineage.History.Count - 1; i >= 0; i--)
            {
                GenerationRecord r = lineage.History[i];
                string mutation = EvolutionCatalog.GetMutation(r.MutationId)?.Name ?? "no mutation";
                string parts = string.IsNullOrEmpty(r.PartsBought) ? "no upgrades" : r.PartsBought;
                GUILayout.Label($"Gen {r.Generation}:  {mutation}  ·  {parts}", quiet);
            }
            GUILayout.EndScrollView();
        }

        private void DrawShieldFlash(RunState run)
        {
            Color old = GUI.color;
            GUI.color = new Color(0.6f, 0.9f, 1f);
            bool husk = Traits.HasHook(MutationHook.MoltHusk);
            string saved = husk
                ? $"The husk bursts. Predators reel!  ({run.ShieldsLeft} left)"
                : $"Your exoskeleton saved you!  ({run.ShieldsLeft} left)";
            GUI.Label(new Rect(0, Screen.height * 0.25f, Screen.width, 50), saved, title);
            GUI.color = old;
        }

        private static string Pips(int tier)
        {
            string s = "";
            for (int i = 0; i < EvolutionCatalog.MaxTier; i++) s += i < tier ? "[x] " : "[ ] ";
            return s;
        }

        private static void Dim(float alpha)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void MakeStyles()
        {
            title ??= new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            heading ??= new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            body ??= new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            quiet ??= new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, normal = { textColor = new Color(0.85f, 0.85f, 0.85f) } };
            button ??= new GUIStyle(GUI.skin.button) { fontSize = 15, wordWrap = true };
            bigButton ??= new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Bold };
            toastStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
            };
            toastQuietStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
            };
        }
    }
}
