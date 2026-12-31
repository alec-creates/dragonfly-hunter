using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The lone cattail in the apex territory that a crowned mantis lays its egg case on (<see cref="OothecaReedSpot"/>), and
    /// the case once this machine's player has laid one. Looks only: every machine builds its own from the layout.
    /// </summary>
    public sealed class OothecaReed : MonoBehaviour
    {
        private const float Height = 2.4f;
        private const float Thickness = 0.09f;
        private const float CaseHeight = 0.9f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color Foam = new Color(0.72f, 0.58f, 0.36f);

        private Material material;
        private GameObject eggCase;

        /// <summary>World X/Z of the reed's foot.</summary>
        public Vector2 Spot { get; private set; }

        /// <summary>World position of the reed's tip, for the HUD's marker.</summary>
        public Vector3 Tip { get; private set; }

        public static OothecaReed Build(Transform parent, MarshLayout layout)
        {
            var root = new GameObject("OothecaReed");
            root.transform.SetParent(parent, false);
            OothecaReed reed = root.AddComponent<OothecaReed>();
            reed.Make(layout);
            return reed;
        }

        /// <summary>The local mantis laid: its egg case stays on the reed for as long as this marsh does.</summary>
        public void ShowEggCase()
        {
            if (eggCase != null) eggCase.SetActive(true);
        }

        private void Make(MarshLayout layout)
        {
            Spot = OothecaReedSpot.Find(layout);
            float ground = MarshLayoutQueries.GroundAt(layout, Spot);
            float surface = MarshLayoutQueries.SurfaceAt(layout, Spot);
            transform.position = new Vector3(Spot.x, ground, Spot.y);
            float top = surface - ground + Height;
            Tip = transform.position + Vector3.up * top;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;
            material = new Material(shader) { name = "OothecaReed (runtime)" };
            MarshPalette palette = MarshPalette.Load();
            Part("Stem", PrimitiveType.Cylinder, top * 0.5f, new Vector3(Thickness, top * 0.5f, Thickness), palette.mantisReeds.tipColor);
            Part("Head", PrimitiveType.Capsule, top - 0.35f, new Vector3(0.2f, 0.25f, 0.2f), palette.cattailHead.tipColor);
            eggCase = Part("EggCase", PrimitiveType.Sphere, surface - ground + CaseHeight, new Vector3(0.28f, 0.45f, 0.28f), Foam);
            eggCase.SetActive(false);
        }

        private GameObject Part(string part, PrimitiveType shape, float height, Vector3 scale, Color color)
        {
            GameObject go = MarshSpawner.MeshObject(part, transform, LowPolyMesh.Primitive(shape), material);
            go.transform.localPosition = Vector3.up * height;
            go.transform.localScale = scale;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            go.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            return go;
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
