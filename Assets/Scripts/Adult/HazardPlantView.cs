using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// How a hazard plant looks and moves, drawn from primitives at runtime on every machine. The tells are quiet: thorn
    /// tips in a rusty red, glistening pink droplets that curl in when the sundew grabs, a flytrap that opens wide and
    /// twitches before it snaps, and fern fronds that rustle when something hides inside. No colliders: bugs fly through,
    /// and the rules (on the host) decide what touching it does. Purely visual; the hazard glue tells it what happened.
    /// </summary>
    public sealed class HazardPlantView : MonoBehaviour
    {
        private const float SnapCloseSeconds = 0.08f;
        private const float GrabCurlSeconds = 0.25f;
        private const float GrabRelaxSeconds = 0.8f;
        private const float ShakeSeconds = 0.45f;

        private static readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
        private static readonly Dictionary<int, Material> frondMaterials = new Dictionary<int, Material>();
        private static readonly Mesh[] frondMeshes = new Mesh[2 * FrondPhases];
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int TipColorId = Shader.PropertyToID("_TipColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int FacetId = Shader.PropertyToID("_Facet");

        private readonly List<Transform> limbs = new List<Transform>();
        private readonly List<Quaternion> limbRest = new List<Quaternion>();
        private readonly List<Transform> beads = new List<Transform>();
        private readonly List<Vector3> beadScale = new List<Vector3>();
        private Transform leftLobe;
        private Transform rightLobe;
        private HazardLook look;
        private HazardPlantTuning tuning;
        private float phaseOffset;
        private SnapPhase snapPhase = SnapPhase.Open;
        private float snapPhaseStarted = -100f;
        private float grabStarted = -100f;
        private float shakeStarted = -100f;
        private float rustle;
        private bool occupied;

        // Domain reload is off in this project: drop materials made in an earlier play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            materials.Clear();
            frondMaterials.Clear();
            System.Array.Clear(frondMeshes, 0, frondMeshes.Length);
        }

        /// <summary>Makes a plant's visual at <paramref name="position"/>. <paramref name="seed"/> varies the details.</summary>
        public static HazardPlantView Create(HazardPlant plant, Vector3 position, float yaw, float scale, int seed, Transform parent)
        {
            var go = new GameObject(plant.DisplayName);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * Mathf.Max(0.1f, plant.VisualScale * (scale > 0f ? scale : 1f));
            var view = go.AddComponent<HazardPlantView>();
            view.Build(plant, seed);
            return view;
        }

        private void Build(HazardPlant plant, int seed)
        {
            look = plant.Look;
            tuning = plant.Tuning;
            var rng = new System.Random(seed);
            phaseOffset = (float)rng.NextDouble() * 10f;
            switch (look)
            {
                case HazardLook.Thornbush: BuildThornbush(plant, rng); break;
                case HazardLook.Sundew: BuildSundew(plant, rng); break;
                case HazardLook.SnapTrap: BuildSnapTrap(plant, rng); break;
                default: BuildFern(plant, rng); break;
            }
        }

        // ---------- What happened (from the hazard glue) ----------

        public void SetSnapPhase(SnapPhase phase)
        {
            if (phase == snapPhase) return;
            snapPhase = phase;
            snapPhaseStarted = Time.time;
        }

        public void Grab() => grabStarted = Time.time;
        public void Shake() => shakeStarted = Time.time;
        public void SetOccupied(bool value) => occupied = value;

        // ---------- Motion ----------

        private void Update()
        {
            float t = Time.time + phaseOffset;
            rustle = Mathf.MoveTowards(rustle, occupied ? 1f : 0f, Time.deltaTime * 3f);
            switch (look)
            {
                case HazardLook.Sundew: AnimateSundew(t); break;
                case HazardLook.SnapTrap: AnimateSnapTrap(t); break;
                case HazardLook.BroadFern: AnimateFern(t); break;
            }

            float shake = 1f - (Time.time - shakeStarted) / ShakeSeconds;
            if (shake > 0f)
            {
                float wobble = Mathf.Sin(Time.time * 55f) * 6f * shake * shake;
                for (int i = 0; i < limbs.Count; i++) limbs[i].localRotation = limbRest[i] * Quaternion.Euler(wobble, 0f, wobble * 0.6f);
            }
            else if (look == HazardLook.Thornbush && shakeStarted > 0f)
            {
                for (int i = 0; i < limbs.Count; i++) limbs[i].localRotation = limbRest[i];
                shakeStarted = -100f;
            }
        }

        private void AnimateSundew(float t)
        {
            // Curl in on a grab, hold through the hold, then relax.
            float since = Time.time - grabStarted;
            float hold = tuning != null ? tuning.HoldSeconds : 1f;
            float curl;
            if (since < GrabCurlSeconds) curl = since / GrabCurlSeconds;
            else if (since < GrabCurlSeconds + hold) curl = 1f;
            else curl = Mathf.Clamp01(1f - (since - GrabCurlSeconds - hold) / GrabRelaxSeconds);
            curl = Mathf.SmoothStep(0f, 1f, curl);
            for (int i = 0; i < limbs.Count; i++)
            {
                float sway = Mathf.Sin(t * 1.3f + i) * 3f;
                limbs[i].localRotation = limbRest[i] * Quaternion.Euler(-curl * 32f + sway, 0f, 0f);
            }
            // Droplets swell and shine faster when something is near.
            float speed = 2f + rustle * 4f;
            for (int i = 0; i < beads.Count; i++)
                beads[i].localScale = beadScale[i] * (1f + 0.12f * Mathf.Sin(t * speed + i * 1.7f) + 0.15f * rustle);
        }

        private void AnimateSnapTrap(float t)
        {
            const float closed = 4f;
            const float open = 38f;
            const float wide = 55f;
            float since = Time.time - snapPhaseStarted;
            float angle;
            switch (snapPhase)
            {
                case SnapPhase.Telegraph:
                    float telegraph = tuning != null ? Mathf.Max(0.1f, tuning.TelegraphSeconds) : 0.9f;
                    float k = Mathf.Clamp01(since / (telegraph * 0.35f));
                    // Opens wide, then twitches harder as the snap nears.
                    float urgency = Mathf.Clamp01(since / telegraph);
                    angle = Mathf.Lerp(open, wide, k) + Mathf.Sin(Time.time * 42f) * (2f + 5f * urgency);
                    break;
                case SnapPhase.Shut:
                    float rearm = tuning != null ? Mathf.Max(0.5f, tuning.RearmSeconds) : 6f;
                    if (since < SnapCloseSeconds) angle = Mathf.Lerp(wide, closed, since / SnapCloseSeconds);
                    else
                    {
                        // Stays shut, then eases open over the last half of the rearm.
                        float reopen = Mathf.Clamp01((since - rearm * 0.5f) / (rearm * 0.5f));
                        angle = Mathf.Lerp(closed, open, Mathf.SmoothStep(0f, 1f, reopen));
                    }
                    break;
                default:
                    angle = open + Mathf.Sin(t * 0.9f) * 2f;
                    break;
            }
            if (leftLobe != null) leftLobe.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (rightLobe != null) rightLobe.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }

        private void AnimateFern(float t)
        {
            // The weather's wind bends the fronds in the WindFoliage shader, like the reeds; this is the frond's own slow
            // nod and the rustle when something hides inside.
            float amplitude = 1.5f + rustle * 5f;
            float speed = 0.8f + rustle * 5f;
            for (int i = 0; i < limbs.Count; i++)
            {
                float a = Mathf.Sin(t * speed + i * 0.9f) * amplitude;
                limbs[i].localRotation = limbRest[i] * Quaternion.Euler(a, 0f, a * 0.5f);
            }
        }

        // ---------- Construction ----------

        private void BuildThornbush(HazardPlant plant, System.Random rng)
        {
            Material leaf = MaterialFor(plant.MainColor, 0.15f);
            Material darker = MaterialFor(plant.MainColor * 0.8f, 0.1f);
            Material thorn = MaterialFor(plant.AccentColor, 0.35f);
            Transform body = Pivot("Mound", transform, Vector3.zero, Quaternion.identity);
            limbs.Add(body);
            limbRest.Add(body.localRotation);
            for (int i = 0; i < 6; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = (float)rng.NextDouble() * 0.55f;
                var p = new Vector3(Mathf.Cos(a) * r, 0.35f + (float)rng.NextDouble() * 0.35f, Mathf.Sin(a) * r);
                float w = 0.85f + (float)rng.NextDouble() * 0.4f;
                Part(PrimitiveType.Sphere, body, i % 2 == 0 ? leaf : darker, p, Quaternion.identity,
                    new Vector3(w, 0.65f + (float)rng.NextDouble() * 0.3f, w), true);
            }
            for (int i = 0; i < 22; i++)
            {
                Vector3 d = Random3(rng);
                d.y = Mathf.Abs(d.y) * 0.8f + 0.15f;
                d.Normalize();
                Vector3 p = new Vector3(0f, 0.5f, 0f) + Vector3.Scale(d, new Vector3(0.85f, 0.55f, 0.85f));
                Part(PrimitiveType.Cylinder, body, thorn, p, Quaternion.FromToRotation(Vector3.up, d), new Vector3(0.025f, 0.11f, 0.025f), false);
            }
        }

        private void BuildSundew(HazardPlant plant, System.Random rng)
        {
            Material pad = MaterialFor(plant.MainColor, 0.3f);
            Material stalk = MaterialFor(Color.Lerp(plant.MainColor, plant.AccentColor, 0.45f), 0.4f);
            Material drop = MaterialFor(plant.AccentColor, 0.95f);
            Part(PrimitiveType.Sphere, transform, pad, new Vector3(0f, 0.03f, 0f), Quaternion.identity, new Vector3(0.55f, 0.05f, 0.55f), false);
            const int count = 10;
            for (int i = 0; i < count; i++)
            {
                float yaw = i * 360f / count + (float)rng.NextDouble() * 12f;
                float tilt = 35f + (float)rng.NextDouble() * 25f;
                // Local +Y is the stalk; tilt it outward from upright.
                Transform pivot = Pivot("Stalk", transform, new Vector3(0f, 0.04f, 0f), Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tilt, 0f, 0f));
                float length = 0.35f + (float)rng.NextDouble() * 0.25f;
                Part(PrimitiveType.Cylinder, pivot, stalk, new Vector3(0f, length * 0.5f, 0f), Quaternion.identity, new Vector3(0.022f, length * 0.5f, 0.022f), false);
                Transform bead = Part(PrimitiveType.Sphere, pivot, drop, new Vector3(0f, length, 0f), Quaternion.identity, Vector3.one * 0.085f, false).transform;
                limbs.Add(pivot);
                limbRest.Add(pivot.localRotation);
                beads.Add(bead);
                beadScale.Add(bead.localScale);
            }
        }

        private void BuildSnapTrap(HazardPlant plant, System.Random rng)
        {
            Material green = MaterialFor(plant.MainColor, 0.35f);
            Material mouth = MaterialFor(plant.AccentColor, 0.55f);
            Material tooth = MaterialFor(Color.Lerp(plant.MainColor, Color.white, 0.35f), 0.3f);
            Part(PrimitiveType.Sphere, transform, green, new Vector3(0f, 0.03f, 0f), Quaternion.identity, new Vector3(0.7f, 0.05f, 0.7f), false);
            Part(PrimitiveType.Cylinder, transform, green, new Vector3(0f, 0.22f, 0f), Quaternion.identity, new Vector3(0.06f, 0.2f, 0.06f), false);
            leftLobe = Lobe(transform, green, mouth, tooth, -1f);
            rightLobe = Lobe(transform, green, mouth, tooth, 1f);
        }

        /// <summary>One half of the trap, hinged at the top of the stem; <paramref name="side"/> is -1 (left) or 1 (right).</summary>
        private static Transform Lobe(Transform root, Material shell, Material mouth, Material tooth, float side)
        {
            Transform hinge = Pivot(side < 0f ? "LobeL" : "LobeR", root, new Vector3(0f, 0.42f, 0f), Quaternion.identity);
            // The lobe rises from the hinge, tilted outward by the hinge's rotation; its red face looks inward.
            Transform tilt = Pivot("Face", hinge, Vector3.zero, Quaternion.identity);
            tilt.localScale = new Vector3(side, 1f, 1f);
            Part(PrimitiveType.Sphere, tilt, shell, new Vector3(0.05f, 0.26f, 0f), Quaternion.identity, new Vector3(0.08f, 0.52f, 0.46f), true);
            Part(PrimitiveType.Sphere, tilt, mouth, new Vector3(0.015f, 0.25f, 0f), Quaternion.identity, new Vector3(0.03f, 0.46f, 0.4f), false);
            for (int i = 0; i < 7; i++)
            {
                float z = -0.18f + i * 0.06f;
                float y = 0.46f + 0.04f * Mathf.Cos(z * 6f);
                Part(PrimitiveType.Cylinder, tilt, tooth, new Vector3(0.02f, y, z), Quaternion.Euler(0f, 0f, -25f), new Vector3(0.014f, 0.06f, 0.014f), false);
            }
            return hinge;
        }

        private const float FernCanopyHeight = 1f;
        private const float FernCanopyRadius = 1.2f;
        // Fronds sway in the WindFoliage shader: uv.y climbs to FrondTipUv along the frond, then to 1 along its tip.
        private const float FrondTipUv = 0.8f;
        private const int FrondPhases = 4;

        private void BuildFern(HazardPlant plant, System.Random rng)
        {
            Material main = FrondMaterialFor(plant.MainColor) ?? MaterialFor(plant.MainColor, 0.25f);
            Material light = FrondMaterialFor(plant.AccentColor) ?? MaterialFor(plant.AccentColor, 0.25f);
            bool swaying = main.HasProperty(TipColorId);
            const int count = 8;
            for (int i = 0; i < count; i++)
            {
                float yaw = i * 360f / count + (float)rng.NextDouble() * 25f;
                float rise = 30f + (float)rng.NextDouble() * 18f;
                // Local +Z is the frond, pitched up from the ground.
                Transform pivot = Pivot("Frond", transform, new Vector3(0f, 0.05f, 0f), Quaternion.Euler(-rise, yaw, 0f));
                Material m = i % 2 == 0 ? main : light;
                float length = 1.3f + (float)rng.NextDouble() * 0.4f;
                GameObject frond = Part(PrimitiveType.Sphere, pivot, m, new Vector3(0f, 0f, length * 0.5f), Quaternion.identity, new Vector3(0.5f, 0.03f, length), true);
                // The tip arches back down.
                Transform tip = Pivot("Tip", pivot, new Vector3(0f, 0f, length * 0.9f), Quaternion.Euler(rise * 0.9f + 10f, 0f, 0f));
                GameObject frondTip = Part(PrimitiveType.Sphere, tip, m, new Vector3(0f, 0f, 0.35f), Quaternion.identity, new Vector3(0.36f, 0.025f, 0.75f), false);
                if (swaying)
                {
                    int phase = i % FrondPhases;
                    frond.GetComponent<MeshFilter>().sharedMesh = FrondMesh(false, phase);
                    frondTip.GetComponent<MeshFilter>().sharedMesh = FrondMesh(true, phase);
                }
                limbs.Add(pivot);
                limbRest.Add(pivot.localRotation);
            }
            // A tuft in the middle so the heart of the fern is dark and full.
            Part(PrimitiveType.Sphere, transform, main, new Vector3(0f, 0.35f, 0f), Quaternion.identity, new Vector3(0.7f, 0.55f, 0.7f), true);
            AddShelter();
        }

        /// <summary>
        /// The fronds' canopy keeps the rain off a bug below it (<see cref="ShelterMarker"/>). Fronds rise 30 to 48 degrees
        /// over 1.3 to 1.7 m, so the canopy tops out near 1 m and spreads about 1.2 m, both scaled with the plant.
        /// </summary>
        private void AddShelter()
        {
            float scale = transform.lossyScale.y;
            var canopy = new GameObject("Shelter");
            canopy.transform.SetParent(transform, false);
            canopy.transform.localPosition = new Vector3(0f, FernCanopyHeight, 0f);
            canopy.AddComponent<ShelterMarker>().Configure(FernCanopyRadius * scale, FernCanopyHeight * scale);
        }

        private static Vector3 Random3(System.Random rng) =>
            new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);

        private static Transform Pivot(string name, Transform parent, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            return go.transform;
        }

        private static GameObject Part(PrimitiveType type, Transform parent, Material material, Vector3 position, Quaternion rotation,
            Vector3 scale, bool castsShadow)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Collider collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            // Style B: the faceted stand-in of the same size.
            go.GetComponent<MeshFilter>().sharedMesh = LowPolyMesh.Primitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castsShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>A frond mesh in the sphere primitive's unit box, with the WindFoliage uv contract.</summary>
        private static Mesh FrondMesh(bool tip, int phase)
        {
            int index = (tip ? FrondPhases : 0) + phase;
            if (frondMeshes[index] == null)
            {
                float p = (phase + 0.5f) / FrondPhases;
                frondMeshes[index] = tip ? ShelterPlantMeshes.Frond(FrondTipUv, 1f, p) : ShelterPlantMeshes.Frond(0f, FrondTipUv, p);
            }
            return frondMeshes[index];
        }

        /// <summary>
        /// A copy of the marsh's fern frond material (WindFoliage) in <paramref name="color"/>, darker at the heart; null
        /// when there is no such material, and the frond stays plain Lit.
        /// </summary>
        private static Material FrondMaterialFor(Color color)
        {
            color = MarshPalette.Load().MuteToMarsh(color);
            Color32 c = color;
            int key = (c.r << 16) ^ (c.g << 8) ^ c.b;
            if (frondMaterials.TryGetValue(key, out Material made) && made != null) return made;
            MarshLook look = MarshLook.Load();
            if (look == null || look.FernFrond == null) return null;
            made = new Material(look.FernFrond) { name = "FernFrond" };
            made.SetColor(BaseColorId, new Color(color.r * 0.7f, color.g * 0.7f, color.b * 0.7f, 1f));
            made.SetColor(TipColorId, color);
            // Style B: flat-shaded facets like every other plant in the marsh.
            if (made.HasProperty(FacetId)) made.SetFloat(FacetId, 1f);
            MarshLook.MarkBroadLeaf(made);
            frondMaterials[key] = made;
            return made;
        }

        private static Material MaterialFor(Color color, float smoothness)
        {
            // Style B: the tell colours muted into the palette's range.
            color = MarshPalette.Load().MuteToMarsh(color);
            Color32 c = color;
            int key = (c.r << 24) ^ (c.g << 16) ^ (c.b << 8) ^ Mathf.RoundToInt(smoothness * 100f);
            if (materials.TryGetValue(key, out Material made) && made != null) return made;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            made = new Material(shader != null ? shader : Shader.Find("Standard")) { name = "HazardPlant" };
            made.SetColor(BaseColorId, color);
            made.color = color;
            made.SetFloat(SmoothnessId, smoothness);
            materials[key] = made;
            return made;
        }
    }
}
