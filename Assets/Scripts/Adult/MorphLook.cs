using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Paints the local player's own species model in the morph its bloodline wears, plus the bloodline's wing shimmer and
    /// scar tint (<see cref="BloodlinePrestige"/>). Another player's puppet wears the morph its owner shares
    /// (<see cref="ShowShared"/>), except in the Arena, where others keep their species' own colours. Colours go on through a
    /// property block per renderer, so no material is touched or copied. Looks only. Add with <see cref="Ensure"/>.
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
        private SpeciesLook look;
        private MaterialPropertyBlock block;
        private MorphDefinition morph;
        private int bloodline;
        private bool wasDressed;
        private bool isShared;
        private MorphDefinition sharedMorph;

        /// <summary>Adds the look to <paramref name="body"/> unless it already has it.</summary>
        public static MorphLook Ensure(GameObject body)
        {
            if (body == null) return null;
            return body.TryGetComponent(out MorphLook look) ? look : body.AddComponent<MorphLook>();
        }

        /// <summary>The morph the local player wears as <paramref name="species"/>, as the others should see it (<see cref="SharedLook"/>).</summary>
        public static byte LocalMorphCode(SpeciesId species) =>
            GameSession.Exists && !InArena ? SharedLook.EncodeMorph(GameSession.Instance.Bloodline.WornMorph(species)) : SharedLook.DefaultMorph;

        /// <summary>Another player's body: wear <paramref name="worn"/>, or the species' own colours when null.</summary>
        public void ShowShared(MorphDefinition worn)
        {
            isShared = true;
            sharedMorph = worn;
        }

        /// <summary>
        /// For an effect that takes over <paramref name="renderer"/>'s block for a while (a flash, a dim): puts this look's
        /// colours in <paramref name="into"/> and returns the base colour to start from. False, with nothing written, for a
        /// piece this look leaves alone.
        /// </summary>
        public bool TryFill(Renderer renderer, MaterialPropertyBlock into, out Color baseColour)
        {
            baseColour = default;
            for (int i = 0; i < painted.Count; i++)
            {
                if (painted[i].Renderer != renderer) continue;
                Material material = renderer != null ? renderer.sharedMaterial : null;
                if (material == null) return false;
                baseColour = Fill(material, painted[i].Role, into);
                return true;
            }
            return false;
        }

        private static bool InArena => GameSession.Exists && GameSession.Instance.InArena;

        private bool IsPlayedHere => dragonfly != null ? dragonfly.IsFlownHere : mantis != null && mantis.ReadsInput;

        private void Awake()
        {
            dragonfly = GetComponent<DragonflyController>();
            mantis = GetComponent<MantisController>();
            block = new MaterialPropertyBlock();
        }

        // After the species look and the hit flash have had their say this frame.
        private void LateUpdate()
        {
            MorphDefinition wanted;
            int wantedBloodline = 0;
            if (IsPlayedHere)
            {
                if (!GameSession.Exists) return;
                BloodlineProgress progress = GameSession.Instance.Bloodline;
                wanted = progress.WornMorph(dragonfly != null ? SpeciesId.Dragonfly : SpeciesId.PrayingMantis);
                wantedBloodline = progress.BloodlineCount;
            }
            else if (isShared) wanted = InArena ? null : sharedMorph;
            else return;
            if (look == null) TryGetComponent(out look);
            bool dressed = look != null && look.IsDressed;
            if (wanted != morph || wantedBloodline != bloodline || dressed != wasDressed)
            {
                Clear();
                morph = wanted;
                bloodline = wantedBloodline;
                wasDressed = dressed;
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
            for (int i = 0; i < found.Count; i++)
            {
                Renderer r = found[i];
                if (!(r is MeshRenderer) || r.sharedMaterial == null) continue;
                Role role = RoleOf(r, mantis != null);
                if (role != Role.None) painted.Add(new Painted(r, role));
            }
            found.Clear();
        }

        /// <summary>By the names the species models and <see cref="SpeciesLook"/> give their pieces. Eyes, mouths and patterns stay as they are.</summary>
        private static Role RoleOf(Renderer renderer, bool isMantis)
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
                case "Forearm":
                case "Spine":
                    return Role.Accent;
            }
            // Either species' forelegs and antennae, and the pieces of a split abdomen.
            bool body = piece.StartsWith("Foreleg", StringComparison.Ordinal) || piece.StartsWith("Antenna", StringComparison.Ordinal)
                        || piece.StartsWith(CreatureJoints.AbdomenPrefix, StringComparison.Ordinal);
            // The mantis's walking legs are body coloured; the dragonfly's stay dark, though split ones share the names.
            bool walkingLeg = piece.StartsWith(MantisLegs.MiddlePrefix, StringComparison.Ordinal)
                              || piece.StartsWith(MantisLegs.HindPrefix, StringComparison.Ordinal);
            return body || (walkingLeg && isMantis) ? Role.Body : Role.None;
        }

        private void Paint(in Painted piece)
        {
            Material material = piece.Renderer.sharedMaterial;
            if (material == null) return;
            block.Clear();
            Fill(material, piece.Role, block);
            piece.Renderer.SetPropertyBlock(block);
        }

        private Color Fill(Material material, Role role, MaterialPropertyBlock into)
        {
            Color own = material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : material.color;
            return role == Role.Wing ? FillWing(material, own, into) : FillBody(material, own, role, into);
        }

        private Color FillWing(Material material, Color own, MaterialPropertyBlock into)
        {
            into.SetFloat(SheenStrengthId, material.GetFloat(SheenStrengthId) + BloodlinePrestige.ExtraSheen(bloodline));
            if (morph == null) return own;
            into.SetColor(BaseColorId, morph.Wing);
            into.SetColor(SheenColorId, morph.Sheen);
            return morph.Wing;
        }

        private Color FillBody(Material material, Color own, Role role, MaterialPropertyBlock into)
        {
            Color colour = morph == null ? own : role == Role.Accent ? morph.Accent : morph.Body;
            colour.a = own.a;
            colour = BloodlinePrestige.Scarred(colour, bloodline);
            into.SetColor(BaseColorId, colour);
            into.SetColor(ColorId, colour);
            // The mantis glows faintly in its own green so it reads in shade: keep the strength, change the colour.
            if (!material.IsKeywordEnabled("_EMISSION")) return colour;
            float strength = material.GetColor(EmissionId).maxColorComponent / Mathf.Max(0.01f, own.maxColorComponent);
            into.SetColor(EmissionId, colour * strength);
            return colour;
        }
    }
}
