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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("RunScreens");
            go.AddComponent<RunScreens>();
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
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

        private void DrawLineageOver(GameSession session, RunState run)
        {
            Dim(0.7f);
            LineageData fallen = session.FallenLineage;
            int completed = fallen != null ? fallen.Generation - 1 : 0;

            GUILayout.BeginArea(new Rect((Screen.width - PanelWidth) / 2f, Screen.height * 0.18f, PanelWidth, Screen.height * 0.75f));
            GUILayout.Label(run.DeathCause ?? "You died", title);
            GUILayout.Label($"Your lineage ends. Generations completed: {completed}.   Best ever: {session.BestGeneration}", body);
            GUILayout.Space(8);
            GUILayout.Label($"Genetic memory +{session.MemoryEarned}  (total {session.GeneticMemory})", heading);
            GUILayout.Label($"Your next lineage starts with {session.StartingBonus} bonus EP.", quiet);
            DrawLifeRecap(session);
            GUILayout.Space(8);
            DrawGeneCodex(session);
            GUILayout.Space(8);
            if (GUILayout.Button("Begin a new lineage  (R)", bigButton, GUILayout.Height(48))) session.NewLineage();
            GUILayout.Space(10);
            if (fallen != null) DrawHistory(fallen, 140);
            GUILayout.EndArea();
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
