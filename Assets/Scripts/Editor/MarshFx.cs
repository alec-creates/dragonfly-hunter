using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.EditorTools
{
    /// <summary>Transparent materials and the soft textures the marsh's particles, shafts and shadows share.</summary>
    internal static class MarshFx
    {
        private static Texture2D softDot;
        private static Texture2D ring;

        /// <summary>A round blob fading to nothing at its edge.</summary>
        public static Texture2D SoftDot => softDot != null ? softDot : softDot = ProceduralAssets.SaveTexture("SoftDot", 64, 64, (u, v) =>
        {
            float d = Mathf.Clamp01(new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f);
            float a = 1f - Mathf.SmoothStep(0f, 1f, d);
            return new Color(1f, 1f, 1f, a * a);
        }, alpha: true);

        /// <summary>A thin soft ring, for ripples.</summary>
        public static Texture2D Ring => ring != null ? ring : ring = ProceduralAssets.SaveTexture("RippleRing", 64, 64, (u, v) =>
        {
            float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) / 0.14f);
            return new Color(1f, 1f, 1f, a * a);
        }, alpha: true);

        /// <summary>Forget cached textures between builds (they are re-made each build).</summary>
        public static void Reset()
        {
            softDot = null;
            ring = null;
        }

        /// <summary>An unlit see-through material on URP's particle shader: alpha-blended, or additive for light.</summary>
        public static Material ParticleMaterial(string name, Texture2D texture, Color color, bool additive, bool twoSided = false)
        {
            SceneBuildUtils.EnsureFolder(SceneBuildUtils.MaterialFolder);
            string path = $"{SceneBuildUtils.MaterialFolder}/{name}.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Material mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                UnityEditor.AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", texture);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", twoSided ? (float)CullMode.Off : (float)CullMode.Back);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;
            UnityEditor.EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A looping particle system with nothing switched on but what the caller sets.</summary>
        public static ParticleSystem NewParticles(string name, Transform parent, Material material, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            // A fresh system plays a default cone; stop it while it is set up.
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }
    }
}
