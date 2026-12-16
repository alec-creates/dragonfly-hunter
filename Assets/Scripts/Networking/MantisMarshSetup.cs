using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using DragonflyHunter.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Makes the praying mantis playable in every scene with a <see cref="LiveMarsh"/> (MarshRun), at run time so no
    /// scene needs rebuilding, like the sky and the hazard plants. It turns the mantis reeds from placeholders into real
    /// habitats, builds the mantis nymph from primitives (<see cref="MantisPlaceholderBody.BuildNymph"/>) with its
    /// controller, HUD and springtail prey, and adds it to the live marsh as the mantis's juvenile, sharing the marsh's
    /// top-down and chase cameras. The adult is the networked <see cref="NetworkMantis"/>: online the host spawns it at the
    /// molt, offline <see cref="NetworkConnectUI"/> plays it on a private host. Runs before the live marsh starts its
    /// first life (scene-loaded comes after Awake and before Start), and does nothing in a marsh that already has a mantis.
    /// </summary>
    public static class MantisMarshSetup
    {
        /// <summary>How far above the reeds' floor the adult appears after the molt; it drops to the ground.</summary>
        private const float EmergenceHeight = 0.6f;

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
                LiveMarsh live = top.GetComponentInChildren<LiveMarsh>(true);
                if (live == null) continue;
                Install(live);
                return;
            }
        }

        /// <summary>Adds the mantis to <paramref name="live"/>. Returns false when it has no mantis reeds or already has a mantis.</summary>
        public static bool Install(LiveMarsh live)
        {
            if (live == null || live.HasJuvenileFor(SpeciesId.PrayingMantis)) return false;
            HabitatZone reeds = Habitat(live, LifeStageId.Nymph);
            if (reeds == null) return false;
            MakeReal(reeds);
            MakeReal(Habitat(live, LifeStageId.Adult));

            var root = new GameObject("MantisNymph");
            root.SetActive(false);
            SceneManager.MoveGameObjectToScene(root, live.gameObject.scene);
            root.transform.position = reeds.transform.position;
            MantisPlaceholderBody.BuildNymph(root.transform);
            MantisNymphController nymph = root.AddComponent<MantisNymphController>();
            nymph.Configure(reeds);
            nymph.RainMultiplier = () => MarshSight.RainMultiplier;

            var systems = new GameObject("MantisNymphSystems");
            SceneManager.MoveGameObjectToScene(systems, live.gameObject.scene);
            MantisNymphHUD hud = systems.AddComponent<MantisNymphHUD>();
            hud.Configure(nymph);
            hud.enabled = false;
            ReedCritterSpawner critters = systems.AddComponent<ReedCritterSpawner>();
            critters.Configure(reeds, nymph);
            critters.enabled = false;

            TopDownCamera topDown = Object.FindAnyObjectByType<TopDownCamera>(FindObjectsInactive.Include);
            ChaseCamera chase = Object.FindAnyObjectByType<ChaseCamera>(FindObjectsInactive.Include);
            var bodies = new LiveMarsh.SpeciesBodies
            {
                species = SpeciesId.PrayingMantis,
                juvenileBody = root,
                adultBody = null,
                juvenileOnly = topDown != null ? new Behaviour[] { topDown, hud, critters } : new Behaviour[] { hud, critters },
                adultOnly = chase != null ? new Behaviour[] { chase } : new Behaviour[0],
                emergenceHeight = EmergenceHeight,
            };
            return live.AddSpecies(bodies);
        }

        /// <summary>The marsh's mantis habitat for a stage, placeholder or not.</summary>
        private static HabitatZone Habitat(LiveMarsh live, LifeStageId stage)
        {
            HabitatZone[] zones = live.GetComponentsInChildren<HabitatZone>(true);
            for (int i = 0; i < zones.Length; i++)
                if (zones[i].Matches(SpeciesId.PrayingMantis, stage)) return zones[i];
            return null;
        }

        private static void MakeReal(HabitatZone zone)
        {
            if (zone == null || !zone.IsPlaceholder) return;
            zone.Configure(zone.Species, zone.Stage, zone.Size, zone.SpawnHeight, false);
        }
    }
}
