using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Paints the local player's own species model in the morph its bloodline wears, plus the bloodline's wing shimmer and
    /// scar tint (<see cref="BloodlinePrestige"/>). Colours go on through a property block per renderer, so no material is
    /// touched or copied. A worn Creature Editor build keeps the colours it was painted in. Looks only, and idle on other
    /// players' puppets. Add with <see cref="Ensure"/>.
    /// </summary>
    public class MorphLook : MonoBehaviour
    {
        private const string ModelName = "Model";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SheenColorId = Shader.PropertyToID("_SheenColor");
        private static readonly int SheenStrengthId = Shader.PropertyToID("_SheenStrength");

        private enum Role { None, Body, Accent, Wing }

        private readonly struct Painted
        {
            public Painted(Renderer renderer, Role role)
            {
                Renderer = renderer;
                Role = role;
            }

            public Renderer Renderer { get; }
            public Role Role { get; }
        }

        private readonly List<Painted> painted = new List<Painted>();
        private readonly List<Renderer> found = new List<Renderer>();
        private DragonflyController dragonfly;
        private MantisController mantis;
        private PartLooks parts;
        private MaterialPropertyBlock block;
        private MorphDefinition morph;
        private int bloodline;
        private string dressedAs;

        /// <summary>Adds the look to <paramref name="body"/> unless it already has it.</summary>
        public static MorphLook Ensure(GameObject body)
        {
            if (body == null) return null;
            return body.TryGetComponent(out MorphLook look) ? look : body.AddComponent<MorphLook>();
        }

        private bool IsPlayedHere => dragonfly != null ? dragonfly.IsFlownHere : mantis != null && mantis.ReadsInput;

        private void Awake()
        {
            dragonfly = GetComponent<DragonflyController>();
            mantis = GetComponent<MantisController>();
            block = new MaterialPropertyBlock();
        }

        // After the parts and the hit flash have had their say this frame.
        private void LateUpdate()
        {
            if (!IsPlayedHere || !GameSession.Exists) return;
            BloodlineProgress progress = GameSession.Instance.Bloodline;
            MorphDefinition wanted = progress.WornMorph(dragonfly != null ? SpeciesId.Dragonfly : SpeciesId.PrayingMantis);
            if (parts == null) TryGetComponent(out parts);
            string signature = parts != null ? parts.Signature : null;
            if (wanted != morph || progress.BloodlineCount != bloodline || !ReferenceEquals(signature, dressedAs))
            {
                Clear();
                morph = wanted;
                bloodline = progress.BloodlineCount;
                dressedAs = signature;
                if (morph != null || bloodline > 0) Collect();
            }

            // A hit flash owns the block while it plays and then clears it: paint again once it is gone.
            for (int i = 0; i < painted.Count; i++)
                if (painted[i].Renderer != null && !painted[i].Renderer.HasPropertyBlock()) Paint(painted[i]);
        }

        private void Clear()
        {
            for (int i = 0; i < painted.Count; i++)
                if (painted[i].Renderer != null) painted[i].Renderer.SetPropertyBlock(null);
            painted.Clear();
        }

        private void Collect()
        {
            Transform model = transform.Find(ModelName);
            if (model == null) return;
            model.GetComponentsInChildren(true, found);
            Transform worn = model.Find(CreatureMeasure.BlueprintRootName);
            for (int i = 0; i < found.Count; i++)
            {
                Renderer r = found[i];
                if (!(r is MeshRenderer) || r.sharedMaterial == null || (worn != null && r.transform.IsChildOf(worn))) continue;
                Role role = RoleOf(r);
                if (role != Role.None) painted.Add(new Painted(r, role));
            }
            found.Clear();
        }

        /// <summary>By the names the species models and <see cref="PartLooks"/> give their pieces. Eyes, mouths and patterns stay as they are.</summary>
        private static Role RoleOf(Renderer renderer)
        {
            if (renderer.sharedMaterial.HasProperty(SheenColorId)) return Role.Wing;
            string piece = renderer.name;
            switch (piece)
            {
                case "Thorax":
                case "Body":
                case "Head":
                case "Abdomen":
                case "Coxa":
                    return Role.Body;
                case "Band":
                case "Forearm":
                case "Spine":
                    return Role.Accent;
            }
            // The mantis's walking legs (LegMidL...) and either species' forelegs and antennae; the dragonfly's "Legs" stay dark.
            bool limb = piece.StartsWith("Foreleg", StringComparison.Ordinal) || piece.StartsWith("Antenna", StringComparison.Ordinal)
                        || piece.StartsWith("LegMid", StringComparison.Ordinal) || piece.StartsWith("LegHind", StringComparison.Ordinal);
            return limb ? Role.Body : Role.None;
        }

        private void Paint(in Painted piece)
        {
            Material material = piece.Renderer.sharedMaterial;
            if (material == null) return;
            block.Clear();
            if (piece.Role == Role.Wing) PaintWing(material);
            else PaintBody(material, piece.Role);
            piece.Renderer.SetPropertyBlock(block);
        }

        private void PaintWing(Material material)
        {
            if (morph != null)
            {
                block.SetColor(BaseColorId, morph.Wing);
                block.SetColor(SheenColorId, morph.Sheen);
            }
            block.SetFloat(SheenStrengthId, material.GetFloat(SheenStrengthId) + BloodlinePrestige.ExtraSheen(bloodline));
        }

        private void PaintBody(Material material, Role role)
        {
            Color own = material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : material.color;
            Color colour = morph == null ? own : role == Role.Accent ? morph.Accent : morph.Body;
            colour.a = own.a;
            colour = BloodlinePrestige.Scarred(colour, bloodline);
            block.SetColor(BaseColorId, colour);
            block.SetColor(ColorId, colour);
            // The mantis glows faintly in its own green so it reads in shade: keep the strength, change the colour.
            if (!material.IsKeywordEnabled("_EMISSION")) return;
            float strength = material.GetColor(EmissionId).maxColorComponent / Mathf.Max(0.01f, own.maxColorComponent);
            block.SetColor(EmissionId, colour * strength);
        }
    }
}
