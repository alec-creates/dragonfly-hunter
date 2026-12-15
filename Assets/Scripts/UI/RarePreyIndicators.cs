using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Hawk Eyes: while the local adult's build has <see cref="PartAbility.RarePreyIndicator"/>, rarer prey nearby (prey
    /// carrying a <see cref="RarePreyGene"/>, and rare blooms) get amber corner brackets with their distance, and a
    /// chevron at the screen edge points to any that are off screen. Range shrinks on a foreign body with
    /// <see cref="PartBuild.AbilityStrength"/>. The prey list is refreshed a few times a second, not every frame.
    /// Created once at start-up and kept across scenes; draws nothing without the part.
    /// </summary>
    public sealed class RarePreyIndicators : MonoBehaviour
    {
        private const float Range = 55f;
        private const float RefreshSeconds = 0.4f;
        private const float EdgeMargin = 46f;

        private static readonly Color Amber = new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, 0.95f);

        private readonly List<Transform> rare = new List<Transform>();
        private float nextRefresh;
        private float range;
        private Camera view;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("RarePreyIndicators");
            DontDestroyOnLoad(go);
            go.AddComponent<RarePreyIndicators>();
        }

        private static bool Showing =>
            GameSession.Exists && GameSession.Instance.InAdultStage && !GameSession.GameplayPaused &&
            (RunState.Instance == null || !RunState.Instance.IsDead);

        private void Update()
        {
            range = Showing ? Range * GameSession.Instance.LocalBuild.AbilityStrength(PartAbility.RarePreyIndicator) : 0f;
            if (range <= 0f)
            {
                rare.Clear();
                return;
            }
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            rare.Clear();
            RarePreyGene[] genes = FindObjectsByType<RarePreyGene>();
            for (int i = 0; i < genes.Length; i++) rare.Add(genes[i].transform);
            NectarFlower[] flowers = FindObjectsByType<NectarFlower>();
            for (int i = 0; i < flowers.Length; i++)
                if (flowers[i].IsRare && flowers[i].HasNectar) rare.Add(flowers[i].transform);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || rare.Count == 0 || range <= 0f) return;
            if (view == null || !view.isActiveAndEnabled) view = Camera.main;
            if (view == null) return;

            UiTheme.Begin();
            Vector3 eye = view.transform.position;
            Color old = GUI.color;
            for (int i = 0; i < rare.Count; i++)
            {
                Transform prey = rare[i];
                if (prey == null || !prey.gameObject.activeInHierarchy) continue;
                float distance = Vector3.Distance(eye, prey.position);
                if (distance > range) continue;
                Vector3 screen = view.WorldToScreenPoint(prey.position);
                bool onScreen = screen.z > 0.2f && screen.x >= 0f && screen.x <= Screen.width && screen.y >= 0f && screen.y <= Screen.height;
                if (onScreen) Brackets(new Vector2(screen.x, Screen.height - screen.y), distance);
                else EdgeChevron(screen);
            }
            GUI.color = old;
        }

        private static void Brackets(Vector2 centre, float distance)
        {
            float size = Mathf.Clamp(UiTheme.S(900f) / Mathf.Max(4f, distance), UiTheme.S(18f), UiTheme.S(54f));
            float arm = size * 0.35f;
            float thick = Mathf.Max(2f, UiTheme.S(2f));
            float l = centre.x - size * 0.5f, r = centre.x + size * 0.5f, t = centre.y - size * 0.5f, b = centre.y + size * 0.5f;
            GUI.color = Amber;
            Bar(l, t, arm, thick); Bar(l, t, thick, arm);
            Bar(r - arm, t, arm, thick); Bar(r - thick, t, thick, arm);
            Bar(l, b - thick, arm, thick); Bar(l, b - arm, thick, arm);
            Bar(r - arm, b - thick, arm, thick); Bar(r - thick, b - arm, thick, arm);
            UiTheme.Label(new Rect(l - UiTheme.S(20f), b + UiTheme.S(2f), size + UiTheme.S(40f), UiTheme.S(18f)),
                "rare  " + Mathf.RoundToInt(distance) + " m", UiTheme.Small, Amber);
        }

        /// <summary>A chevron on the screen edge, pointing the way to turn.</summary>
        private static void EdgeChevron(Vector3 screen)
        {
            var centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            // Behind the camera the projection is mirrored: flip it so the chevron points the right way.
            Vector2 dir = new Vector2(screen.x, Screen.height - screen.y) - centre;
            if (screen.z < 0f) dir = -dir;
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.down;
            dir.Normalize();
            float margin = UiTheme.S(EdgeMargin);
            float sx = (centre.x - margin) / Mathf.Max(0.001f, Mathf.Abs(dir.x));
            float sy = (centre.y - margin) / Mathf.Max(0.001f, Mathf.Abs(dir.y));
            Vector2 at = centre + dir * Mathf.Min(sx, sy);

            float size = UiTheme.S(14f);
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, at);
            GUI.color = Amber;
            // Two strokes of a ">" pointing along dir.
            GUIUtility.RotateAroundPivot(40f, at);
            Bar(at.x - size, at.y - size * 0.12f, size, size * 0.24f);
            GUIUtility.RotateAroundPivot(-80f, at);
            Bar(at.x - size, at.y - size * 0.12f, size, size * 0.24f);
            GUI.matrix = matrix;
        }

        private static void Bar(float x, float y, float width, float height) =>
            GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
    }
}
