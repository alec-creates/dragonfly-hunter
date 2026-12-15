using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using DragonflyHunter.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static DragonflyHunter.EditorTools.SceneBuildUtils;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Builds the PvP arena: a small closed clearing in the marsh with rocks, logs and reed clumps for cover, the
    /// marsh's light and sky, invisible walls and a ceiling, one networked dragonfly per player and the
    /// <see cref="ArenaDirector"/> that runs the best-of-5. No NPCs, birds, fish, food or saves. Reuses the marsh's
    /// materials, sky, post profile and player prefab, so build the Marsh Run scene first.
    /// </summary>
    public static class ArenaSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/" + GameSession.ArenaScene + ".unity";

        private const float HalfSize = 18f;
        private const float Ceiling = 14f;
        private const float SpawnRadius = 13f;
        private const float SpawnHeight = 3f;
        private const int SpawnCount = ArenaSessionConfig.MaxPlayers;

        [MenuItem("Dragonfly Hunter/Build Arena Scene")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var player = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkPrefabBuilder.PlayerPrefabPath);
            if (player == null)
            {
                Debug.LogError("Dragonfly Hunter: build the Marsh Run scene first; the arena uses its networked dragonfly.");
                return;
            }

            Material ground = Existing("MarshGround", new Color(0.36f, 0.40f, 0.24f));
            Material grass = Existing("MarshGrass", new Color(0.36f, 0.52f, 0.22f));
            Material rock = Existing("Rock", new Color(0.48f, 0.49f, 0.46f));
            Material bark = Existing("LogBark", new Color(0.36f, 0.27f, 0.18f));
            Material moss = Existing("Moss", new Color(0.30f, 0.44f, 0.18f));
            Material reed = Existing("Reeds", new Color(0.35f, 0.60f, 0.25f));
            Material reedStraw = Existing("ReedStraw", new Color(0.62f, 0.56f, 0.34f));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var world = new GameObject("Arena").transform;
            MarshAtmosphereBuilder.BuildForArena(world);
            BuildGround(world, ground, grass);
            BuildBorder(world, reed, reedStraw);
            BuildWalls(world);
            BuildCover(world, rock, bark, moss, reed);

            Transform[] spawns = BuildSpawnPoints(world);
            var overview = new GameObject("Overview").transform;
            overview.SetParent(world, false);
            overview.SetPositionAndRotation(new Vector3(0f, Ceiling - 1.5f, -HalfSize + 1.5f), Quaternion.Euler(32f, 0f, 0f));

            BuildCamera(overview);
            NetworkPrefabBuilder.AddNetworkManager(player);

            var systems = new GameObject("ArenaSystems");
            ArenaDirector director = systems.AddComponent<ArenaDirector>();
            SetRefArray(director, "spawnPoints", spawns);
            SetRef(director, "overview", overview);
            SetRef(systems.AddComponent<ArenaScreens>(), "director", director);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("Dragonfly Hunter: built " + ScenePath + ". Open it from the Main Menu's Arena item, or Play this scene directly.");
        }

        /// <summary>The marsh material if it exists, or a plain one made with that name.</summary>
        private static Material Existing(string name, Color fallback)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/" + name + ".mat");
            return mat != null ? mat : MakeMaterial(name, fallback);
        }

        private static void BuildGround(Transform parent, Material ground, Material grass)
        {
            GameObject floor = Visual(PrimitiveType.Plane, parent, ground, "Ground");
            floor.transform.localScale = new Vector3(8f, 1f, 8f); // 80 x 80 m, past the reeds so no edge shows
            floor.isStatic = true;

            // Low grass tufts scattered over the clearing, no colliders.
            var rng = new System.Random(4242);
            var tufts = new GameObject("Grass").transform;
            tufts.SetParent(parent, false);
            for (int i = 0; i < 70; i++)
            {
                GameObject tuft = Visual(PrimitiveType.Cube, tufts, grass, "Tuft");
                Object.DestroyImmediate(tuft.GetComponent<Collider>());
                float h = Range(rng, 0.15f, 0.45f);
                tuft.transform.localPosition = new Vector3(Range(rng, -HalfSize, HalfSize), h * 0.5f, Range(rng, -HalfSize, HalfSize));
                tuft.transform.localRotation = Quaternion.Euler(0f, Range(rng, 0f, 90f), 0f);
                tuft.transform.localScale = new Vector3(Range(rng, 0.4f, 0.9f), h, Range(rng, 0.4f, 0.9f));
                tuft.isStatic = true;
            }
        }

        /// <summary>A dense reed wall around the clearing that reads as its edge. Looks only: the walls stop bugs.</summary>
        private static void BuildBorder(Transform parent, Material reed, Material straw)
        {
            var rng = new System.Random(7);
            var border = new GameObject("ReedBorder").transform;
            border.SetParent(parent, false);
            const float spacing = 0.9f;
            int perSide = Mathf.CeilToInt(HalfSize * 2f / spacing);
            for (int side = 0; side < 4; side++)
            {
                for (int i = 0; i <= perSide; i++)
                {
                    float along = -HalfSize + i * spacing;
                    for (int row = 0; row < 2; row++)
                    {
                        float outward = HalfSize + 0.6f + row * 1.1f + Range(rng, -0.3f, 0.3f);
                        float a = along + Range(rng, -0.35f, 0.35f);
                        Vector3 p = side switch
                        {
                            0 => new Vector3(a, 0f, outward),
                            1 => new Vector3(a, 0f, -outward),
                            2 => new Vector3(outward, 0f, a),
                            _ => new Vector3(-outward, 0f, a),
                        };
                        float h = Range(rng, Ceiling * 0.7f, Ceiling * 1.1f);
                        GameObject stalk = Visual(PrimitiveType.Cylinder, border, rng.NextDouble() < 0.25 ? straw : reed, "Reed");
                        Object.DestroyImmediate(stalk.GetComponent<Collider>());
                        stalk.transform.localPosition = p + Vector3.up * (h * 0.5f);
                        stalk.transform.localRotation = Quaternion.Euler(Range(rng, -4f, 4f), 0f, Range(rng, -4f, 4f));
                        stalk.transform.localScale = new Vector3(0.22f, h * 0.5f, 0.22f);
                        stalk.isStatic = true;
                    }
                }
            }
        }

        /// <summary>Invisible walls and a ceiling that keep every bug inside the clearing.</summary>
        private static void BuildWalls(Transform parent)
        {
            var walls = new GameObject("Walls").transform;
            walls.SetParent(parent, false);
            const float thick = 2f;
            float span = HalfSize * 2f + thick * 2f;
            Wall(walls, "North", new Vector3(0f, Ceiling * 0.5f, HalfSize + thick * 0.5f), new Vector3(span, Ceiling + 4f, thick));
            Wall(walls, "South", new Vector3(0f, Ceiling * 0.5f, -HalfSize - thick * 0.5f), new Vector3(span, Ceiling + 4f, thick));
            Wall(walls, "East", new Vector3(HalfSize + thick * 0.5f, Ceiling * 0.5f, 0f), new Vector3(thick, Ceiling + 4f, span));
            Wall(walls, "West", new Vector3(-HalfSize - thick * 0.5f, Ceiling * 0.5f, 0f), new Vector3(thick, Ceiling + 4f, span));
            Wall(walls, "Ceiling", new Vector3(0f, Ceiling + thick * 0.5f, 0f), new Vector3(span, thick, span));
        }

        private static void Wall(Transform parent, string name, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.AddComponent<BoxCollider>().size = size;
            go.isStatic = true;
        }

        /// <summary>Rocks, fallen logs and reed clumps to break line of sight and dash around. All solid.</summary>
        private static void BuildCover(Transform parent, Material rock, Material bark, Material moss, Material reed)
        {
            var cover = new GameObject("Cover").transform;
            cover.SetParent(parent, false);

            // A mossy boulder pile in the middle.
            Boulder(cover, rock, new Vector3(0f, 1.1f, 0f), new Vector3(4.2f, 2.6f, 3.6f), 20f);
            Boulder(cover, rock, new Vector3(1.8f, 0.7f, 1.6f), new Vector3(2.2f, 1.6f, 2f), 65f);
            Boulder(cover, moss, new Vector3(-0.4f, 2.4f, 0.2f), new Vector3(2.6f, 0.5f, 2.2f), 10f);

            // Four boulders on the diagonals.
            Boulder(cover, rock, new Vector3(9f, 1.2f, 9f), new Vector3(3f, 3.2f, 2.6f), 35f);
            Boulder(cover, rock, new Vector3(-9.5f, 1f, 8f), new Vector3(2.6f, 2.4f, 3f), 110f);
            Boulder(cover, rock, new Vector3(8f, 0.9f, -9.5f), new Vector3(2.8f, 2.2f, 2.4f), 200f);
            Boulder(cover, rock, new Vector3(-8.5f, 1.3f, -8.5f), new Vector3(3.2f, 3f, 2.8f), 300f);

            // Fallen logs across the lanes between them, one raised on a rock to fly under.
            Log(cover, bark, moss, new Vector3(0f, 0.6f, 10.5f), 9f, 0.6f, 80f, 0f);
            Log(cover, bark, moss, new Vector3(0f, 0.6f, -10.5f), 8f, 0.55f, 100f, 0f);
            Log(cover, bark, moss, new Vector3(11f, 2.2f, 0f), 10f, 0.5f, 5f, 12f);
            Boulder(cover, rock, new Vector3(11f, 0.9f, 3.8f), new Vector3(1.6f, 1.8f, 1.6f), 0f);
            Log(cover, bark, moss, new Vector3(-11f, 0.55f, 0f), 7f, 0.5f, -10f, 0f);

            // Reed clumps to weave through.
            var rng = new System.Random(99);
            Vector2[] clumps = { new(5f, 4.5f), new(-5f, -4f), new(-4.5f, 5.5f), new(5f, -5f), new(14f, 13f), new(-14f, -13.5f), new(-14f, 13f), new(13.5f, -14f) };
            foreach (Vector2 c in clumps)
            {
                var clump = new GameObject("ReedClump").transform;
                clump.SetParent(cover, false);
                clump.localPosition = new Vector3(c.x, 0f, c.y);
                for (int i = 0; i < 7; i++)
                {
                    float h = Range(rng, 4f, 9f);
                    GameObject stalk = Visual(PrimitiveType.Cylinder, clump, reed, "Reed");
                    stalk.transform.localPosition = new Vector3(Range(rng, -1.2f, 1.2f), h * 0.5f, Range(rng, -1.2f, 1.2f));
                    stalk.transform.localScale = new Vector3(0.28f, h * 0.5f, 0.28f);
                    stalk.isStatic = true;
                }
            }
        }

        private static void Boulder(Transform parent, Material mat, Vector3 position, Vector3 size, float yaw)
        {
            GameObject go = Visual(PrimitiveType.Sphere, parent, mat, "Boulder");
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = size;
            go.isStatic = true;
        }

        private static void Log(Transform parent, Material bark, Material moss, Vector3 position, float length, float radius, float yaw, float tilt)
        {
            GameObject go = Visual(PrimitiveType.Cylinder, parent, bark, "Log");
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 90f + tilt);
            go.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
            go.isStatic = true;

            GameObject cap = Visual(PrimitiveType.Cube, go.transform, moss, "Moss");
            Object.DestroyImmediate(cap.GetComponent<Collider>());
            cap.transform.localPosition = new Vector3(-0.42f, 0f, 0f);
            cap.transform.localScale = new Vector3(0.25f, 0.7f, 0.6f);
            cap.isStatic = true;
        }

        /// <summary>Spawn points on a ring, each facing the middle.</summary>
        private static Transform[] BuildSpawnPoints(Transform parent)
        {
            var root = new GameObject("SpawnPoints").transform;
            root.SetParent(parent, false);
            var points = new List<Transform>(SpawnCount);
            for (int i = 0; i < SpawnCount; i++)
            {
                // Alternate sides so the first two players start opposite each other.
                float angle = (i % 2 == 0 ? 0f : 180f) + (i / 2) * 45f;
                Quaternion around = Quaternion.Euler(0f, angle, 0f);
                var point = new GameObject("Spawn" + (i + 1)).transform;
                point.SetParent(root, false);
                point.localPosition = around * new Vector3(0f, 0f, -SpawnRadius) + Vector3.up * SpawnHeight;
                point.localRotation = around;
                points.Add(point);
            }
            return points.ToArray();
        }

        private static void BuildCamera(Transform overview)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 300f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.SetPositionAndRotation(overview.position, overview.rotation);
            camGo.AddComponent<ChaseCamera>();
        }

        private static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);
    }
}
