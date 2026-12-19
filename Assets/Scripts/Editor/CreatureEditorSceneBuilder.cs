using DragonflyHunter.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static DragonflyHunter.EditorTools.SceneBuildUtils;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/CreatureEditor.unity, the sandbox Creature Editor opened from the Main Menu's Customize: a
    /// style B studio (a warm key light, a cool fill and a rim so the faceted body reads plane by plane, flat ambient, a
    /// low faceted plinth on a muted backdrop, no post grade), the orbit camera, the <see cref="CreatureEditorRig"/> that
    /// draws the creature and the <see cref="CreatureEditorScreen"/> that runs it. Adds the scene to Build Settings.
    /// </summary>
    public static class CreatureEditorSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/CreatureEditor.unity";

        /// <summary>Height of the creature's body space above the studio floor (world y = 0) its legs stand on.</summary>
        public const float StandHeight = 0.3f;

        private static readonly Color Backdrop = new Color32(0x1B, 0x26, 0x25, 0xFF);

        [MenuItem("Dragonfly Hunter/Build Creature Editor Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        /// <summary>Builds and saves the scene without asking (for the command line).</summary>
        public static void Build()
        {
            Material body = MakeShinyMaterial("CreatureEditorBody", new Color(0.2f, 0.47f, 0.52f), 0f, 0.28f);
            Material part = MakeShinyMaterial("CreatureEditorPart", new Color(0.91f, 0.89f, 0.82f), 0f, 0.25f);
            Material peg = MakeMaterial("CreatureEditorPeg", new Color(0.93f, 0.92f, 0.88f), true);
            Material plinth = MakeShinyMaterial("CreatureEditorPlinth", new Color(0.22f, 0.27f, 0.25f), 0f, 0.1f);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Flat, slightly cool ambient so shadowed facets stay readable without lifting the darks into grey.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.42f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.25f, 0.28f, 0.27f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.13f, 0.12f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            Light key = MakeLight("Key Light", new Color(1f, 0.93f, 0.82f), 1.15f, new Vector3(42f, -140f, 0f), LightShadows.Soft);
            key.shadowStrength = 0.6f;
            MakeLight("Fill Light", new Color(0.66f, 0.78f, 0.86f), 0.35f, new Vector3(18f, 60f, 0f), LightShadows.None);
            MakeLight("Rim Light", new Color(0.86f, 0.92f, 1f), 0.5f, new Vector3(-25f, 10f, 0f), LightShadows.None);

            var camGo = new GameObject("Studio Camera") { tag = "MainCamera" };
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Backdrop;
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 100f;
            camGo.AddComponent<AudioListener>();
            CreatureEditorCamera orbit = camGo.AddComponent<CreatureEditorCamera>();

            // The creature stands above the studio floor (world y = 0, the plinth's top) that its legs reach down to.
            var rigGo = new GameObject("Creature");
            rigGo.transform.position = new Vector3(0f, StandHeight, 0f);
            CreatureEditorRig rig = rigGo.AddComponent<CreatureEditorRig>();
            SetRef(rig, "bodyMaterial", body);
            SetRef(rig, "partMaterial", part);
            SetRef(rig, "pegMaterial", peg);

            // A low faceted plinth under the creature so it reads as standing in a studio, not floating in a void.
            var plinthGo = new GameObject("Plinth");
            plinthGo.AddComponent<MeshFilter>().sharedMesh = AssetMesh();
            plinthGo.AddComponent<MeshRenderer>().sharedMaterial = plinth;
            plinthGo.transform.position = new Vector3(0f, -0.12f, -0.2f);
            plinthGo.transform.localScale = new Vector3(2.6f, 0.12f, 2.6f);

            var screenGo = new GameObject("CreatureEditor");
            CreatureEditorScreen screen = screenGo.AddComponent<CreatureEditorScreen>();
            SetRef(screen, "rig", rig);
            SetRef(screen, "studioCamera", orbit);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("Dragonfly Hunter: built " + ScenePath + " and added it to Build Settings.");
        }

        private static Light MakeLight(string name, Color color, float intensity, Vector3 euler, LightShadows shadows)
        {
            var go = new GameObject(name);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows;
            go.transform.rotation = Quaternion.Euler(euler);
            return light;
        }

        // The plinth uses the built-in cylinder mesh (asset-backed, so the scene keeps the reference); its flat top
        // and the key light's soft shadow are enough to ground the creature.
        private static Mesh AssetMesh() => Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
    }
}
