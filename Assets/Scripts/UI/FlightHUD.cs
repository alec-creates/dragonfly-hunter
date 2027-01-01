using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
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
        private PlayerCombat combat;
        private GoalPond goal;
        private BirdPredator[] birds = new BirdPredator[0];
        private Camera cam;

        private InterceptMarkerHalo halo;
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
            if (halo == null) halo = gameObject.AddComponent<InterceptMarkerHalo>();
            halo.Bind(assist);
            hunger = target != null ? target.GetComponent<DragonflyHunger>() : null;
            focus = target != null ? CompoundEyeFocus.Ensure(target.gameObject) : null;
            combat = target != null ? target.GetComponent<PlayerCombat>() : null;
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
            GUIStyle label = UiTheme.HudLabel;
            GUIStyle centre = UiTheme.HudCentre;

            Color old = GUI.color;

            // Crosshair: gold when a target is locked.
            GUI.color = assist != null && assist.CurrentTarget != null ? new Color(1f, 0.85f, 0.2f) : Color.white;
            float aim = UiTheme.S(40f);
            GUI.Label(new Rect((Screen.width - aim) * 0.5f, (Screen.height - aim) * 0.5f, aim, aim), "+", centre);
            GUI.color = old;

            // Top-left stats.
            float left = UiTheme.S(20f);
            float line = UiTheme.S(30f);
            float step = UiTheme.S(28f);
            float y = UiTheme.S(16f);
            if (GameSession.Exists)
            {
                GUI.Label(new Rect(left, y, UiTheme.S(400f), line), $"Generation {GameSession.Instance.Generation}", label);
                y += step;
            }
            if (catcher != null)
            {
                bool laying = goal != null && goal.IsPlayerGrown;
                string quota = laying && !goal.WellFed ? $" / {goal.FliesNeeded}" : "";
                GUI.Label(new Rect(left, y, UiTheme.S(400f), line), $"Flies caught: {catcher.CatchCount}{quota}", label);
                y += step;
                if (laying && goal.WellFed)
                {
                    GUI.Label(new Rect(left, y, UiTheme.S(480f), line), "Well fed: lay your eggs at the better pond", label);
                    y += step;
                }
            }
            DrawThermalGlide(ref y);
            if (hunger != null)
            {
                Color food = hunger.Normalized < 0.25f ? new Color(1f, 0.3f, 0.2f) : new Color(0.95f, 0.65f, 0.2f);
                DrawBar(new Rect(left, y, UiTheme.S(220f), UiTheme.S(16f)), hunger.Normalized, food);
                GUI.Label(new Rect(UiTheme.S(248f), y - UiTheme.S(5f), UiTheme.S(120f), UiTheme.S(26f)), "Food", UiTheme.HudCaption);
                y += UiTheme.S(24f);
            }
            DrawGrowth(ref y);
            // While a mantis holds this bug, the grabbed card is drawn here instead.
            bool held = combat != null && combat.IsHeld;
            if (focus != null && focus.JustRefused && !held)
                GUI.Label(new Rect(0, Screen.height * 0.5f + UiTheme.S(68f), Screen.width, UiTheme.S(34f)), "Too tired to intercept", centre);

            DrawGoal();
            DrawBirdWarning();

            DrawQuickTestBadge();

            if (!GameSession.GameplayPaused && Cursor.lockState != CursorLockMode.Locked)
                GUI.Label(new Rect(0, Screen.height - UiTheme.S(50f), Screen.width, UiTheme.S(40f)), "Click to capture the mouse", centre);
        }

        private void DrawGoal()
        {
            if (goal == null || !goal.IsPlayerGrown || dragonfly == null || cam == null) return;
            GUIStyle centre = UiTheme.HudCentre;
            float promptY = Screen.height * 0.68f;
            float promptHeight = UiTheme.S(34f);

            if (goal.PlayerInside && !goal.EggsLaid && !goal.WellFed)
            {
                int left = goal.FliesNeeded - goal.FliesEaten;
                GUI.Label(new Rect(0, promptY, Screen.width, promptHeight),
                    $"Too hungry to lay eggs. Catch {left} more fl{(left == 1 ? "y" : "ies")}.", centre);
                return;
            }

            if (goal.PlayerInside && !goal.EggsLaid)
            {
                GUI.Label(new Rect(0, promptY, Screen.width, promptHeight), "Hold E (or Y) to lay your eggs", centre);
                DrawBar(new Rect(Screen.width * 0.5f - UiTheme.S(150f), promptY + UiTheme.S(38f), UiTheme.S(300f), UiTheme.S(14f)), goal.Progress, new Color(0.4f, 0.9f, 0.9f));
                return;
            }

            float distance = Vector3.Distance(dragonfly.transform.position, goal.transform.position);
            Vector3 sp = cam.WorldToScreenPoint(goal.transform.position + Vector3.up * 4f);
            string fed = goal.WellFed ? "" : $"  (eat {goal.FliesNeeded - goal.FliesEaten} more first)";
            string text = $"Better pond  {distance:0} m{fed}";

            if (sp.z > 0f)
            {
                // IMGUI's y runs top to bottom; screen space runs bottom to top.
                // Half the longest text each way, and clear of the clock and dive warning above, the vitality block below and the marsh panel on the right.
                float half = UiTheme.S(goal.WellFed ? 140f : 250f);
                float x = Mathf.Clamp(sp.x, half, Screen.width - UiTheme.S(NetworkConnectUI.ScreenShare) - half);
                float gy = Mathf.Clamp(Screen.height - sp.y, UiTheme.S(130f), Screen.height - UiTheme.S(230f));
                UiTheme.OutlinedLabel(new Rect(x - half, gy - UiTheme.S(15f), half * 2f, UiTheme.S(30f)), "[ " + text + " ]", centre, UiTheme.Text);
            }
            else
            {
                UiTheme.OutlinedLabel(new Rect(0, Screen.height - UiTheme.S(90f), Screen.width, UiTheme.S(30f)), text + " (behind you)", centre, UiTheme.Text);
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
                GUI.Label(new Rect(0, UiTheme.S(70f), Screen.width, UiTheme.S(40f)), "BIRD DIVING - DASH!", UiTheme.HudWarning);
                GUI.color = old;
                return;
            }
        }

        private void DrawThermalGlide(ref float y)
        {
            if (dragonfly == null || !dragonfly.IsGliding || !Traits.HasHook(MutationHook.ThermalGlide)) return;
            GUI.Label(new Rect(UiTheme.S(20f), y, UiTheme.S(400f), UiTheme.S(26f)), "Thermal glide", UiTheme.HudLabel);
            y += UiTheme.S(24f);
        }

        private void DrawGrowth(ref float y)
        {
            LifeProgress life = LifeGrowth.LocalAdultLife;
            if (life == null) return;
            DrawBar(new Rect(UiTheme.S(20f), y, UiTheme.S(220f), UiTheme.S(6f)), life.Growth.Progress, UiTheme.Accent);
            GUI.Label(new Rect(UiTheme.S(248f), y - UiTheme.S(10f), UiTheme.S(160f), UiTheme.S(26f)), GrowthLifecycle.NameOf(life.Growth.Stage), UiTheme.HudCaption);
            y += UiTheme.S(20f);
        }

        internal static void DrawQuickTestBadge()
        {
            if (!QuickTest.Enabled) return;
            Color old = GUI.color;
            GUI.color = new Color(1f, 0.6f, 0.2f);
            // Left of the marsh panel, which has the corner, and under the rare catch toast.
            GUI.Label(new Rect(Screen.width - UiTheme.S(540f), UiTheme.S(62f), UiTheme.S(200f), UiTheme.S(30f)), "QUICK TEST MODE", UiTheme.HudLabel);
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
