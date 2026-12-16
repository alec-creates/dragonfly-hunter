using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// What the local player's parts build does on this machine, apart from stats (which <see cref="Traits.Get"/> folds in):
    /// shows the build on the offline adult body (online, the networked bug shows the build the host replicated), tells
    /// <see cref="GameSession.BuildConditions"/> the light (day or dusk) and what the local flyer is doing (still, slow,
    /// fast, darting, in the mantis reeds; see <see cref="PartConditions"/>, with "still" from the shared
    /// <see cref="StillnessTracker"/> so part effects agree with mantis camouflage), and runs Night Vision Eyes. Night vision is
    /// a view for this player only: after <see cref="MarshDayCycle"/> sets the light each frame, it lifts the fog and the
    /// darkness at dusk, more the deeper the dusk, at <see cref="PartBuild.AbilityStrength"/> on a foreign body.
    /// Created automatically and kept across scene loads.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class LocalBuildEffects : MonoBehaviour
    {
        /// <summary>Share of the dusk fog that night vision clears at full strength.</summary>
        private const float FogLift = 0.7f;
        /// <summary>How much brighter the ambient light gets at full strength, before the green tint.</summary>
        private const float AmbientLift = 1.6f;
        private static readonly Color NightTint = new Color(0.10f, 0.22f, 0.10f);

        private readonly List<string> ids = new List<string>(6);
        private readonly StillnessTracker stillness = new StillnessTracker();
        private LiveMarsh liveMarsh;
        private MarshDayCycle dayCycle;
        private ChaseCamera chase;
        private HabitatZone reeds;
        private float nextSearch;
        private GameObject dressedBody;
        private PartBuild dressedBuild;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("LocalBuildEffects");
            go.AddComponent<LocalBuildEffects>();
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
            if (!GameSession.Exists) return;
            FindScene();
            GameSession session = GameSession.Instance;
            session.BuildConditions = Conditions();
            DressOfflineAdult(session);
        }

        private void LateUpdate()
        {
            if (!GameSession.Exists || dayCycle == null || !GameSession.Instance.InAdultStage) return;
            float strength = GameSession.Instance.LocalBuild.AbilityStrength(PartAbility.NightVision);
            float lift = strength * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.85f, dayCycle.Dusk));
            if (lift <= 0f) return;
            RenderSettings.fogDensity *= 1f - FogLift * lift;
            RenderSettings.ambientSkyColor = Lift(RenderSettings.ambientSkyColor, lift);
            RenderSettings.ambientEquatorColor = Lift(RenderSettings.ambientEquatorColor, lift);
            RenderSettings.ambientGroundColor = Lift(RenderSettings.ambientGroundColor, lift);
        }

        private static Color Lift(Color color, float lift)
        {
            Color lifted = Color.Lerp(color, color * (1f + AmbientLift) + NightTint, lift);
            lifted.a = color.a;
            return lifted;
        }

        private void FindScene()
        {
            if (liveMarsh != null && dayCycle != null && chase != null) return;
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 1f;
            if (liveMarsh == null) liveMarsh = FindAnyObjectByType<LiveMarsh>();
            if (dayCycle == null) dayCycle = FindAnyObjectByType<MarshDayCycle>();
            if (chase == null) chase = FindAnyObjectByType<ChaseCamera>();
            if (reeds == null && liveMarsh != null) reeds = liveMarsh.FindHabitat(SpeciesId.PrayingMantis, LifeStageId.Adult);
        }

        private PartCondition Conditions()
        {
            PartCondition light = PartConditions.FromLight(dayCycle != null ? dayCycle.Dusk : 0f);
            IChaseTarget flyer = chase != null ? chase.Following : null;
            if (flyer == null) return light;
            Vector3 position = flyer.transform.position;
            bool inReeds = reeds != null && reeds.Contains(position);
            float speed = flyer.Velocity.magnitude;
            stillness.Tick(Time.deltaTime, speed, flyer.IsDarting);
            return light | PartConditions.FromMotion(stillness, speed, flyer.IsDarting, inReeds);
        }

        /// <summary>The offline adult (the scene's own body) wears the lineage's build; re-dressed when either changes.</summary>
        private void DressOfflineAdult(GameSession session)
        {
            GameObject body = liveMarsh != null ? liveMarsh.ActiveAdultBody : null;
            if (body == null) return;
            PartBuild build = session.LocalBuild;
            if (body == dressedBody && build == dressedBuild) return;
            dressedBody = body;
            dressedBuild = build;
            build.CopyPartIds(ids);
            PartLooks.Ensure(body).Apply(liveMarsh.CurrentSpecies, ids);
        }
    }
}
