using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The uneasy feeling while resting: when the local dragonfly is perched and a bird circles near, a hidden or striking
    /// mantis is close, or another player that bites comes near, the sides of the screen pulse in that threat's colour,
    /// faster the worse it is, with a quiet tick when it starts and when it gets worse. A named arrow around the aim point
    /// says which way each kind is: straight up is ahead. How far, it never says. In the Arena, where every rival is a
    /// player looking for an edge, it stays a plain amber pulse for birds and mantises that names and points at nothing.
    /// Reads only what this machine already knows (the birds' shared phase, the mantises' shared grab and camouflage, the
    /// spawned players), rated by <see cref="PerchAlarm"/>. Created at start-up and kept across scene loads, like the
    /// other prompts.
    /// </summary>
    public class PerchAlarmHUD : MonoBehaviour
    {
        private const float SearchSeconds = 0.5f;
        private const float EasePerSecond = 1.8f;
        private const float MaxAlpha = 0.34f;
        private const float EdgeWidth = 0.16f;
        private const int GradientSize = 64;
        private const int ArrowSize = 32;
        private const int OutlineSize = 64;
        /// <summary>Room around the arrow for its outline, as a share of the arrow's size. The sharp tip needs the most.</summary>
        private const float OutlineMargin = 0.3f;
        private const int Kinds = 3;
        // Outside the dash pips and the stamina bar, inside the edge glow.
        private const float RingRadius = 190f;
        private const float LabelGap = 30f;

        // Indexed by PerchThreat.
        private static readonly string[] Names = { "BIRD", "MANTIS", "PLAYER" };
        private static readonly Color[] Tints =
        {
            new Color(0.94f, 0.42f, 0.35f),
            new Color(0.62f, 0.86f, 0.35f),
            new Color(0.72f, 0.6f, 0.98f),
        };

        private DragonflyController dragonfly;
        private BirdPredator[] birds = new BirdPredator[0];
        private MantisGrabber[] mantises = new MantisGrabber[0];
        private NpcBug[] npcs = new NpcBug[0];
        private LocalCombat combat;
        private IMarshBug self;
        private readonly float[] levels = new float[Kinds];
        private readonly float[] bearings = new float[Kinds];
        private int worst;
        private float nextSearch;
        private float target;
        private float level;
        private float phase;
        private Texture2D gradient;
        private Texture2D arrow;
        private Texture2D outline;
        private GUIStyle label;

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
            if (arrow != null) Destroy(arrow);
            if (outline != null) Destroy(outline);
        }

        private void Update()
        {
            Search();
            float now = 0f;
            float lastPlayer = levels[(int)PerchThreat.Player];
            for (int i = 0; i < Kinds; i++) levels[i] = 0f;
            if (dragonfly != null && dragonfly.IsFlownHere && dragonfly.IsPerched && !GameSession.GameplayPaused)
            {
                RateThreats(dragonfly.transform.position);
                if (!InArena) RatePlayers(dragonfly.transform.position, lastPlayer);
                for (int i = 0; i < Kinds; i++)
                {
                    if (levels[i] <= now) continue;
                    now = levels[i];
                    worst = i;
                }
            }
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
                self = dragonfly != null ? dragonfly.GetComponent<IMarshBug>() : null;
            }
            if (dragonfly == null || !dragonfly.IsPerched) return;
            birds = FindObjectsByType<BirdPredator>();
            mantises = FindObjectsByType<MantisGrabber>(FindObjectsInactive.Exclude);
            // A relative's grab cannot take us: leave it out until the next look.
            for (int i = 0; i < mantises.Length; i++)
                if (mantises[i].TryGetComponent(out IMarshBug bug) && IsFamily(bug)) mantises[i] = null;
            npcs = FindObjectsByType<NpcBug>(FindObjectsInactive.Exclude);
            if (combat == null) combat = FindAnyObjectByType<LocalCombat>();
        }

        private void RateThreats(Vector3 here)
        {
            for (int i = 0; i < birds.Length; i++)
            {
                if (birds[i] == null) continue;
                BirdPredator.Phase state = birds[i].CurrentPhase;
                bool diving = state == BirdPredator.Phase.Diving;
                bool warning = state == BirdPredator.Phase.Warning;
                if (!diving && !warning && state != BirdPredator.Phase.Circling) continue;
                Vector3 to = birds[i].transform.position - here;
                to.y = 0f;
                Offer(PerchThreat.Bird, PerchAlarm.Bird(to.magnitude, warning, diving), to, false);
            }
            for (int i = 0; i < mantises.Length; i++)
            {
                MantisGrabber mantis = mantises[i];
                if (mantis == null || !mantis.IsSpawned) continue;
                bool windingUp = mantis.Phase == MantisGrabPhase.WindUp || mantis.Phase == MantisGrabPhase.Resolving;
                Vector3 to = mantis.transform.position - here;
                Offer(PerchThreat.Mantis, PerchAlarm.Mantis(to.magnitude, mantis.Camouflage, windingUp), to, true);
            }
            for (int i = 0; i < npcs.Length; i++)
            {
                NpcBug npc = npcs[i];
                if (npc == null || npc.IsDead || npc.Species != SpeciesId.PrayingMantis) continue;
                // Only the host knows how still an NPC is; a client treats any close one as hidden.
                float hidden = npc.IsRemoteCopy ? 1f : npc.SightFactors.Stillness;
                Vector3 to = npc.transform.position - here;
                Offer(PerchThreat.Mantis, PerchAlarm.Mantis(to.magnitude, hidden, MantisTellPose.IsRearedUp(npc.transform.forward)), to, true);
            }
        }

        // Only the nearest one that could hurt this dragonfly: the alarm remembers one level, not one for each player.
        private void RatePlayers(Vector3 here, float previous)
        {
            if (combat == null) return;
            Vector3 nearest = Vector3.zero;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < combat.Players.Count; i++)
            {
                PlayerCombat player = combat.Players[i];
                if (player == null || player.IsOwner || !player.InPlay) continue;
                if (player.Bug.Species == SpeciesId.PrayingMantis || !CanBiteUs(player.Bug)) continue;
                Vector3 to = player.transform.position - here;
                if (to.magnitude >= distance) continue;
                distance = to.magnitude;
                nearest = to;
            }
            Offer(PerchThreat.Player, PerchAlarm.Player(distance, previous), nearest, false);
        }

        // The parts of PvpStrikeRules that hold for a whole life: family never hurts family, and the species has to bite ours.
        private bool CanBiteUs(IMarshBug other) =>
            !IsFamily(other) && MarshStrikes.AdultBites(other.Species)
            && PvpStrikeRules.IsLegalMatchup(other.Species, SpeciesId.Dragonfly, MarshStrikes.Combat);

        private bool IsFamily(IMarshBug other) =>
            self != null && other.LineageId != 0 && other.LineageId == self.LineageId;

        private static bool InArena => GameSession.Exists && GameSession.Instance.InArena;

        // The worst of each kind is the one shown.
        private void Offer(PerchThreat kind, float danger, Vector3 to, bool rough)
        {
            int i = (int)kind;
            if (danger <= levels[i]) return;
            levels[i] = danger;
            bearings[i] = PerchAlarm.Bearing(dragonfly.LookRotation.eulerAngles.y, to, rough);
        }

        private void OnGUI()
        {
            if (level <= 0.01f || Event.current.type != EventType.Repaint) return;
            if (gradient == null) gradient = MakeGradient();
            float wave = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);
            Color old = GUI.color;
            int depth = GUI.depth;
            GUI.depth = 30;
            bool arena = InArena;
            Color tint = arena ? UiTheme.Accent : Tints[worst];
            GUI.color = new Color(tint.r, tint.g, tint.b, MaxAlpha * level * Mathf.Lerp(0.35f, 1f, wave));
            float width = Screen.width * EdgeWidth;
            GUI.DrawTexture(new Rect(0f, 0f, width, Screen.height), gradient);
            // A negative width draws the same fade mirrored on the right.
            GUI.DrawTextureWithTexCoords(new Rect(Screen.width - width, 0f, width, Screen.height), gradient, new Rect(1f, 0f, -1f, 1f));
            for (int i = 0; i < Kinds && !arena; i++)
                if (levels[i] > 0f) DrawArrow(i, Mathf.Lerp(0.6f, 1f, levels[i] * wave));
            GUI.color = old;
            GUI.depth = depth;
        }

        private void DrawArrow(int kind, float alpha)
        {
            if (arrow == null) arrow = MakeArrow();
            if (outline == null) outline = MakeOutline();
            UiTheme.Begin();
            var centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float radius = UiTheme.S(RingRadius);
            // A strike in progress reads bigger than something merely near.
            float size = UiTheme.S(Mathf.Lerp(18f, 34f, levels[kind]));
            Color tint = Tints[kind];
            tint.a = alpha;

            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(bearings[kind], centre);
            float around = size * (1f + 2f * OutlineMargin);
            GUI.color = new Color(UiTheme.Ink.r, UiTheme.Ink.g, UiTheme.Ink.b, alpha);
            GUI.DrawTexture(new Rect(centre.x - around * 0.5f, centre.y - radius - around * 0.5f, around, around), outline);
            GUI.color = tint;
            GUI.DrawTexture(new Rect(centre.x - size * 0.5f, centre.y - radius - size * 0.5f, size, size), arrow);
            GUI.matrix = matrix;

            // The name stays upright, just inside its arrow.
            float turn = bearings[kind] * Mathf.Deg2Rad;
            float reach = radius - UiTheme.S(LabelGap);
            var at = new Vector2(centre.x + Mathf.Sin(turn) * reach, centre.y - Mathf.Cos(turn) * reach);
            float width = UiTheme.S(90f);
            float height = UiTheme.S(20f);
            label ??= new GUIStyle(UiTheme.Small) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            label.fontSize = UiTheme.TextSize(14f);
            GUI.color = Color.white;
            UiTheme.OutlinedLabel(new Rect(at.x - width * 0.5f, at.y - height * 0.5f, width, height), Names[kind], label, tint);
        }

        /// <summary>A white triangle pointing up, with a soft edge.</summary>
        private static Texture2D MakeArrow()
        {
            var texture = new Texture2D(ArrowSize, ArrowSize, TextureFormat.RGBA32, false)
            {
                name = "PerchAlarmArrow",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color32[ArrowSize * ArrowSize];
            for (int y = 0; y < ArrowSize; y++)
            {
                float halfWidth = (1f - y / (ArrowSize - 1f)) * ArrowSize * 0.5f;
                for (int x = 0; x < ArrowSize; x++)
                {
                    float inside = halfWidth - Mathf.Abs(x + 0.5f - ArrowSize * 0.5f);
                    pixels[y * ArrowSize + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(inside) * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>
        /// A band just outside the triangle of <see cref="MakeArrow"/>, hollow so the see-through arrow keeps its colour.
        /// </summary>
        private static Texture2D MakeOutline()
        {
            const float band = 0.1f;
            var texture = new Texture2D(OutlineSize, OutlineSize, TextureFormat.RGBA32, false)
            {
                name = "PerchAlarmArrowOutline",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color32[OutlineSize * OutlineSize];
            float step = (1f + 2f * OutlineMargin) / OutlineSize;
            for (int y = 0; y < OutlineSize; y++)
            {
                float v = (y + 0.5f) * step - OutlineMargin;
                for (int x = 0; x < OutlineSize; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) * step - OutlineMargin - 0.5f);
                    // Distance outside the triangle: its base is at v = 0, half a unit wide each way, its tip at v = 1.
                    float outside = Mathf.Max(-v, (2f * u + v - 1f) / Mathf.Sqrt(5f));
                    float alpha = Mathf.Clamp01(outside / step + 1f) * Mathf.Clamp01((band - outside) / step);
                    pixels[y * OutlineSize + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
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
