using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Lives across scene loads and owns the run as a whole: which generation you are on, the
    /// evolution points banked so far, and the moves between phases (molt, lay eggs, death).
    /// Each scene's <see cref="RunState"/> handles the moment-to-moment counters.
    /// Created automatically on startup, so any scene can be played directly.
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        public const string NymphScene = "NymphTest";
        public const string AdultScene = "MarshRun";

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

        public int Generation { get; private set; } = 1;
        public int EvolutionPoints { get; private set; }
        public bool GenerationComplete { get; private set; }
        public bool IsTransitioning { get; private set; }

        private float fade;
        private string fadeText;
        private GUIStyle big;
        private GUIStyle sub;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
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
        }

        /// <summary>Nymph is grown and in the reeds: climb out and become an adult.</summary>
        public void Molt()
        {
            if (IsTransitioning) return;
            BankEvolutionPoints();
            StartCoroutine(LoadWithFade(AdultScene, "Molting..."));
        }

        /// <summary>Eggs laid in the better pond. The run pauses on the summary screen.</summary>
        public void CompleteGeneration()
        {
            if (GenerationComplete) return;
            BankEvolutionPoints();
            GenerationComplete = true;
        }

        public void NextGeneration()
        {
            if (IsTransitioning) return;
            GenerationComplete = false;
            Generation++;
            StartCoroutine(LoadWithFade(NymphScene, $"Generation {Generation} hatches"));
        }

        /// <summary>Death ends the lineage: back to generation 1 with nothing banked.</summary>
        public void NewLineage()
        {
            if (IsTransitioning) return;
            Generation = 1;
            EvolutionPoints = 0;
            GenerationComplete = false;
            StartCoroutine(LoadWithFade(NymphScene, "A new lineage begins"));
        }

        private void BankEvolutionPoints()
        {
            if (RunState.Instance != null) EvolutionPoints = RunState.Instance.EvolutionPoints;
        }

        private void Update()
        {
            if (IsTransitioning || !CommonInput.RestartPressed) return;

            RunState run = RunState.Instance;
            if (run != null && run.IsDead) NewLineage();
            else if (GenerationComplete) NextGeneration();
        }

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
            big ??= new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            sub ??= new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };

            // Draw on top of the scene HUDs.
            GUI.depth = -100;

            Rect title = new Rect(0, Screen.height * 0.32f, Screen.width, 60);
            Rect line1 = new Rect(0, Screen.height * 0.32f + 64, Screen.width, 34);
            Rect line2 = new Rect(0, Screen.height * 0.32f + 100, Screen.width, 34);

            RunState run = RunState.Instance;
            if (!IsTransitioning && run != null && run.IsDead)
            {
                Dim(0.55f);
                GUI.Label(title, run.DeathCause ?? "You died", big);
                GUI.Label(line1, $"Your lineage ends after {Generation} generation{(Generation == 1 ? "" : "s")}.", sub);
                GUI.Label(line2, "Press R (or Start) to begin a new lineage", sub);
            }
            else if (!IsTransitioning && GenerationComplete)
            {
                Dim(0.55f);
                GUI.Label(title, $"Generation {Generation} complete", big);
                GUI.Label(line1, $"Eggs laid in a better pond. Evolution points: {EvolutionPoints}", sub);
                GUI.Label(line2, "Press R (or Start) to hatch the next generation", sub);
            }

            if (fade > 0f)
            {
                Dim(fade);
                if (!string.IsNullOrEmpty(fadeText))
                {
                    Color old = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, fade);
                    GUI.Label(title, fadeText, big);
                    GUI.color = old;
                }
            }
        }

        private static void Dim(float alpha)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
