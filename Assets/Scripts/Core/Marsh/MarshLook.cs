using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The materials a generated marsh is drawn with, at Resources/MarshLook. Data only: references to the marsh's
    /// existing materials plus the terrarium glass, so builds include them. Made by Dragonfly Hunter > Build Marsh
    /// Generation Assets. The glass's numbers (fade-in distance, bounce) live on <see cref="MarshGenSettings"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "MarshLook", menuName = "Dragonfly Hunter/Marsh Look")]
    public sealed class MarshLook : ScriptableObject
    {
        public const string ResourcePath = "MarshLook";

        [Header("Ground and water")]
        [Tooltip("Copied at runtime; the copy gets a colour map painted for each marsh.")]
        [SerializeField] private Material ground;
        [SerializeField] private Material water;
        [SerializeField] private Material goalWater;

        [Header("Scenery")]
        [Tooltip("Reed blade materials (WindFoliage). Each reed bed picks one.")]
        [SerializeField] private Material[] reeds = new Material[0];
        [SerializeField] private Material log;
        [SerializeField] private Material rock;

        [Header("Food")]
        [SerializeField] private Material nectarPetal;
        [SerializeField] private Material rareBloomPetal;
        [SerializeField] private Material flowerStem;
        [SerializeField] private Material leaf;

        [Header("Broad leaves (WindFoliage)")]
        [SerializeField] private Material skunkCabbage;
        [SerializeField] private Material arrowhead;
        [Tooltip("Template for Broad Fern fronds; each fern recolours a copy.")]
        [SerializeField] private Material fernFrond;

        [Header("Terrarium")]
        [SerializeField] private Material glass;

        public Material Ground => ground;
        public Material Water => water;
        public Material GoalWater => goalWater != null ? goalWater : water;
        public Material[] Reeds => reeds;
        public Material Log => log;
        public Material Rock => rock;
        public Material NectarPetal => nectarPetal;
        public Material RareBloomPetal => rareBloomPetal != null ? rareBloomPetal : nectarPetal;
        public Material FlowerStem => flowerStem;
        public Material Leaf => leaf;
        public Material Glass => glass;
        public Material SkunkCabbage => skunkCabbage;
        public Material Arrowhead => arrowhead;
        public Material FernFrond => fernFrond;

        /// <summary>WindFoliage's per-material switch that hides a broad leaf between a close chase camera and its creature.</summary>
        public static readonly int ClearSightId = Shader.PropertyToID("_ClearSight");

        /// <summary>Marks <paramref name="material"/> as a broad leaf (skunk cabbage, arrowhead, fern frond): a close chase
        /// camera hides it where it would cover the creature, since bending it aside is not enough. Null-safe.</summary>
        public static void MarkBroadLeaf(Material material)
        {
            if (material != null && material.HasProperty(ClearSightId)) material.SetFloat(ClearSightId, 1f);
        }

        public void SetBroadLeaves(Material skunkCabbageMat, Material arrowheadMat, Material fernFrondMat)
        {
            skunkCabbage = skunkCabbageMat;
            arrowhead = arrowheadMat;
            fernFrond = fernFrondMat;
        }

        public void Set(Material groundMat, Material waterMat, Material goalWaterMat, Material[] reedMats, Material logMat,
                        Material rockMat, Material petalMat, Material rarePetalMat, Material stemMat,
                        Material leafMat, Material glassMat)
        {
            ground = groundMat;
            water = waterMat;
            goalWater = goalWaterMat;
            reeds = reedMats ?? new Material[0];
            log = logMat;
            rock = rockMat;
            nectarPetal = petalMat;
            rareBloomPetal = rarePetalMat;
            flowerStem = stemMat;
            leaf = leafMat;
            glass = glassMat;
        }

        public static MarshLook Load() => Resources.Load<MarshLook>(ResourcePath);
    }
}
