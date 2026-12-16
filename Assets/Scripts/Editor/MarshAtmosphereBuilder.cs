using System.Collections.Generic;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static DragonflyHunter.EditorTools.MarshSceneLayout;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Light, air and sound for the marsh: one soft key light that the <see cref="MarshDayCycle"/> walks from day
    /// through sunset to a moonlit dusk, a sky and fog that follow it, gentle bloom, sunbeams through the reeds,
    /// glowing fungi with a few tiny lights, firefly swarms, gnats, drifting pollen, and layered ambient loops.
    /// Everything is cheap: one shadowed light, three unshadowed point lights at most, small particle counts.
    /// </summary>
    internal static class MarshAtmosphereBuilder
    {
        private const string PostProfilePath = "Assets/Settings/MarshPost.asset";

        public static MarshDayCycle Build(Transform parent)
        {
            var root = new GameObject("Atmosphere").transform;
            root.SetParent(parent, false);

            var sunGo = new GameObject("KeyLight");
            sunGo.transform.SetParent(root, false);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;

            MarshDayCycle cycle = sunGo.AddComponent<MarshDayCycle>();
            cycle.SetDefaultLooks();
            SceneBuildUtils.SetRef(cycle, "keyLight", sun);
            SceneBuildUtils.SetRef(sunGo.AddComponent<DayCycleNetClock>(), "cycle", cycle);
            ApplyDayLookToScene(sun, MakeSky());

            BuildPostVolume(root, MakePostProfile());
            BuildLightShafts(root, cycle);
            BuildGlow(root, cycle);
            BuildFireflies(root, cycle);
            BuildGnats(root);
            BuildPollen(root, cycle);
            BuildAmbience(root, cycle);
            return cycle;
        }

        /// <summary>
        /// The marsh's light for a small arena: the same key light, day cycle, sky, fog, post and ambience, without
        /// the route-wide shafts, glows and swarms. Reuses the saved sky and post profile so the marsh keeps them.
        /// </summary>
        public static MarshDayCycle BuildForArena(Transform parent)
        {
            var root = new GameObject("Atmosphere").transform;
            root.SetParent(parent, false);

            var sunGo = new GameObject("KeyLight");
            sunGo.transform.SetParent(root, false);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;

            MarshDayCycle cycle = sunGo.AddComponent<MarshDayCycle>();
            cycle.SetDefaultLooks();
            SceneBuildUtils.SetRef(cycle, "keyLight", sun);
            SceneBuildUtils.SetRef(sunGo.AddComponent<DayCycleNetClock>(), "cycle", cycle);

            string skyPath = SceneBuildUtils.MaterialFolder + "/MarshSky.mat";
            Material sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            ApplyDayLookToScene(sun, sky != null ? sky : MakeSky());
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
            BuildPostVolume(root, profile != null ? profile : MakePostProfile());
            BuildAmbience(root, cycle);
            return cycle;
        }

        /// <summary>The bird's warning call, made once and kept if replaced by hand.</summary>
        public static AudioClip BirdCall() =>
            ProceduralAssets.SaveWavIfMissing("BirdCall", MarshAudioSynth.SampleRate, MarshAudioSynth.BirdCall);

        /// <summary>The soft dark blob a diving bird casts on the ground.</summary>
        public static Material BirdShadowMaterial() =>
            MarshFx.ParticleMaterial("BirdShadow", MarshFx.SoftDot, new Color(0.02f, 0.03f, 0.02f, 1f), additive: false);

        /// <summary>The scene's saved lighting matches the day look, so the Editor view is right before Play.</summary>
        private static void ApplyDayLookToScene(Light sun, Material sky)
        {
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.25f;
            sun.transform.rotation = Quaternion.Euler(52f, -30f, 0f);

            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.64f, 0.70f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.52f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.24f, 0.18f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.66f, 0.74f, 0.74f);
            RenderSettings.fogDensity = 0.0055f;
        }

        /// <summary>The procedural marsh sky, made fresh.</summary>
        private static Material MakeSky()
        {
            var sky = new Material(Shader.Find("Skybox/Procedural"));
            string skyPath = SceneBuildUtils.MaterialFolder + "/MarshSky.mat";
            AssetDatabase.DeleteAsset(skyPath);
            AssetDatabase.CreateAsset(sky, skyPath);
            sky.SetFloat("_SunDisk", 2f);
            sky.SetFloat("_SunSize", 0.03f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 0.8f);
            sky.SetColor("_SkyTint", new Color(0.52f, 0.60f, 0.66f));
            sky.SetColor("_GroundColor", new Color(0.66f, 0.74f, 0.74f));
            sky.SetFloat("_Exposure", 1.15f);
            return sky;
        }

        /// <summary>Gentle bloom so glows read, and a neutral tonemap. The threat volume sits above this one.</summary>
        private static VolumeProfile MakePostProfile()
        {
            AssetDatabase.DeleteAsset(PostProfilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, PostProfilePath);

            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1f);
            bloom.intensity.Override(0.6f);
            bloom.scatter.Override(0.65f);
            var tonemap = profile.Add<Tonemapping>();
            tonemap.mode.Override(TonemappingMode.Neutral);
            foreach (VolumeComponent component in profile.components)
            {
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static void BuildPostVolume(Transform parent, VolumeProfile profile)
        {
            var go = new GameObject("MarshPostVolume");
            go.transform.SetParent(parent, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;
        }

        /// <summary>Long soft beams slanting down along the daytime sun, at a few spots along the route.</summary>
        private static void BuildLightShafts(Transform parent, MarshDayCycle cycle)
        {
            Texture2D beam = ProceduralAssets.SaveTexture("LightShaft", 64, 256, (u, v) =>
            {
                float across = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) * 2f), 1.6f);
                float along = Mathf.SmoothStep(0f, 1f, v / 0.25f) * Mathf.SmoothStep(0f, 1f, (1f - v) / 0.35f);
                return new Color(1f, 1f, 1f, across * along);
            }, alpha: true);
            Material mat = MarshFx.ParticleMaterial("LightShaft", beam, Color.white, additive: true, twoSided: true);

            var root = new GameObject("LightShafts").transform;
            root.SetParent(parent, false);
            Vector3 towardSun = -(Quaternion.Euler(52f, -30f, 0f) * Vector3.forward);
            Quaternion along = Quaternion.FromToRotation(Vector3.up, towardSun);
            Vector2[] spots = { new(-8f, -75f), new(14f, -52f), new(-16f, -20f), new(12f, 4f), new(-8f, 36f), new(20f, 44f), new(-24f, 54f), new(6f, 78f) };
            var renderers = new List<Renderer>();
            for (int i = 0; i < spots.Length; i++)
            {
                const float length = 24f;
                float width = 2.5f + (i % 3) * 0.8f;
                GameObject shaft = SceneBuildUtils.Visual(PrimitiveType.Quad, root, mat, "Shaft");
                shaft.transform.SetPositionAndRotation(new Vector3(spots[i].x, 0f, spots[i].y) + towardSun * (length * 0.5f), along);
                shaft.transform.localScale = new Vector3(width, length, 1f);
                Renderer r = shaft.GetComponent<Renderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                renderers.Add(r);
            }
            root.gameObject.AddComponent<LightShafts>().Configure(cycle, renderers.ToArray());
        }

        /// <summary>Glowing fungi and bulb plants along the shores and on the landmarks, plus three tiny lights.</summary>
        private static void BuildGlow(Transform parent, MarshDayCycle cycle)
        {
            Material stem = SceneBuildUtils.MakeMaterial("FungusStem", new Color(0.78f, 0.80f, 0.72f));
            Material cap = SceneBuildUtils.MakeGlowMaterial("GlowFungus", new Color(0.45f, 0.85f, 0.78f), new Color(0.25f, 1.6f, 1.25f));
            Material bulb = SceneBuildUtils.MakeGlowMaterial("GlowBulb", new Color(0.55f, 0.75f, 1f), new Color(0.45f, 0.9f, 2.3f));
            Material bulbStem = SceneBuildUtils.MakeMaterial("GlowBulbStem", new Color(0.26f, 0.42f, 0.24f));

            var root = new GameObject("Bioluminescence").transform;
            root.SetParent(parent, false);
            var batches = new MeshBatchSet(1000f);
            var rng = new System.Random(1357);
            GameObject sphereTemp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh sphere = sphereTemp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(sphereTemp);

            // Shore clusters: one or two per pond, just out of the water.
            Vector3[] water = AllWater();
            for (int w = 0; w < water.Length; w++)
            {
                int clusters = water[w].z > 13f ? 2 : 1;
                for (int c = 0; c < clusters; c++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float r = water[w].z * 0.5f + 1.2f;
                    var at = new Vector3(water[w].x + Mathf.Cos(a) * r, 0f, water[w].y + Mathf.Sin(a) * r);
                    if (Mathf.Abs(at.x) > HalfWidth - 2f || Mathf.Abs(at.z) > HalfLength - 2f) continue;
                    if ((c + w) % 2 == 0) FungusCluster(batches, stem, cap, rng, at);
                    else BulbCluster(batches, bulbStem, bulb, sphere, rng, at);
                }
            }
            // On and around the landmarks.
            Vector3 logTop = FallenLog + new Vector3(0f, 2.15f, 0f);
            FungusCluster(batches, stem, cap, rng, logTop);
            FungusCluster(batches, stem, cap, rng, DeadTree + new Vector3(1.4f, 0f, 0.6f));
            FungusCluster(batches, stem, cap, rng, BigRock + new Vector3(-4.6f, 0f, 2.2f));
            BulbCluster(batches, bulbStem, bulb, sphere, rng, new Vector3(LilyPond.x - 3f, 0f, LilyPond.y + LilyPond.z * 0.5f + 1.5f));

            List<MeshRenderer> renderers = batches.Emit(root, "Glow", castShadows: false);
            var glowing = new List<Renderer>();
            foreach (MeshRenderer r in renderers)
            {
                if (r.sharedMaterial == cap || r.sharedMaterial == bulb) glowing.Add(r);
            }

            Vector3[] lightSpots = { logTop + Vector3.up * 0.8f, DeadTree + new Vector3(1.4f, 1f, 0.6f), new Vector3(LilyPond.x, 1f, LilyPond.y + 4f) };
            var lights = new Light[lightSpots.Length];
            for (int i = 0; i < lightSpots.Length; i++)
            {
                var go = new GameObject("GlowLight");
                go.transform.SetParent(root, false);
                go.transform.position = lightSpots[i];
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 7f;
                l.color = new Color(0.40f, 1f, 0.85f);
                l.shadows = LightShadows.None;
                l.intensity = 0f;
                l.enabled = false;
                lights[i] = l;
            }
            root.gameObject.AddComponent<DuskGlow>().Configure(cycle, glowing.ToArray(), lights);
        }

        private static void FungusCluster(MeshBatchSet batches, Material stem, Material cap, System.Random rng, Vector3 at)
        {
            int count = 3 + rng.Next(4);
            for (int i = 0; i < count; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float d = (float)rng.NextDouble() * 0.7f;
                Vector3 p = at + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                float h = 0.15f + (float)rng.NextDouble() * 0.35f;
                float r = 0.14f + (float)rng.NextDouble() * 0.2f;
                Quaternion tilt = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * Quaternion.Euler((float)rng.NextDouble() * 12f, 0f, 0f);
                Matrix4x4 m = Matrix4x4.TRS(p, tilt, Vector3.one);
                batches.Get(stem, at).AddPrism(m, 6, r * 0.28f, r * 0.22f, h, 0f);
                batches.Get(cap, at).AddPrism(m * Matrix4x4.Translate(Vector3.up * h), 8, r, 0.03f, r * 0.55f, 0f, capBase: true);
            }
        }

        private static void BulbCluster(MeshBatchSet batches, Material stem, Material bulb, Mesh sphere, System.Random rng, Vector3 at)
        {
            int count = 3 + rng.Next(3);
            for (int i = 0; i < count; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float d = (float)rng.NextDouble() * 0.8f;
                Vector3 p = at + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                float h = 0.4f + (float)rng.NextDouble() * 0.6f;
                Quaternion bend = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * Quaternion.Euler(8f + (float)rng.NextDouble() * 14f, 0f, 0f);
                batches.Get(stem, at).AddPrism(Matrix4x4.TRS(p, bend, Vector3.one), 4, 0.025f, 0.015f, h, 0f);
                Vector3 top = p + bend * (Vector3.up * h);
                batches.Get(bulb, at).AddMesh(sphere, Matrix4x4.TRS(top, Quaternion.identity, Vector3.one * (0.12f + (float)rng.NextDouble() * 0.06f)));
            }
        }

        /// <summary>Firefly swarms by the water and the landmarks: a few blinking specks by day, many at dusk.</summary>
        private static void BuildFireflies(Transform parent, MarshDayCycle cycle)
        {
            Material mat = MarshFx.ParticleMaterial("Firefly", MarshFx.SoftDot, new Color(2.2f, 2.6f, 0.8f, 1f), additive: true);
            var root = new GameObject("Fireflies").transform;
            root.SetParent(parent, false);
            Vector3[] spots =
            {
                new Vector3(LilyPond.x, 1.6f, LilyPond.y),
                FallenLog + new Vector3(0f, 2.2f, 0f),
                new Vector3(12f, 1.8f, GoalPond.z - 14f),
                DeadTree + new Vector3(2f, 2.5f, 2f),
                new Vector3(16f, 1.5f, BirthPond.z + 6f),
                new Vector3(-19f, 1.6f, 28f),
            };
            var systems = new ParticleSystem[spots.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                ParticleSystem ps = MarshFx.NewParticles("FireflySwarm", root, mat, 40);
                ps.transform.position = spots[i];
                ParticleSystem.MainModule main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.2f);
                main.startColor = new Color(1f, 1f, 0.7f, 1f);
                ParticleSystem.EmissionModule emission = ps.emission;
                emission.rateOverTime = 6f;
                ParticleSystem.ShapeModule shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 5f;
                shape.scale = new Vector3(1f, 0.35f, 1f);
                ParticleSystem.NoiseModule noise = ps.noise;
                noise.enabled = true;
                noise.strength = 0.6f;
                noise.frequency = 0.35f;
                noise.scrollSpeed = 0.2f;
                ParticleSystem.ColorOverLifetimeModule blink = ps.colorOverLifetime;
                blink.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[]
                    {
                        new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.1f, 0.3f),
                        new GradientAlphaKey(1f, 0.48f), new GradientAlphaKey(0.15f, 0.66f), new GradientAlphaKey(1f, 0.82f),
                        new GradientAlphaKey(0f, 1f),
                    });
                blink.color = g;
                systems[i] = ps;
            }
            root.gameObject.AddComponent<DuskParticles>().Configure(cycle, systems, 0.05f);
        }

        /// <summary>Little clouds of gnats hanging over the shallows. Only noticeable up close.</summary>
        private static void BuildGnats(Transform parent)
        {
            Material mat = MarshFx.ParticleMaterial("Gnat", MarshFx.SoftDot, new Color(0.06f, 0.06f, 0.05f, 0.9f), additive: false);
            var root = new GameObject("Gnats").transform;
            root.SetParent(parent, false);
            Vector3[] water = AllWater();
            for (int w = 1; w < water.Length; w++)
            {
                float a = w * 1.7f;
                float r = water[w].z * 0.5f + 0.5f;
                ParticleSystem ps = MarshFx.NewParticles("GnatCloud", root, mat, 22);
                ps.transform.position = new Vector3(water[w].x + Mathf.Cos(a) * r, 1.4f + (w % 3) * 0.3f, water[w].y + Mathf.Sin(a) * r);
                ParticleSystem.MainModule main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.06f);
                ParticleSystem.EmissionModule emission = ps.emission;
                emission.rateOverTime = 4f;
                ParticleSystem.ShapeModule shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.9f;
                ParticleSystem.NoiseModule noise = ps.noise;
                noise.enabled = true;
                noise.strength = 2.5f;
                noise.frequency = 1.5f;
                noise.scrollSpeed = 1f;
            }
        }

        /// <summary>Pollen around the camera by day, spores at dusk, silt when the camera is under water.</summary>
        private static void BuildPollen(Transform parent, MarshDayCycle cycle)
        {
            Material mat = MarshFx.ParticleMaterial("Pollen", MarshFx.SoftDot, new Color(1f, 1f, 1f, 1f), additive: true);
            ParticleSystem ps = MarshFx.NewParticles("DriftingPollen", parent, mat, 320);
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 13f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.gravityModifier = -0.003f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 22f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40f, 14f, 40f);
            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.12f;
            noise.scrollSpeed = 0.1f;
            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            ps.gameObject.AddComponent<CameraParticles>().Configure(cycle);
        }

        /// <summary>
        /// Four looping layers, each fading between its day and dusk level, routed at runtime to the mixer's Ambience
        /// group. The insect bed stays low: nearby bugs' own wings (WingBuzz) carry the buzz now.
        /// </summary>
        private static void BuildAmbience(Transform parent, MarshDayCycle cycle)
        {
            var root = new GameObject("MarshAmbience");
            root.transform.SetParent(parent, false);
            var layers = new[]
            {
                // A calm bed: everything low, the water and wind darkened so neither hisses.
                Layer(root.transform, "Wind", MarshAudioSynth.Wind, 0.12f, 0.1f, 1200f),
                Layer(root.transform, "Water", MarshAudioSynth.Water, 0.1f, 0.11f, 1800f),
                Layer(root.transform, "DayInsects", MarshAudioSynth.Insects, 0.05f, 0.015f, 7000f),
                Layer(root.transform, "DuskChorus", MarshAudioSynth.Chorus, 0.02f, 0.22f, 9000f),
            };
            root.AddComponent<MarshAmbience>().Configure(cycle, layers);
        }

        private static MarshAmbience.Layer Layer(Transform parent, string name, System.Func<int, float[]> synth, float day, float dusk, float cutoff)
        {
            AudioClip clip = ProceduralAssets.SaveWavIfMissing("Ambience" + name, MarshAudioSynth.SampleRate, synth);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = true;
            source.spatialBlend = 0f;
            source.priority = 200;
            source.volume = day;
            go.AddComponent<AudioLowPassFilter>().cutoffFrequency = cutoff;
            return new MarshAmbience.Layer { source = source, dayVolume = day, duskVolume = dusk, cutoff = cutoff };
        }
    }
}
