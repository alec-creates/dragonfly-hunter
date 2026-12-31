using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Placeholder HUD for the adult phase: crosshair, catches and growth, and, when the scene has them, the hunger
    /// bar, an Apex Elder's marker for the better pond and egg-laying prompt, and a warning when a bird dives. Stamina and perching are
    /// <see cref="StaminaHUD"/>'s. IMGUI so it needs no Canvas setup.
    /// </summary>
    public class FlightHUD : MonoBehaviour
    {
        private DragonflyController dragonfly;
        private DragonflyCatcher catcher;
        private InterceptAssist assist;
        private DragonflyHunger hunger;
        private CompoundEyeFocus focus;
        private GoalPond goal;
        private BirdPredator[] birds = new BirdPredator[0];
        private Camera cam;

        private GUIStyle label;
        private GUIStyle centre;
        private GUIStyle warning;
        private float birdRefreshTimer;

        private void Start()
        {
            if (dragonfly == null) Bind(FindAnyObjectByType<DragonflyController>(FindObjectsInactive.Include));
            goal = FindAnyObjectByType<GoalPond>();
            cam = Camera.main;
        }

        /// <summary>Shows this dragonfly's numbers. Called again when a network player takes over.</summary>
        public void Bind(DragonflyController target)
        {
            dragonfly = target;
            catcher = target != null ? target.GetComponent<DragonflyCatcher>() : null;
            assist = target != null ? target.GetComponent<InterceptAssist>() : null;
            hunger = target != null ? target.GetComponent<DragonflyHunger>() : null;
            focus = target != null ? CompoundEyeFocus.Ensure(target.gameObject) : null;
        }

        private void Update()
        {
            // Birds are spawned at run time and replaced when a network session starts or ends.
            birdRefreshTimer -= Time.unscaledDeltaTime;
            if (birdRefreshTimer > 0f) return;
            birds = FindObjectsByType<BirdPredator>();
            birdRefreshTimer = 0.5f;
        }

        private void OnGUI()
        {
            UiTheme.Begin();
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 20 };
            centre ??= new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
            warning ??= new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

            Color old = GUI.color;

            // Crosshair: gold when a target is locked.
            GUI.color = assist != null && assist.CurrentTarget != null ? new Color(1f, 0.85f, 0.2f) : Color.white;
            GUI.Label(new Rect(Screen.width / 2f - 20, Screen.height / 2f - 20, 40, 40), "+", centre);
            GUI.color = old;

            // Top-left stats.
            float y = 16;
            if (GameSession.Exists)
            {
                GUI.Label(new Rect(20, y, 400, 30), $"Generation {GameSession.Instance.Generation}", label);
                y += 28;
            }
            if (catcher != null)
            {
                bool laying = goal != null && goal.IsPlayerGrown;
                string quota = laying ? $" / {goal.FliesNeeded}" : "";
                GUI.Label(new Rect(20, y, 400, 30), $"Flies caught: {catcher.CatchCount}{quota}", label);
                y += 28;
                if (laying && goal.WellFed)
                {
                    GUI.Label(new Rect(20, y, 920, 30), WellFedLine(), label);
                    y += 28;
                }
            }
            DrawThermalGlide(ref y);
            if (hunger != null)
            {
                Color food = hunger.Normalized < 0.25f ? new Color(1f, 0.3f, 0.2f) : new Color(0.95f, 0.65f, 0.2f);
                DrawBar(new Rect(20, y, 220, 16), hunger.Normalized, food);
                GUI.Label(new Rect(248, y - 5, 120, 26), "Food");
                y += 24;
            }
            DrawGrowth(ref y);
            if (focus != null && focus.JustRefused)
                GUI.Label(new Rect(0, Screen.height * 0.5f + UiTheme.S(68f), Screen.width, 34), "Too tired to intercept", centre);

            DrawGoal();
            DrawBirdWarning();
            DrawBirdsStirred();

            DrawQuickTestBadge(label);

            if (!GameSession.GameplayPaused && Cursor.lockState != CursorLockMode.Locked)
                GUI.Label(new Rect(0, Screen.height - 50, Screen.width, 40), "Click to capture the mouse", centre);
        }

        private void DrawGoal()
        {
            if (goal == null || !goal.IsPlayerGrown || dragonfly == null || cam == null) return;

            if (goal.PlayerInside && !goal.EggsLaid && !goal.WellFed)
            {
                int left = goal.FliesNeeded - goal.FliesEaten;
                GUI.Label(new Rect(0, Screen.height * 0.68f, Screen.width, 34),
                    $"Too hungry to lay eggs. Catch {left} more fl{(left == 1 ? "y" : "ies")}.", centre);
                return;
            }

            if (goal.PlayerInside && !goal.EggsLaid)
            {
                GUI.Label(new Rect(0, Screen.height * 0.68f, Screen.width, 34), "Hold E (or Y) to lay your eggs", centre);
                DrawBar(new Rect(Screen.width / 2f - 150, Screen.height * 0.68f + 38, 300, 14), goal.Progress, new Color(0.4f, 0.9f, 0.9f));
                return;
            }

            float distance = Vector3.Distance(dragonfly.transform.position, goal.transform.position);
            Vector3 sp = cam.WorldToScreenPoint(goal.transform.position + Vector3.up * 4f);
            string fed = goal.WellFed ? "" : $"  (eat {goal.FliesNeeded - goal.FliesEaten} more first)";
            string text = $"Better pond  {distance:0} m{fed}";

            if (sp.z > 0f)
            {
                // IMGUI's y runs top to bottom; screen space runs bottom to top.
                float x = Mathf.Clamp(sp.x, 120, Screen.width - 120);
                float gy = Mathf.Clamp(Screen.height - sp.y, 60, Screen.height - 60);
                GUI.Label(new Rect(x - 120, gy - 15, 240, 30), "[ " + text + " ]", centre);
            }
            else
            {
                GUI.Label(new Rect(0, Screen.height - 90, Screen.width, 30), text + " (behind you)", centre);
            }
        }

        private void DrawBirdWarning()
        {
            foreach (BirdPredator bird in birds)
            {
                if (bird == null || !bird.IsDiving) continue;
                bool flash = Mathf.Repeat(Time.unscaledTime * 4f, 1f) < 0.6f;
                if (!flash) return;
                Color old = GUI.color;
                GUI.color = new Color(1f, 0.25f, 0.2f);
                GUI.Label(new Rect(0, 70, Screen.width, 40), "BIRD DIVING - DART!", warning);
                GUI.color = old;
                return;
            }
        }

        private string WellFedLine()
        {
            int extra = ClutchBonus.ExtraFlies(catcher.CatchCount, goal.FliesNeeded);
            if (extra <= 0) return "Well fed: lay your eggs at the better pond";
            return $"Well fed · {BirdMood(extra)}";
        }

        private static string BirdMood(int extra)
        {
            if (extra >= 4) return "birds furious";
            if (extra >= 2) return "birds hunting harder";
            return "birds growing restless";
        }

        private void DrawThermalGlide(ref float y)
        {
            if (dragonfly == null || !dragonfly.IsGliding || !Traits.HasHook(MutationHook.ThermalGlide)) return;
            GUI.Label(new Rect(20, y, 400, 26), "Thermal glide", label);
            y += 24;
        }

        private void DrawGrowth(ref float y)
        {
            LifeProgress life = LifeGrowth.LocalAdultLife;
            if (life == null) return;
            DrawBar(new Rect(20, y, 220, 6), life.Growth.Progress, UiTheme.Accent);
            GUI.Label(new Rect(248, y - 10, 160, 26), GrowthLifecycle.NameOf(life.Growth.Stage));
            y += 20;
        }

        private void DrawBirdsStirred()
        {
            if (goal == null || catcher == null || !goal.WellFed) return;
            if (AnyBirdDiving()) return;
            int extra = ClutchBonus.ExtraFlies(catcher.CatchCount, goal.FliesNeeded);
            if (extra <= 0) return;
            if (RunState.Instance == null || !RunState.Instance.FeedbackFresh(ThreatBeat.ClutchHeat, 0.9f)) return;

            Color old = GUI.color;
            GUI.color = new Color(1f, 0.45f, 0.2f);
            GUI.Label(new Rect(0, Screen.height * 0.22f, Screen.width, 36), "THE BIRDS ARE STIRRED UP", warning);
            GUI.color = old;
        }

        private bool AnyBirdDiving()
        {
            for (int i = 0; i < birds.Length; i++)
                if (birds[i] != null && birds[i].IsDiving) return true;
            return false;
        }

        internal static void DrawQuickTestBadge(GUIStyle style)
        {
            if (!QuickTest.Enabled) return;
            Color old = GUI.color;
            GUI.color = new Color(1f, 0.6f, 0.2f);
            GUI.Label(new Rect(Screen.width - 220, 16, 200, 30), "QUICK TEST MODE", style);
            GUI.color = old;
        }

        private static void DrawBar(Rect rect, float fill, Color color)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fill), rect.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
