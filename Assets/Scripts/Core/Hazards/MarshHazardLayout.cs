using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where hazard plants grow in one scene: a plant type and a spot for each. Every machine places the same plants from
    /// this list in the same order, so a plant's index names it in network messages. Data only, at
    /// Resources/Hazards/MarshHazardLayout. Scattered by Dragonfly Hunter > Build Hazard Plants and Food Settings; move,
    /// add or remove entries by hand afterwards if you like (rebuilding scatters again).
    /// </summary>
    [CreateAssetMenu(fileName = "MarshHazardLayout", menuName = "Dragonfly Hunter/Hazard Layout")]
    public sealed class MarshHazardLayout : ScriptableObject
    {
        public const string ResourcePath = HazardPlant.ResourceFolder + "/MarshHazardLayout";

        [Serializable]
        public struct Placement
        {
            public HazardPlant plant;
            public Vector3 position;
            [Tooltip("Turn about the vertical axis, in degrees.")]
            public float yaw;
            [Tooltip("Drawn size on top of the plant's own visual scale. The reach does not change.")]
            public float scale;
        }

        [Tooltip("The scene these plants grow in. Other scenes (the Arena, the nymph sandbox) get none.")]
        [SerializeField] private string sceneName = "MarshRun";
        [SerializeField] private List<Placement> placements = new List<Placement>();

        public string SceneName => sceneName;
        public IReadOnlyList<Placement> Placements => placements;

        public void Set(string scene, List<Placement> list)
        {
            sceneName = scene;
            placements = list ?? new List<Placement>();
        }

        public static MarshHazardLayout Load() => Resources.Load<MarshHazardLayout>(ResourcePath);
    }
}
