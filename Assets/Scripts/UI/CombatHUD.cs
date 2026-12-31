using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// IMGUI combat readout for the local adult: vitality, hatch protection, the species' own keys, and the latest
    /// combat line (a bite landed, dodged, slipped, or taken). Other players carry a small vitality bar over them,
    /// so a bite shows on both screens, except a mantis lying hidden, which the bar would give away. Reads <see cref="LocalCombat"/>; draws nothing while the player has no
    /// adult in combat.
    /// </summary>
    public class CombatHUD : MonoBehaviour
    {
        [SerializeField] private LocalCombat combat;
        [Tooltip("Other players further than this, in metres, get no vitality bar.")]
        [SerializeField] private float barRange = 40f;

        private GUIStyle label;
        private GUIStyle centre;
        private GUIStyle message;
        private Camera view;

        private void OnGUI()
        {
            UiTheme.Begin();
            if (combat == null) return;
            RunState run = RunState.Instance;
            if (run == null || run.IsDead) return;

            label ??= new GUIStyle(GUI.skin.label) { fontSize = 18 };
            centre ??= new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            message ??= new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };

            DrawOtherPlayers();
            if (!combat.HasBody) return;

            float width = 320f;
            float x = (Screen.width - width) / 2f;
            float y = Screen.height - 160f;
            float fill = combat.MaxVitality > 0f ? Mathf.Clamp01(combat.Vitality / combat.MaxVitality) : 0f;
            Bar(new Rect(x, y, width, 18f), fill, Color.Lerp(new Color(0.85f, 0.2f, 0.15f), new Color(0.3f, 0.85f, 0.35f), fill));
            GUI.Label(new Rect(x, y - 26f, width, 24f),
                $"Vitality {Mathf.CeilToInt(combat.Vitality)} / {Mathf.RoundToInt(combat.MaxVitality)}", centre);

            // The whole width: the mantis's line is too long for the bar's, and would wrap.
            GUI.Label(new Rect(0f, y + 22f, Screen.width, 24f), Keys(combat.CanBite), centre);
            if (combat.ProtectionRemaining > 0f)
                GUI.Label(new Rect(x - 80f, y - 52f, width + 160f, 24f),
                    $"Hatch protection {combat.ProtectionRemaining:0.0}s: no bites either way", centre);

            if (combat.MessageFresh)
            {
                Color old = GUI.color;
                GUI.color = combat.MessageIsGood ? new Color(0.7f, 1f, 0.7f) : new Color(1f, 0.75f, 0.6f);
                GUI.Label(new Rect(0f, Screen.height * 0.62f, Screen.width, 36f), combat.Message, message);
                GUI.color = old;
            }
        }

        private static string Keys(bool canBite)
        {
            if (GameSession.Exists && GameSession.Instance.LocalBuild.Species == SpeciesId.PrayingMantis)
                return canBite
                    ? "Bite: Left click / F     Pounce: Space     Grab: Right click / Q     Stalk: Ctrl / C     Sprint: Shift"
                    : "Pounce: Space     Grab: Right click / Q     Stalk: Ctrl / C     Sprint: Shift";
            return canBite ? "Bite: Left click / F     Dash: Shift     Flee: hold Shift" : "Dash: Shift     Flee: hold Shift";
        }

        private void DrawOtherPlayers()
        {
            if (view == null || !view.isActiveAndEnabled) view = Camera.main;
            if (view == null) return;
            var players = combat.Players;
            for (int i = 0; i < players.Count; i++)
            {
                PlayerCombat player = players[i];
                if (player == null || player.IsOwner || !player.InPlay || player.MaxVitality <= 0f || IsHidden(player)) continue;
                Vector3 head = player.transform.position + Vector3.up * 0.9f;
                Vector3 screen = view.WorldToScreenPoint(head);
                if (screen.z <= 0f || screen.z > barRange) continue;
                float fill = Mathf.Clamp01(player.Vitality / player.MaxVitality);
                var rect = new Rect(screen.x - 30f, Screen.height - screen.y - 6f, 60f, 7f);
                Bar(rect, fill, player.ProtectionRemaining > 0f ? new Color(0.5f, 0.75f, 1f) : new Color(0.95f, 0.35f, 0.25f));
            }
        }

        /// <summary>A mantis lying in wait, or creeping with any cover left.</summary>
        private static bool IsHidden(PlayerCombat player)
        {
            if (!(player.Bug is NetworkMantis mantis) || mantis.Grabber == null) return false;
            float camouflage = mantis.Grabber.Camouflage;
            return camouflage >= PerchAlarm.HiddenCamouflage || (mantis.IsLow && camouflage > 0f);
        }

        private static void Bar(Rect rect, float fill, Color color)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * fill, rect.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
