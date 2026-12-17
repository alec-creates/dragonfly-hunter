using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Style B: the mantis's eyes are dark and only glint. Every eye material handed to <see cref="Track"/> gets the
    /// palette's subtle catch-light as emission, brightening a little as night falls
    /// (<see cref="MarshPalette.MantisEyeGlintAt"/>), driven by one hidden updater that follows the
    /// <see cref="MarshDayCycle"/> (full day when there is none, as in the Arena).
    /// </summary>
    public sealed class EyeGlints : MonoBehaviour
    {
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly HashSet<Material> tracked = new HashSet<Material>();
        private static readonly List<Material> dead = new List<Material>();
        private static EyeGlints driver;

        private MarshDayCycle cycle;
        private MarshPalette palette;
        private float nextLook;

        // Domain reload is off in this project: forget materials from an earlier play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            tracked.Clear();
            driver = null;
        }

        /// <summary>Makes <paramref name="eye"/> glint and keeps it in step with the time of day. Returns it.</summary>
        public static Material Track(Material eye)
        {
            if (eye == null || !eye.HasProperty(EmissionId)) return eye;
            eye.EnableKeyword("_EMISSION");
            eye.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            MarshPalette colours = MarshPalette.Load();
            eye.SetColor(EmissionId, colours.MantisEyeGlintAt(0f));
            tracked.Add(eye);
            if (driver == null && Application.isPlaying)
            {
                var go = new GameObject("EyeGlints") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                driver = go.AddComponent<EyeGlints>();
            }
            return eye;
        }

        private void Update()
        {
            if (tracked.Count == 0) return;
            if (palette == null) palette = MarshPalette.Load();
            if (cycle == null && Time.unscaledTime >= nextLook)
            {
                cycle = FindAnyObjectByType<MarshDayCycle>();
                nextLook = Time.unscaledTime + 2f;
            }
            Color glint = palette.MantisEyeGlintAt(cycle != null ? cycle.Dusk : 0f);
            dead.Clear();
            foreach (Material m in tracked)
            {
                if (m == null) dead.Add(m);
                else m.SetColor(EmissionId, glint);
            }
            for (int i = 0; i < dead.Count; i++) tracked.Remove(dead[i]);
        }
    }
}
