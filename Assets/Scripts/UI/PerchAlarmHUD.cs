using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The uneasy feeling while resting: when the local dragonfly is perched and a bird circles near, or a hidden or
    /// striking mantis is close, the sides of the screen pulse a soft amber, faster the worse it is, with a quiet tick when
    /// it starts and when it gets worse. It never says where. Reads only what this machine already knows (the birds'
    /// shared phase, the mantises' shared grab and camouflage), rated by <see cref="PerchAlarm"/>. Created at start-up and
    /// kept across scene loads, like the other prompts.
    /// </summary>
    public class PerchAlarmHUD : MonoBehaviour
    {
        private const float SearchSeconds = 0.5f;
        private const float EasePerSecond = 1.8f;
        private const float MaxAlpha = 0.34f;
        private const float EdgeWidth = 0.16f;
        private const int GradientSize = 64;

        private DragonflyController dragonfly;
        private BirdPredator[] birds = new BirdPredator[0];
        private MantisGrabber[] mantises = new MantisGrabber[0];
        private NpcBug[] npcs = new NpcBug[0];
        private float nextSearch;
        private float target;
        private float level;
        private float phase;
        private Texture2D gradient;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("PerchAlarmHUD");
            go.AddComponent<PerchAlarmHUD>();
            DontDestroyOnLoad(go);
        }

        private void OnDestroy()
        {
            if (gradient != null) Destroy(gradient);
        }

        private void Update()
        {
            Search();
            float now = 0f;
            if (dragonfly != null && dragonfly.IsFlownHere && dragonfly.IsPerched && !GameSession.GameplayPaused)
                now = Danger(dragonfly.transform.position);
            if (now > target) UiSound.Click();
            target = now;
            level = Mathf.MoveTowards(level, target, EasePerSecond * Time.unscaledDeltaTime);
            phase = level > 0f ? phase + Time.unscaledDeltaTime * Mathf.Lerp(0.6f, 2.4f, level) : 0f;
        }

        // Birds and bugs come and go at run time; look again now and then, and for threats only while resting.
        private void Search()
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + SearchSeconds;
            if (dragonfly == null || !dragonfly.IsFlownHere)
            {
                dragonfly = null;
                DragonflyController[] found = FindObjectsByType<DragonflyController>(FindObjectsInactive.Exclude);
                for (int i = 0; i < found.Length; i++)
                    if (found[i].IsFlownHere) dragonfly = found[i];
            }
            if (dragonfly == null || !dragonfly.IsPerched) return;
            birds = FindObjectsByType<BirdPredator>();
            mantises = FindObjectsByType<MantisGrabber>(FindObjectsInactive.Exclude);
            npcs = FindObjectsByType<NpcBug>(FindObjectsInactive.Exclude);
        }

        private float Danger(Vector3 here)
        {
            float worst = 0f;
            for (int i = 0; i < birds.Length; i++)
            {
                if (birds[i] == null) continue;
                BirdPredator.Phase state = birds[i].CurrentPhase;
                bool diving = state == BirdPredator.Phase.Diving;
                bool warning = state == BirdPredator.Phase.Warning;
                if (!diving && !warning && state != BirdPredator.Phase.Circling) continue;
                Vector3 to = birds[i].transform.position - here;
                to.y = 0f;
                worst = Mathf.Max(worst, PerchAlarm.Bird(to.magnitude, warning, diving));
            }
            for (int i = 0; i < mantises.Length; i++)
            {
                MantisGrabber mantis = mantises[i];
                if (mantis == null || !mantis.IsSpawned) continue;
                bool windingUp = mantis.Phase == MantisGrabPhase.WindUp || mantis.Phase == MantisGrabPhase.Resolving;
                worst = Mathf.Max(worst, PerchAlarm.Mantis(Vector3.Distance(mantis.transform.position, here), mantis.Camouflage, windingUp));
            }
            for (int i = 0; i < npcs.Length; i++)
            {
                NpcBug npc = npcs[i];
                if (npc == null || npc.IsDead || npc.Species != SpeciesId.PrayingMantis) continue;
                // Only the host knows how still an NPC is; a client treats any close one as hidden.
                float hidden = npc.IsRemoteCopy ? 1f : npc.SightFactors.Stillness;
                worst = Mathf.Max(worst, PerchAlarm.Mantis(Vector3.Distance(npc.transform.position, here), hidden, false));
            }
            return worst;
        }

        private void OnGUI()
        {
            if (level <= 0.01f || Event.current.type != EventType.Repaint) return;
            if (gradient == null) gradient = MakeGradient();
            float wave = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);
            Color old = GUI.color;
            int depth = GUI.depth;
            GUI.depth = 30;
            Color tint = UiTheme.Accent;
            GUI.color = new Color(tint.r, tint.g, tint.b, MaxAlpha * level * Mathf.Lerp(0.35f, 1f, wave));
            float width = Screen.width * EdgeWidth;
            GUI.DrawTexture(new Rect(0f, 0f, width, Screen.height), gradient);
            // A negative width draws the same fade mirrored on the right.
            GUI.DrawTextureWithTexCoords(new Rect(Screen.width - width, 0f, width, Screen.height), gradient, new Rect(1f, 0f, -1f, 1f));
            GUI.color = old;
            GUI.depth = depth;
        }

        /// <summary>White that fades out to the right, eased so the inner edge does not show.</summary>
        private static Texture2D MakeGradient()
        {
            var texture = new Texture2D(GradientSize, 1, TextureFormat.RGBA32, false)
            {
                name = "PerchAlarmEdge",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color32[GradientSize];
            for (int i = 0; i < GradientSize; i++)
            {
                float t = 1f - i / (GradientSize - 1f);
                pixels[i] = new Color32(255, 255, 255, (byte)(t * t * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
