using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The local mantis's readout, in the same small style as <see cref="AbilityHUD"/> and just under the aim point: the
    /// grab as a ring marked Q that fills through the wind-up, glows while holding and refills through the cooldown; a hop
    /// pip beside it; and a thin camouflage meter below with one line saying whether the mantis is hidden and from how far off
    /// it is noticed. While it holds a bug that can mash free in time, the meter
    /// shows that bug's struggle instead. A bird hunting the mantis flashes a warning at the top. While it may lay its egg
    /// case, the reed for it is marked, and the hold is shown there (<see cref="MarshTerritory"/>). The rest is
    /// what the host replicated on <see cref="MantisGrabber"/>, so it shows the host's truth. Created at start-up and kept
    /// across scene loads, like the ability HUD, so no scene needs wiring.
    /// </summary>
    public class MantisHUD : MonoBehaviour
    {
        private static readonly Color Ready = new Color(0.96f, 0.95f, 0.90f, 0.92f);
        private static readonly Color Empty = new Color(0f, 0f, 0f, 0.35f);
        private static readonly Color Ring = new Color(1f, 1f, 1f, 0.28f);
        private static readonly Color Leaf = new Color(0.55f, 0.80f, 0.35f, 0.95f);

        private MantisGrabber grabber;
        private BirdPredator[] birds = new BirdPredator[0];
        private MarshTerritory territory;
        private Camera cam;
        private float nextSearch;
        private GUIStyle keyStyle;
        private GUIStyle noteStyle;
        private GUIStyle warningStyle;
        private string hiddenStatus;
        private int hiddenPercent = -1;
        private string hiddenLine = "";
        private int reedMetres = -1;
        private string reedLine = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("MantisHUD");
            go.AddComponent<MantisHUD>();
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
            bool found = grabber != null && grabber.IsSpawned && grabber.IsOwner;
            if (!found) grabber = null;
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 0.5f;
            if (territory == null) territory = FindAnyObjectByType<MarshTerritory>();
            if (cam == null) cam = Camera.main;
            if (found)
            {
                // Birds come and go.
                birds = FindObjectsByType<BirdPredator>();
                return;
            }
            MantisGrabber[] all = FindObjectsByType<MantisGrabber>(FindObjectsInactive.Exclude);
            for (int i = 0; i < all.Length; i++)
                if (all[i].IsSpawned && all[i].IsOwner) grabber = all[i];
        }

        private void OnGUI()
        {
            if (grabber == null || Event.current.type != EventType.Repaint) return;
            if (GameSession.GameplayPaused || (RunState.Instance != null && RunState.Instance.IsDead)) return;
            UiTheme.Begin();

            float ring = UiTheme.S(22f);
            float pip = UiTheme.S(11f);
            float gap = UiTheme.S(9f);
            float total = ring + gap + pip;
            float x = (Screen.width - total) * 0.5f;
            float y = Screen.height * 0.5f + UiTheme.S(44f);

            DrawGrabRing(new Rect(x, y, ring, ring));
            DrawHopPip(new Rect(x + ring + gap, y + (ring - pip) * 0.5f, pip, pip));
            DrawCamouflage(y + ring + UiTheme.S(10f));
            DrawGrowth(y + ring + UiTheme.S(40f));
            DrawBirdWarning();
            DrawEggReed();
        }

        /// <summary>The way to the reed while an egg case can be laid, and the prompt and hold once the mantis is at it.</summary>
        private void DrawEggReed()
        {
            if (territory == null || !territory.CanLayEggs) return;
            if (territory.IsAtReed)
            {
                float y = Screen.height * 0.68f;
                UiTheme.Label(new Rect(0f, y, Screen.width, UiTheme.S(22f)), "Hold E (or Y) to lay your egg case. It completes this life.",
                    noteStyle, UiTheme.Text);
                float width = UiTheme.S(240f);
                float height = Mathf.Max(3f, UiTheme.S(6f));
                var bar = new Rect((Screen.width - width) * 0.5f, y + UiTheme.S(26f), width, height);
                UiTheme.Fill(bar, Empty, height * 0.5f);
                float progress = territory.EggProgress;
                if (progress > 0f) UiTheme.Fill(new Rect(bar.x, bar.y, width * progress, height), UiTheme.Accent, height * 0.5f);
                return;
            }
            if (cam == null) return;
            Vector3 at = cam.WorldToScreenPoint(territory.ReedTip);
            if (at.z <= 0f) return;
            int metres = Mathf.RoundToInt(Vector3.Distance(territory.ReedTip, grabber.transform.position));
            if (metres != reedMetres)
            {
                reedMetres = metres;
                reedLine = $"Egg reed, {metres} m";
            }
            float half = UiTheme.S(80f);
            float x = Mathf.Clamp(at.x, half, Screen.width - half);
            // Clear of the clock and the bird warning above, and of the vitality block below.
            float top = Mathf.Clamp(Screen.height - at.y, UiTheme.S(134f), Screen.height - UiTheme.S(216f));
            UiTheme.OutlinedLabel(new Rect(x - half, top - UiTheme.S(20f), half * 2f, UiTheme.S(20f)), reedLine, noteStyle, UiTheme.Accent);
        }

        private const float HidingInTime = 0.4f;
        private const float PounceDistance = 12f;

        /// <summary>
        /// The way out of a bird's attack: freeze while it still only warns, since camouflage takes longer to build than the
        /// dive lasts. Once it dives, a mantis already well hidden stays put; any other jumps clear, but only when the bird is
        /// close, because it can still turn after an early jump.
        /// </summary>
        private void DrawBirdWarning()
        {
            if (Mathf.Repeat(Time.unscaledTime * 4f, 1f) >= 0.6f) return;
            string line = null;
            for (int i = 0; i < birds.Length; i++)
            {
                if (birds[i] == null) continue;
                if (birds[i].IsDiving)
                {
                    if (grabber.IsStill && grabber.Camouflage >= HidingInTime) line = "STAY STILL!";
                    else if ((birds[i].transform.position - grabber.transform.position).sqrMagnitude <= PounceDistance * PounceDistance)
                        line = "POUNCE!";
                    else line = "BIRD DIVING!";
                    break;
                }
                if (birds[i].IsWarning) line = "BIRD ABOVE - FREEZE!";
            }
            if (line == null) return;
            warningStyle ??= new GUIStyle(UiTheme.Heading) { alignment = TextAnchor.MiddleCenter };
            // The theme rebuilds its styles when the screen size changes; keep the copy's size in step.
            warningStyle.fontSize = UiTheme.Heading.fontSize;
            UiTheme.Label(new Rect(0f, UiTheme.S(70f), Screen.width, UiTheme.S(40f)), line, warningStyle, UiTheme.Danger);
        }

        /// <summary>The growth stage and a thin bar toward the next one, as on the dragonfly's HUD.</summary>
        private void DrawGrowth(float y)
        {
            LifeProgress life = LifeGrowth.LocalAdultLife;
            if (life == null) return;
            float width = UiTheme.S(120f);
            float height = Mathf.Max(2f, UiTheme.S(3f));
            var bar = new Rect((Screen.width - width) * 0.5f, y, width, height);
            UiTheme.Fill(bar, Empty, height * 0.5f);
            float progress = Mathf.Clamp01(life.Growth.Progress);
            if (progress > 0f) UiTheme.Fill(new Rect(bar.x, bar.y, width * progress, height), UiTheme.Accent, height * 0.5f);
            UiTheme.Label(new Rect(bar.x, y + UiTheme.S(6f), width, UiTheme.S(18f)), GrowthLifecycle.NameOf(life.Growth.Stage), noteStyle, UiTheme.Muted);
        }

        private void DrawGrabRing(Rect rect)
        {
            MantisGrabPhase phase = grabber.Phase;
            bool can = grabber.CanGrab;
            float progress = grabber.PhaseProgress;
            float radius = rect.width * 0.5f;
            Color key = UiTheme.Faint;
            switch (can ? phase : MantisGrabPhase.Recovering)
            {
                case MantisGrabPhase.Ready:
                    UiTheme.Fill(rect, new Color(Leaf.r, Leaf.g, Leaf.b, 0.22f), radius, Leaf);
                    key = Leaf;
                    break;
                case MantisGrabPhase.WindUp:
                case MantisGrabPhase.Resolving:
                    UiTheme.Fill(rect, Empty, radius, UiTheme.Accent);
                    FillFromCentre(rect, progress, new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, 0.7f));
                    key = UiTheme.Text;
                    break;
                case MantisGrabPhase.Holding:
                    UiTheme.Fill(rect, UiTheme.Accent, radius, Ready);
                    FillFromCentre(rect, 1f - progress, new Color(1f, 1f, 1f, 0.25f));
                    key = UiTheme.Ink;
                    break;
                default:
                    UiTheme.Fill(rect, Empty, radius, Ring);
                    if (can) FillFromCentre(rect, progress, new Color(Leaf.r, Leaf.g, Leaf.b, 0.35f));
                    break;
            }
            keyStyle ??= new GUIStyle(UiTheme.Small) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            keyStyle.fontSize = UiTheme.TextSize(11f);
            UiTheme.Label(rect, "Q", keyStyle, key);
        }

        private void DrawHopPip(Rect rect)
        {
            float ready = grabber.HopReadiness;
            if (ready >= 1f)
            {
                UiTheme.Fill(rect, Ready, rect.width * 0.5f);
                return;
            }
            UiTheme.Fill(rect, Empty, rect.width * 0.5f, Ring);
            FillFromCentre(rect, ready, new Color(Ready.r, Ready.g, Ready.b, 0.55f));
        }

        private void DrawCamouflage(float y)
        {
            float width = UiTheme.S(120f);
            float height = Mathf.Max(2f, UiTheme.S(4f));
            var bar = new Rect((Screen.width - width) * 0.5f, y, width, height);
            float level = grabber.Camouflage;
            // A hold breaks all cover, so the meter is free to show how close the victim is to getting away.
            bool holding = grabber.Phase == MantisGrabPhase.Holding;
            float fill = holding ? grabber.Struggle : level;
            Color color = holding ? UiTheme.Danger : level >= 1f ? Leaf : new Color(Leaf.r, Leaf.g, Leaf.b, 0.55f);
            UiTheme.Fill(bar, Empty, height * 0.5f);
            if (fill > 0f) UiTheme.Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(fill), bar.height), color, height * 0.5f);

            noteStyle ??= new GUIStyle(UiTheme.Small) { alignment = TextAnchor.UpperCenter };
            noteStyle.fontSize = UiTheme.TextSize(12f);
            string line = grabber.Phase == MantisGrabPhase.Ready
                ? HiddenLine(MantisHudText.CamouflageStatus(level, grabber.IsStill, grabber.IsStalking))
                : MantisHudText.GrabStatus(grabber.Phase, grabber.CanGrab, holding && fill > 0f);
            UiTheme.Label(new Rect(0f, y + UiTheme.S(8f), Screen.width, UiTheme.S(18f)), line, noteStyle,
                level >= 1f && grabber.Phase == MantisGrabPhase.Ready ? Leaf : UiTheme.Muted);
        }

        /// <summary>The camouflage line, rebuilt only when it changes so drawing it allocates nothing.</summary>
        private string HiddenLine(string status)
        {
            int percent = MantisHudText.SpottedPercent(grabber.Visibility);
            if (percent == hiddenPercent && status == hiddenStatus) return hiddenLine;
            hiddenPercent = percent;
            hiddenStatus = status;
            return hiddenLine = MantisHudText.HiddenLine(status, percent);
        }

        private static void FillFromCentre(Rect rect, float progress, Color color)
        {
            if (progress <= 0f) return;
            float size = rect.width * Mathf.Clamp01(progress);
            var inner = new Rect(rect.center.x - size * 0.5f, rect.center.y - size * 0.5f, size, size);
            UiTheme.Fill(inner, color, size * 0.5f);
        }
    }
}
