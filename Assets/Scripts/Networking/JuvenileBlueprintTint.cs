using DragonflyHunter.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Keeps this player's <see cref="MoltHandoff"/> (the Adult Blueprint picked for the lineage's species and the
    /// checked build) current, and tints the local juvenile in that blueprint's body colours so it already looks like its
    /// lineage; the default model keeps the species' own colours. Hatching stays two clicks: nothing is sculpted for the
    /// larva. The molt's adult is made from the same handoff (<see cref="For"/>): online the spawn request carries it, so
    /// the host spawns and replicates exactly the saved blueprint, and offline the local adult wears it. The network copy
    /// of the juvenile reads <see cref="Tint"/>. Added at run time to every scene with a <see cref="LiveMarsh"/>, like
    /// the mantis, so no scene needs rebuilding. Re-reads the build store only when the run loadout changes (a new
    /// <see cref="GameSession.LocalBuild"/>) or the lineage switches species.
    /// </summary>
    public class JuvenileBlueprintTint : MonoBehaviour
    {
        private LiveMarsh live;
        private MoltHandoff handoff;
        private JuvenileLook look;
        private GameObject lookBody;

        /// <summary>The tint the juvenile in play wears (<see cref="JuvenileTint"/>), or none for the default model.</summary>
        public ulong Tint { get; private set; } = JuvenileTint.None;

        /// <summary>The look of the local juvenile body being tinted, or null before the first life.</summary>
        public JuvenileLook Look => look;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (GameObject top in scene.GetRootGameObjects())
            {
                LiveMarsh marsh = top.GetComponentInChildren<LiveMarsh>(true);
                if (marsh == null) continue;
                if (marsh.GetComponent<JuvenileBlueprintTint>() == null) marsh.gameObject.AddComponent<JuvenileBlueprintTint>().live = marsh;
                return;
            }
        }

        /// <summary>
        /// The handoff a life of <paramref name="species"/> molts with: the marsh's current one, or read fresh when there is
        /// no marsh tint (a scene without a live marsh). Read once per molt.
        /// </summary>
        public static MoltHandoff For(SpeciesId species)
        {
            JuvenileBlueprintTint tint = FindAnyObjectByType<JuvenileBlueprintTint>();
            if (tint != null) return tint.HandoffFor(species);
            return Capture(species);
        }

        /// <summary>This marsh's handoff for <paramref name="species"/>, read again if the run loadout changed since.</summary>
        public MoltHandoff HandoffFor(SpeciesId species)
        {
            PartBuild build = GameSession.Exists ? GameSession.Instance.LocalBuild : null;
            if (handoff == null || !handoff.Matches(species, build)) handoff = Capture(species);
            return handoff;
        }

        private static MoltHandoff Capture(SpeciesId species)
        {
            if (!GameSession.Exists) return MoltHandoff.Default(species, PartsEvolutionService.DefaultBuild(species));
            MoltHandoff fresh = MoltHandoff.Capture(CreatureBuildStore.AtPersistentData(), species, GameSession.Instance.LocalBuild, out string problem);
            if (problem.Length > 0) Debug.LogWarning("Dragonfly Hunter: " + problem + ".");
            return fresh;
        }

        private void Awake()
        {
            if (live == null) live = GetComponent<LiveMarsh>();
        }

        private void Update()
        {
            if (live == null || !GameSession.Exists || GameSession.Instance.InArena) return;
            SpeciesId species = GameSession.Instance.Lineage.SpeciesId;
            MoltHandoff current = HandoffFor(species);

            GameObject body = live.ActiveJuvenileBody;
            if (body != lookBody)
            {
                look?.Restore();
                look = body != null ? JuvenileLook.Of(body) : null;
                lookBody = body;
            }
            // A species just picked moves the life into its body next frame; until then the old body keeps its colours.
            Tint = live.CurrentSpecies == species ? current.Tint : JuvenileTint.None;
            look?.Apply(Tint);
        }

        private void OnDestroy() => look?.Restore();
    }
}
