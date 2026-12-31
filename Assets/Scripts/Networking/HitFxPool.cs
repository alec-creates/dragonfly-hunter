using System.Collections.Generic;
using DragonflyHunter.Adult;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The reusable pieces every hit draws from, made once: one world-space particle system each for bite flecks
    /// and dash sparks (a burst is an Emit, so the systems are the pool), a few streak lines, a few 3D sound
    /// sources, and white flashes on victims through a property block. Nothing is created or destroyed per hit.
    /// Times are unscaled so a hit-stop does not hold the effects themselves.
    /// </summary>
    public sealed class HitFxPool : MonoBehaviour
    {
        private const int StreakCount = 6;
        private const int SourceCount = 8;
        private const int MaxFlashes = 8;
        private const int MaxParticles = 160;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private struct StreakSlot
        {
            public LineRenderer Line;
            public float Started;
        }

        private struct Flash
        {
            public Renderer[] Renderers;
            public Color[] BaseColors;
            public MorphLook Look;
            public float Started;
        }

        private readonly StreakSlot[] streaks = new StreakSlot[StreakCount];
        private readonly AudioSource[] sources = new AudioSource[SourceCount];
        private readonly Flash[] flashes = new Flash[MaxFlashes];
        private readonly Dictionary<Transform, Flash> flashCache = new Dictionary<Transform, Flash>();
        private readonly List<Renderer> rendererScratch = new List<Renderer>();

        private HitFeedbackSettings settings;
        private ParticleSystem flecks;
        private ParticleSystem sparks;
        private MaterialPropertyBlock block;
        private int nextStreak;
        private int nextSource;

        public void Configure(HitFeedbackSettings tuning)
        {
            settings = tuning;
            block = new MaterialPropertyBlock();
            flecks = NewParticles("HitFlecks", MaterialOr(settings.FleckMaterial, false), 0.6f, false);
            sparks = NewParticles("HitSparks", MaterialOr(settings.SparkMaterial, true), 0f, true);
            for (int i = 0; i < StreakCount; i++) streaks[i] = new StreakSlot { Line = NewStreak(i), Started = -100f };
            for (int i = 0; i < SourceCount; i++) sources[i] = NewSource("HitSound" + i);
        }

        // ---------- Particles ----------

        public void Burst(HitKind kind, Vector3 contact, Vector3 direction, float intensity)
        {
            bool dash = kind == HitKind.Dash;
            ParticleSystem system = dash ? sparks : flecks;
            if (system == null) return;
            int count = Mathf.RoundToInt((dash ? settings.DashSparks : settings.BiteFlecks) * intensity);
            float speed = dash ? settings.SparkSpeed : settings.FleckSpeed;
            float size = dash ? settings.SparkSize : settings.FleckSize;
            float life = dash ? settings.SparkLifetime : settings.FleckLifetime;
            Color color = dash ? settings.SparkColor : settings.FleckColor;
            // Sparks carry on along the dart; flecks splash out of the wound, mostly sideways.
            float along = dash ? 1.4f : 0.5f;
            Emit(system, count, contact, direction, along, speed, size, life, color);
        }

        /// <summary>A fly or prey caught: a few small, slow flecks out of the mouth, softer than any bite.</summary>
        public void CatchBurst(Vector3 contact, Vector3 direction, float intensity)
        {
            int count = Mathf.RoundToInt(settings.CatchFlecks * intensity);
            Emit(flecks, count, contact, direction, 0.3f, settings.FleckSpeed * 0.6f, settings.FleckSize * 0.8f,
                settings.FleckLifetime, settings.CatchFleckColor);
        }

        private static void Emit(ParticleSystem system, int count, Vector3 contact, Vector3 direction, float along,
            float speed, float size, float life, Color color)
        {
            if (system == null) return;
            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false, startColor = color };
            for (int i = 0; i < count; i++)
            {
                Vector3 spray = (direction * along + Random.onUnitSphere).normalized;
                emit.position = contact + Random.insideUnitSphere * 0.05f;
                emit.velocity = spray * speed * Random.Range(0.55f, 1f);
                emit.startSize = size * Random.Range(0.7f, 1.2f);
                emit.startLifetime = life * Random.Range(0.75f, 1.15f);
                system.Emit(emit, 1);
            }
        }

        // ---------- Streak ----------

        public void Streak(Vector3 from, Vector3 to)
        {
            int i = nextStreak;
            nextStreak = (nextStreak + 1) % StreakCount;
            LineRenderer line = streaks[i].Line;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.widthMultiplier = settings.StreakWidth * Mathf.Clamp(settings.Intensity, 0.25f, 1.5f);
            line.enabled = true;
            streaks[i].Started = Time.unscaledTime;
        }

        // ---------- Sound ----------

        /// <summary>A one-shot at a point in the world, heard within the effect range.</summary>
        public void Play(AudioClip clip, Vector3 position, float volume, float pitchJitter)
        {
            if (clip == null || volume <= 0f) return;
            AudioSource source = sources[nextSource];
            nextSource = (nextSource + 1) % SourceCount;
            source.transform.position = position;
            source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            source.maxDistance = Mathf.Max(source.minDistance + 1f, settings.EffectRange);
            source.PlayOneShot(clip, volume);
        }

        // ---------- Victim flash ----------

        public void FlashWhite(Transform victim)
        {
            if (victim == null || settings.FlashSeconds <= 0f) return;
            if (!flashCache.TryGetValue(victim, out Flash flash) || flash.Renderers == null)
            {
                flash = Collect(victim);
                flashCache[victim] = flash;
            }
            if (flash.Renderers.Length == 0) return;
            flash.Started = Time.unscaledTime;

            int free = -1;
            for (int i = 0; i < MaxFlashes; i++)
            {
                if (flashes[i].Renderers == flash.Renderers) { free = i; break; }
                if (free < 0 && flashes[i].Renderers == null) free = i;
            }
            if (free < 0) free = 0;
            flashes[free] = flash;
        }

        private Flash Collect(Transform victim)
        {
            rendererScratch.Clear();
            victim.GetComponentsInChildren(true, rendererScratch);
            int kept = 0;
            for (int i = 0; i < rendererScratch.Count; i++)
            {
                Renderer r = rendererScratch[i];
                if (r is MeshRenderer || r is SkinnedMeshRenderer) rendererScratch[kept++] = r;
            }
            var renderers = new Renderer[kept];
            var colors = new Color[kept];
            for (int i = 0; i < kept; i++)
            {
                renderers[i] = rendererScratch[i];
                Material shared = renderers[i].sharedMaterial;
                colors[i] = shared == null ? Color.white
                    : shared.HasProperty(BaseColorId) ? shared.GetColor(BaseColorId)
                    : shared.HasProperty(ColorId) ? shared.GetColor(ColorId)
                    : Color.white;
            }
            rendererScratch.Clear();
            victim.TryGetComponent(out MorphLook look);
            return new Flash { Renderers = renderers, BaseColors = colors, Look = look };
        }

        // ---------- Tick ----------

        private void Update()
        {
            float now = Time.unscaledTime;

            float streakSeconds = Mathf.Max(0.01f, settings.StreakSeconds);
            Color streakColor = settings.StreakColor;
            for (int i = 0; i < StreakCount; i++)
            {
                LineRenderer line = streaks[i].Line;
                if (line == null || !line.enabled) continue;
                float t = (now - streaks[i].Started) / streakSeconds;
                if (t >= 1f)
                {
                    line.enabled = false;
                    continue;
                }
                Color tail = streakColor;
                tail.a = 0f;
                Color head = streakColor;
                head.a *= 1f - t * t;
                line.startColor = tail;
                line.endColor = head;
            }

            float flashSeconds = Mathf.Max(0.01f, settings.FlashSeconds);
            for (int i = 0; i < MaxFlashes; i++)
            {
                Renderer[] renderers = flashes[i].Renderers;
                if (renderers == null) continue;
                float t = (now - flashes[i].Started) / flashSeconds;
                bool done = t >= 1f;
                float amount = done ? 0f : settings.FlashStrength * Mathf.Clamp01(settings.Intensity) * (1f - t);
                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer renderer = renderers[r];
                    if (renderer == null) continue;
                    if (done)
                    {
                        renderer.SetPropertyBlock(null);
                        continue;
                    }
                    block.Clear();
                    // Asked every frame rather than cached: a morph is a property block too, and may arrive mid-flash.
                    if (flashes[i].Look == null || !flashes[i].Look.TryFill(renderer, block, out Color own)) own = flashes[i].BaseColors[r];
                    Color c = Color.Lerp(own, Color.white, amount);
                    c.a = own.a;
                    block.SetColor(BaseColorId, c);
                    block.SetColor(ColorId, c);
                    renderer.SetPropertyBlock(block);
                }
                if (done) flashes[i] = default;
            }
        }

        /// <summary>Forgets bodies that are gone, so the flash cache does not hold despawned bugs.</summary>
        public void ForgetDestroyed()
        {
            if (flashCache.Count == 0) return;
            List<Transform> dead = null;
            foreach (KeyValuePair<Transform, Flash> pair in flashCache)
            {
                if (pair.Key != null) continue;
                dead ??= new List<Transform>();
                dead.Add(pair.Key);
            }
            if (dead == null) return;
            for (int i = 0; i < dead.Count; i++) flashCache.Remove(dead[i]);
        }

        // ---------- Construction ----------

        private static Material MaterialOr(Material material, bool additive)
        {
            if (material != null) return material;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return null;
            var made = new Material(shader) { name = additive ? "HitSparkRuntime" : "HitFleckRuntime" };
            made.SetFloat("_Surface", 1f);
            made.SetFloat("_Blend", additive ? 2f : 0f);
            made.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            made.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            made.SetFloat("_ZWrite", 0f);
            made.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            made.renderQueue = (int)RenderQueue.Transparent;
            return made;
        }

        private ParticleSystem NewParticles(string name, Material material, float gravity, bool stretched)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = MaxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;
            main.gravityModifier = gravity;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            ParticleSystem.LimitVelocityOverLifetimeModule drag = system.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 4f;
            drag.multiplyDragByParticleSize = false;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (material != null) renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (stretched)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.06f;
                renderer.lengthScale = 1.5f;
            }
            system.Play();
            return system;
        }

        private LineRenderer NewStreak(int index)
        {
            var go = new GameObject("HitStreak" + index);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.textureMode = LineTextureMode.Stretch;
            line.alignment = LineAlignment.View;
            line.numCapVertices = 2;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0.6f));
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            Material material = MaterialOr(settings.SparkMaterial, true);
            if (material != null) line.sharedMaterial = material;
            line.enabled = false;
            return line;
        }

        private AudioSource NewSource(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 3f;
            source.maxDistance = Mathf.Max(4f, settings.EffectRange);
            source.dopplerLevel = 0f;
            HitFeedback.RouteToEffects(source, settings);
            return source;
        }
    }
}
