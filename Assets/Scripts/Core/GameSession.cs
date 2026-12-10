using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Lives across scene loads and owns the run as a whole: the lineage (generation, banked EP,
    /// body part tiers, mutations, history), the moves between phases (molt, lay eggs, death),
    /// evolution between generations, and saving. Each scene's <see cref="RunState"/> handles
    /// moment-to-moment counters. Created automatically before the first scene loads, so any
    /// scene can be played directly. The end and evolution screens are drawn by UI.RunScreens.
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        public const string NymphScene = "NymphTest";
        public const string AdultScene = "MarshRun";

        /// <summary>Genetic memory earned per generation completed when a lineage ends.</summary>
        public const int MemoryPerGeneration = 5;
        /// <summary>The most bonus EP a new lineage can start with.</summary>
        public const int MaxStartingBonus = 50;
        public const int MutationChoices = 3;

        private const float FadeSeconds = 0.6f;

        private static GameSession instance;

        public static GameSession Instance
        {
            get
            {
                if (instance == null) new GameObject("GameSession").AddComponent<GameSession>();
                return instance;
            }
        }

        /// <summary>True once the session exists. Checking this never creates one.</summary>
        public static bool Exists => instance != null;

        private SaveData save;

        public LineageData Lineage => save.Lineage;
        public int Generation => Lineage.Generation;
        public int EvolutionPoints => Lineage.EvolutionPoints;
        public bool GenerationComplete => Lineage.AwaitingEvolution;
        public bool IsTransitioning { get; private set; }
        public int GeneticMemory => save.GeneticMemory;
        public int BestGeneration => save.BestGeneration;
        public int StartingBonus => Mathf.Min(save.GeneticMemory, MaxStartingBonus);

        /// <summary>The lineage that just died, kept for the summary screen.</summary>
        public LineageData FallenLineage { get; private set; }
        public int MemoryEarned { get; private set; }

        /// <summary>The next generation can hatch once the mutation is picked.</summary>
        public bool CanHatch => GenerationComplete && Lineage.PendingOffer.Count == 0;

        private float fade;
        private string fadeText;
        private GUIStyle big;

        // BeforeSceneLoad so the loaded lineage is ready when the first scene's RunState wakes up.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap() => _ = Instance;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
            save = SaveSystem.Load();
        }

        // ---------- Phase changes ----------

        /// <summary>Nymph is grown and in the reeds: climb out and become an adult.</summary>
        public void Molt()
        {
            if (IsTransitioning) return;
            BankEvolutionPoints();
            Persist();
            StartCoroutine(LoadWithFade(AdultScene, "Molting..."));
        }

        /// <summary>Eggs laid in the better pond: bank EP, roll the mutation offer, open the evolution screen.</summary>
        public void CompleteGeneration()
        {
            if (GenerationComplete) return;
            BankEvolutionPoints();
            Lineage.AwaitingEvolution = true;
            Lineage.PartsBoughtThisGeneration = "";
            Lineage.PendingOffer = RollMutationOffer();
            if (Generation > save.BestGeneration) save.BestGeneration = Generation;
            Persist();
        }

        public void NextGeneration()
        {
            if (IsTransitioning || !CanHatch) return;
            RecordGeneration();
            Lineage.AwaitingEvolution = false;
            Lineage.Generation++;
            Persist();
            StartCoroutine(LoadWithFade(NymphScene, $"Generation {Generation} hatches"));
        }

        /// <summary>Called by RunState when the player dies. Ends the lineage and banks genetic memory.</summary>
        public void OnPlayerDied()
        {
            BankEvolutionPoints();
            FallenLineage = Lineage;
            MemoryEarned = (Lineage.Generation - 1) * MemoryPerGeneration + Lineage.EvolutionPoints / 10;
            save.GeneticMemory += MemoryEarned;
            save.Lineage = new LineageData { EvolutionPoints = StartingBonus };
            Persist();
        }

        /// <summary>Start over at generation 1 after a death.</summary>
        public void NewLineage()
        {
            if (IsTransitioning) return;
            FallenLineage = null;
            StartCoroutine(LoadWithFade(NymphScene, "A new lineage begins"));
        }

        // ---------- Evolution ----------

        public int NextTierCost(BodyPart part)
        {
            int tier = Lineage.TierOf(part);
            return tier >= EvolutionCatalog.MaxTier ? -1 : EvolutionCatalog.GetPart(part).TierCosts[tier];
        }

        public bool TryBuyPart(BodyPart part)
        {
            if (!GenerationComplete) return false;
            int cost = NextTierCost(part);
            if (cost < 0 || Lineage.EvolutionPoints < cost) return false;

            Lineage.EvolutionPoints -= cost;
            Lineage.PartTiers[(int)part]++;
            string bought = $"{EvolutionCatalog.GetPart(part).Name} {Roman(Lineage.TierOf(part))}";
            Lineage.PartsBoughtThisGeneration = string.IsNullOrEmpty(Lineage.PartsBoughtThisGeneration)
                ? bought
                : Lineage.PartsBoughtThisGeneration + ", " + bought;
            Persist();
            return true;
        }

        public void PickMutation(string id)
        {
            if (!GenerationComplete || !Lineage.PendingOffer.Contains(id)) return;
            Lineage.Mutations.Add(id);
            Lineage.PendingOffer.Clear();
            Persist();
        }

        /// <summary>Writes this generation into the history. Called when hatching so late part purchases count.</summary>
        private void RecordGeneration()
        {
            string mutation = Lineage.Mutations.Count > 0 ? Lineage.Mutations[Lineage.Mutations.Count - 1] : null;
            Lineage.History.Add(new GenerationRecord
            {
                Generation = Lineage.Generation,
                MutationId = mutation,
                PartsBought = Lineage.PartsBoughtThisGeneration,
            });
        }

        private List<string> RollMutationOffer()
        {
            var pool = new List<string>();
            foreach (MutationDefinition m in EvolutionCatalog.Mutations) pool.Add(m.Id);

            var offer = new List<string>();
            for (int i = 0; i < MutationChoices && pool.Count > 0; i++)
            {
                int pick = Random.Range(0, pool.Count);
                offer.Add(pool[pick]);
                pool.RemoveAt(pick);
            }
            return offer;
        }

        public static string Roman(int n) => n switch { 1 => "I", 2 => "II", 3 => "III", _ => n.ToString() };

        // ---------- Saving ----------

        private void BankEvolutionPoints()
        {
            if (RunState.Instance != null) Lineage.EvolutionPoints = RunState.Instance.EvolutionPoints;
        }

        private void Persist() => SaveSystem.Save(save);

        /// <summary>Wipes everything, including genetic memory. Used by the editor menu.</summary>
        public void ResetAllProgress()
        {
            save = new SaveData();
            FallenLineage = null;
            Persist();
        }

        private void Update()
        {
            if (IsTransitioning || !CommonInput.RestartPressed) return;

            RunState run = RunState.Instance;
            if (run != null && run.IsDead) NewLineage();
            else if (CanHatch) NextGeneration();
        }

        // ---------- Fades ----------

        private IEnumerator LoadWithFade(string scene, string text)
        {
            IsTransitioning = true;
            fadeText = text;
            Time.timeScale = 1f;

            for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
            {
                fade = t / FadeSeconds;
                yield return null;
            }
            fade = 1f;

            AsyncOperation load = SceneManager.LoadSceneAsync(scene);
            while (load != null && !load.isDone) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);

            for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
            {
                fade = 1f - t / FadeSeconds;
                yield return null;
            }
            fade = 0f;
            fadeText = null;
            IsTransitioning = false;
        }

        private void OnGUI()
        {
            if (fade <= 0f) return;

            // Lowest depth draws on top of every other OnGUI.
            GUI.depth = -100;
            big ??= new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            if (!string.IsNullOrEmpty(fadeText))
            {
                GUI.color = new Color(1f, 1f, 1f, fade);
                GUI.Label(new Rect(0, Screen.height * 0.4f, Screen.width, 60), fadeText, big);
            }
            GUI.color = old;
        }
    }
}
