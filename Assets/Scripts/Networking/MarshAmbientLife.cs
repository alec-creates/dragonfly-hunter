using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The peaceful, living layer of a generated marsh, placed from its layout by <see cref="MarshAmbientPlanner"/>:
    /// lily pads on every pond, glowing fungus and bulb plants with a few small lights, the scene's firefly swarms and
    /// gnat clouds moved onto the new ponds and reeds, ripples that come and go on the water, sunbeams by the reed beds
    /// with pollen motes drifting in them. It borrows the scene's own materials (the hand-made lily pads, ripple rings,
    /// glow and pollen), so nothing new needs an asset; anything the scene lacks is simply left out. Used by
    /// <see cref="MarshSpawner"/>: <see cref="Adapt"/> once per scene load, <see cref="Build"/> for every marsh.
    /// </summary>
    internal sealed class MarshAmbientLife
    {
        private static readonly string[] Borrowed =
        {
            "LilyPad", "LilyPadDark", "LilyFlower", "LilyHeart", "RippleRing",
            "FungusStem", "GlowFungus", "GlowBulb", "GlowBulbStem", "Pollen",
        };

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private const string InstanceSuffix = " (Instance)";
        private const int GlowLights = 3;
        private const float GlowLightLift = 0.8f;

        private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private readonly List<Object> built = new List<Object>();
        private readonly List<Vector3> rippleCentres = new List<Vector3>();
        private readonly List<float> rippleReach = new List<float>();
        private ParticleSystem[] fireflies = new ParticleSystem[0];
        private ParticleSystem[] gnats = new ParticleSystem[0];
        private LightShafts shafts;
        private MarshDayCycle cycle;
        private Color glowLight = new Color(0.40f, 1f, 0.85f);

        /// <summary>The ambient layout of the last build, or null.</summary>
        public MarshAmbientLayout Layout { get; private set; }

        /// <summary>More glowing mushroom clusters to grow with the planned glow (the set dressing's). Set before <see cref="Build"/>.</summary>
        public IReadOnlyList<MarshGlowSpot> ExtraFungus { get; set; }

        /// <summary>
        /// Takes what the generated marsh reuses from a freshly loaded scene: copies of its materials (before the day
        /// cycle touches their glow), its firefly and gnat particles and its sunbeams. The hand-made glow is switched off.
        /// </summary>
        public void Adapt(Scene scene)
        {
            Release();
            foreach (GameObject top in scene.GetRootGameObjects())
            {
                foreach (Renderer renderer in top.GetComponentsInChildren<Renderer>(true))
                {
                    Material shared = renderer.sharedMaterial;
                    if (shared == null) continue;
                    string name = shared.name.EndsWith(InstanceSuffix)
                        ? shared.name.Substring(0, shared.name.Length - InstanceSuffix.Length)
                        : shared.name;
                    if (materials.ContainsKey(name) || System.Array.IndexOf(Borrowed, name) < 0) continue;
                    materials[name] = new Material(shared) { name = name + " (marsh)" };
                }

                if (cycle == null) cycle = top.GetComponentInChildren<MarshDayCycle>(true);
                if (shafts == null) shafts = top.GetComponentInChildren<LightShafts>(true);
                DuskParticles swarms = top.GetComponentInChildren<DuskParticles>(true);
                if (swarms != null) fireflies = swarms.GetComponentsInChildren<ParticleSystem>(true);
                Transform gnatRoot = FindDeep(top.transform, "Gnats");
                if (gnatRoot != null) gnats = gnatRoot.GetComponentsInChildren<ParticleSystem>(true);
                // The generated marsh grows its own glow where the new logs, rocks and ponds are.
                foreach (DuskGlow glow in top.GetComponentsInChildren<DuskGlow>(true)) glow.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Style B: recolours the borrowed materials and the firefly swarms from <paramref name="palette"/>. Call after
        /// <see cref="Adapt"/>; the copies are this marsh's own, so the scene's assets stay as they are.
        /// </summary>
        public void Recolor(MarshPalette palette)
        {
            if (palette == null) return;
            Tint("LilyPad", palette.lilyPad);
            Tint("LilyPadDark", palette.lilyPadDark);
            Tint("LilyFlower", palette.lilyFlower);
            Tint("LilyHeart", palette.lilyHeart);
            Tint("FungusStem", palette.fungusStem);
            Tint("GlowBulbStem", palette.leaf);
            Tint("GlowFungus", palette.fungusCap, palette.fungusGlow);
            Tint("GlowBulb", palette.bulb, palette.bulbGlow);
            glowLight = palette.glowLight;
            for (int i = 0; i < fireflies.Length; i++)
            {
                if (fireflies[i] == null || !fireflies[i].TryGetComponent(out ParticleSystemRenderer r) || r.sharedMaterial == null) continue;
                var copy = new Material(r.sharedMaterial) { name = "Firefly (marsh)" };
                copy.SetColor(BaseColorId, palette.firefly);
                r.sharedMaterial = copy;
                materials["Firefly" + i] = copy;
            }
        }

        private void Tint(string name, Color color)
        {
            Material m = Borrow(name);
            if (m != null) m.SetColor(BaseColorId, color);
        }

        private void Tint(string name, Color color, Color glow)
        {
            Material m = Borrow(name);
            if (m == null) return;
            m.SetColor(BaseColorId, color);
            if (m.HasProperty(EmissionColorId)) m.SetColor(EmissionColorId, glow);
        }

        /// <summary>Builds everything for <paramref name="layout"/> under <paramref name="root"/>.</summary>
        public void Build(MarshLayout layout, Transform root, MarshGenSettings tunables)
        {
            Clear();
            MarshAmbientTuning tuning = tunables.ToAmbientTuning();
            Layout = MarshAmbientPlanner.Plan(layout, tuning);
            BuildLilyPads(root, tuning);
            BuildGlow(root, layout.Seed);
            MoveSwarms(fireflies, Layout.Fireflies);
            MoveSwarms(gnats, Layout.FlySwarms);
            BuildRipples(layout, root, tunables);
            PlaceSunbeams(root, tunables);
        }

        /// <summary>Destroys the meshes and materials of the last build (its GameObjects go with the marsh root).</summary>
        public void Clear()
        {
            for (int i = 0; i < built.Count; i++)
                if (built[i] != null) Object.Destroy(built[i]);
            built.Clear();
            Layout = null;
        }

        /// <summary>Clears the build and lets go of everything borrowed from the scene.</summary>
        public void Release()
        {
            Clear();
            foreach (Material m in materials.Values)
                if (m != null) Object.Destroy(m);
            materials.Clear();
            fireflies = new ParticleSystem[0];
            gnats = new ParticleSystem[0];
            shafts = null;
            cycle = null;
        }

        // ---------- Lily pads ----------

        private void BuildLilyPads(Transform root, MarshAmbientTuning tuning)
        {
            IReadOnlyList<MarshLilyPad> pads = Layout.LilyPads;
            if (pads.Count == 0) return;
            var holder = new GameObject("LilyPads").transform;
            holder.SetParent(root, false);
            Part(holder, "Pads", MarshAmbientMeshes.LilyPads(pads, false), Borrow("LilyPad"), false);
            Part(holder, "PadsDark", MarshAmbientMeshes.LilyPads(pads, true), Borrow("LilyPadDark") ?? Borrow("LilyPad"), false);
            Part(holder, "Flowers", MarshAmbientMeshes.LilyFlowers(pads, false), Borrow("LilyFlower"), false);
            Part(holder, "FlowerHearts", MarshAmbientMeshes.LilyFlowers(pads, true), Borrow("LilyHeart"), false);

            // Big pads keep the rain off a small bug hugging them (a moth), not off a dragonfly.
            Transform shelters = null;
            for (int i = 0; i < pads.Count; i++)
            {
                if (!MarshShelters.ForLilyPad(pads[i], tuning.LilyPadShelterMinSize, tuning.LilyPadShelterHeight, out ShelterZone zone))
                    continue;
                if (shelters == null)
                {
                    shelters = new GameObject("PadShelters").transform;
                    shelters.SetParent(holder, false);
                }
                var marker = new GameObject("Shelter");
                marker.transform.SetParent(shelters, false);
                marker.transform.position = new Vector3(zone.Centre.x, zone.Top, zone.Centre.y);
                marker.AddComponent<ShelterMarker>().Configure(zone.Radius, zone.Top - zone.Bottom, true);
            }
        }

        // ---------- Glow ----------

        private void BuildGlow(Transform root, int seed)
        {
            // The planned glow first (its first spots get the lights), then the set dressing's mushroom clusters.
            var spots = new List<MarshGlowSpot>(Layout.Glow);
            if (ExtraFungus != null) spots.AddRange(ExtraFungus);
            Material cap = Borrow("GlowFungus");
            Material bulb = Borrow("GlowBulb");
            if (spots.Count == 0 || (cap == null && bulb == null)) return;

            var go = new GameObject("Bioluminescence");
            go.SetActive(false); // DuskGlow reads its renderers on Awake
            go.transform.SetParent(root, false);
            var glowing = new List<Renderer>();
            Part(go.transform, "FungusStems", MarshAmbientMeshes.Fungus(spots, seed, false), Borrow("FungusStem"), false);
            Renderer caps = Part(go.transform, "FungusCaps", MarshAmbientMeshes.Fungus(spots, seed, true), cap, false);
            Part(go.transform, "BulbStems", MarshAmbientMeshes.Bulbs(spots, seed, false), Borrow("GlowBulbStem"), false);
            Renderer bulbs = Part(go.transform, "Bulbs", MarshAmbientMeshes.Bulbs(spots, seed, true), bulb, false);
            if (caps != null) glowing.Add(caps);
            if (bulbs != null) glowing.Add(bulbs);

            int lightCount = Mathf.Min(GlowLights, spots.Count);
            var lights = new Light[lightCount];
            for (int i = 0; i < lightCount; i++)
            {
                var lightGo = new GameObject("GlowLight");
                lightGo.transform.SetParent(go.transform, false);
                lightGo.transform.position = spots[i].Position + Vector3.up * GlowLightLift;
                Light l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 7f;
                l.color = glowLight;
                l.shadows = LightShadows.None;
                l.intensity = 0f;
                l.enabled = false;
                lights[i] = l;
            }
            go.AddComponent<DuskGlow>().Configure(cycle, glowing.ToArray(), lights);
            go.SetActive(true);
        }

        // ---------- Fireflies and gnats ----------

        /// <summary>The scene's swarms go to the planned spots, front first; any left over rest until a marsh has room.</summary>
        private static void MoveSwarms(ParticleSystem[] systems, IReadOnlyList<MarshAmbientSpot> spots)
        {
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem system = systems[i];
                if (system == null) continue;
                bool used = i < spots.Count;
                system.gameObject.SetActive(used);
                if (!used) continue;
                system.transform.position = spots[i].Position;
                system.Clear(true);
                system.Play(true);
            }
        }

        // ---------- Ripples ----------

        private void BuildRipples(MarshLayout layout, Transform root, MarshGenSettings tunables)
        {
            Material ring = Borrow("RippleRing");
            if (ring == null || layout.Ponds.Count == 0) return;
            rippleCentres.Clear();
            rippleReach.Clear();
            foreach (MarshPond pond in layout.Ponds)
            {
                float water = MarshLayoutQueries.WaterLevel(layout, pond);
                rippleCentres.Add(new Vector3(pond.Center.x, water, pond.Center.y));
                rippleReach.Add(MarshAmbientPlanner.ShoreClearance(pond) - 0.3f);
            }

            var go = new GameObject("PondRipples");
            go.SetActive(false);
            go.transform.SetParent(root, false);
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startLifetime = 2.2f;
            main.startSize = tunables.RippleSize;
            main.startColor = Color.white;
            main.gravityModifier = 0f;
            main.maxParticles = 48;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.12f, 0f, 2.2f), new Keyframe(1f, 1f, 0.3f, 0f)));
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = Fade(0.08f, 0.9f, 0f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.sharedMaterial = ring;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            go.AddComponent<PondRipples>().Configure(system, rippleCentres, rippleReach, tunables.RippleInterval, tunables.RippleSize);
            go.SetActive(true);
        }

        // ---------- Sunbeams ----------

        private void PlaceSunbeams(Transform root, MarshGenSettings tunables)
        {
            if (shafts == null) return;
            IReadOnlyList<MarshAmbientSpot> feet = Layout.Sunbeams;
            Material pollen = Borrow("Pollen");
            var motes = new ParticleSystem[pollen != null ? feet.Count : 0];
            if (motes.Length > 0)
            {
                var holder = new GameObject("SunMotes").transform;
                holder.SetParent(root, false);
                for (int i = 0; i < motes.Length; i++) motes[i] = NewMotes(holder, pollen, feet[i].Position);
            }
            shafts.Place(feet, Layout.SunOccluders, tunables.ToSunRayTuning(), motes, tunables.SunMoteRate);
        }

        private static ParticleSystem NewMotes(Transform parent, Material pollen, Vector3 at)
        {
            var go = new GameObject("Motes");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startColor = new Color(1f, 0.95f, 0.75f, 0.75f);
            main.gravityModifier = -0.002f;
            main.maxParticles = 48;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f; // LightShafts sets it from the beam's strength
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.4f, 4.5f, 1.4f);
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.15f;
            noise.frequency = 0.3f;
            noise.scrollSpeed = 0.1f;
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = Fade(0.2f, 0.8f, 0f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = pollen;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(true);
            return system;
        }

        // ---------- Helpers ----------

        private Material Borrow(string name) => materials.TryGetValue(name, out Material m) ? m : null;

        /// <summary>A child drawing <paramref name="mesh"/>, or nothing (and the mesh dropped) when it is empty or has no material.</summary>
        private Renderer Part(Transform parent, string name, Mesh mesh, Material material, bool shadows)
        {
            if (material == null || mesh.vertexCount == 0)
            {
                Object.Destroy(mesh);
                return null;
            }
            built.Add(mesh);
            GameObject go = MarshSpawner.MeshObject(name, parent, mesh, material);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return renderer;
        }

        /// <summary>A white gradient whose alpha rises to full by <paramref name="inBy"/>, holds, and falls to <paramref name="end"/>.</summary>
        private static ParticleSystem.MinMaxGradient Fade(float inBy, float outFrom, float end)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inBy), new GradientAlphaKey(1f, outFrom), new GradientAlphaKey(end, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindDeep(parent.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
