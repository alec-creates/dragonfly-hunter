using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The local adult's dash pips and ability, small and just under the aim point: one pip per dash charge (two for the
    /// dragonfly's Double Dash, one for the moth), a recharging pip filling from its centre, and the moth's Dust Burst
    /// as a ring marked Q. While this player is in a moth's dust, the view dims to a soft, dusty haze from the edges in.
    /// Reads whichever <see cref="IAbilityFlyer"/> is flown on this machine, in the marsh and the Arena alike, so no scene
    /// needs wiring: it is created at start-up and kept across scene loads.
    /// </summary>
    public class AbilityHUD : MonoBehaviour
    {
        private static readonly Color PipReady = new Color(0.96f, 0.95f, 0.90f, 0.92f);
        private static readonly Color PipEmpty = new Color(0f, 0f, 0f, 0.35f);
        private static readonly Color PipRing = new Color(1f, 1f, 1f, 0.28f);
        private static readonly Color DustReady = new Color(0.93f, 0.85f, 0.66f, 0.95f);

        private IAbilityFlyer flyer;
        private float nextSearch;
        private Texture2D vignette;
        private GUIStyle keyStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("AbilityHUD");
            go.AddComponent<AbilityHUD>();
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
            if (flyer != null && flyer is Object alive && alive != null && flyer.IsFlownHere) return;
            flyer = null;
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 0.5f;
            flyer = FindFlown<DragonflyController>() ?? FindFlown<MothController>();
        }

        private static IAbilityFlyer FindFlown<T>() where T : MonoBehaviour, IAbilityFlyer
        {
            T[] found = FindObjectsByType<T>(FindObjectsInactive.Exclude);
            for (int i = 0; i < found.Length; i++)
                if (found[i].IsFlownHere) return found[i];
            return null;
        }

        private void OnGUI()
        {
            if (flyer == null || Event.current.type != EventType.Repaint) return;
            if (RunState.Instance != null && RunState.Instance.IsDead) return;
            UiTheme.Begin();
            FlightAbilities abilities = flyer.Abilities;
            DrawDust(abilities.DustStrength * abilities.Profile.DustDim, abilities);
            if (GameSession.GameplayPaused) return;

            float pip = UiTheme.S(11f);
            float gap = UiTheme.S(7f);
            DashCharges dash = abilities.Dash;
            float width = dash.MaxCharges * pip + (dash.MaxCharges - 1) * gap;
            float burst = abilities.Burst != null ? UiTheme.S(20f) : 0f;
            float total = width + (burst > 0f ? gap * 2f + burst : 0f);
            float x = (Screen.width - total) * 0.5f;
            float y = Screen.height * 0.5f + UiTheme.S(44f);

            for (int i = 0; i < dash.MaxCharges; i++)
            {
                var rect = new Rect(x + i * (pip + gap), y, pip, pip);
                if (i < dash.Charges)
                {
                    UiTheme.Fill(rect, PipReady, pip * 0.5f);
                    continue;
                }
                UiTheme.Fill(rect, PipEmpty, pip * 0.5f, PipRing);
                // Charges come back one at a time: only the next one shows its progress.
                if (i == dash.Charges) FillFromCentre(rect, dash.Progress, new Color(PipReady.r, PipReady.g, PipReady.b, 0.55f));
            }

            if (abilities.Burst == null) return;
            var ring = new Rect(x + width + gap * 2f, y + (pip - burst) * 0.5f, burst, burst);
            DashCharges cooldown = abilities.Burst;
            bool ready = cooldown.CanUse;
            UiTheme.Fill(ring, ready ? new Color(0.93f, 0.85f, 0.66f, 0.22f) : PipEmpty, burst * 0.5f, ready ? DustReady : PipRing);
            if (!ready) FillFromCentre(ring, cooldown.Progress, new Color(DustReady.r, DustReady.g, DustReady.b, 0.35f));
            keyStyle ??= new GUIStyle(UiTheme.Small) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            keyStyle.fontSize = Mathf.RoundToInt(UiTheme.S(11f));
            UiTheme.Label(ring, "Q", keyStyle, ready ? DustReady : UiTheme.Faint);
        }

        private static void FillFromCentre(Rect rect, float progress, Color color)
        {
            if (progress <= 0f) return;
            float size = rect.width * Mathf.Clamp01(progress);
            var inner = new Rect(rect.center.x - size * 0.5f, rect.center.y - size * 0.5f, size, size);
            UiTheme.Fill(inner, color, size * 0.5f);
        }

        /// <summary>A soft haze over the view, thicker toward the edges: dimmed and blurred-looking, not a flash.</summary>
        private void DrawDust(float amount, FlightAbilities abilities)
        {
            if (amount <= 0.01f) return;
            if (vignette == null) vignette = MakeVignette();
            Color dust = abilities.Profile.DustColor;
            Color old = GUI.color;
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            GUI.color = new Color(dust.r * 0.55f, dust.g * 0.52f, dust.b * 0.45f, amount * 0.45f);
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
            GUI.color = new Color(dust.r * 0.35f, dust.g * 0.32f, dust.b * 0.28f, amount);
            GUI.DrawTexture(screen, vignette, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        private static Texture2D MakeVignette()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1.15f, Mathf.Sqrt(dx * dx + dy * dy)));
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
