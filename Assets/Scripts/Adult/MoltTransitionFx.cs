using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Shows the live marsh's metamorphosis beat (<see cref="GameSession.MoltBeat"/>): while the chrysalis charges, a
    /// glowing shell swells round the juvenile and the juvenile camera eases in; at the burst, shards fly out, the
    /// chase camera punches and glides over from the juvenile view (<see cref="ChaseCamera.BlendFromCurrent"/>) to its
    /// bounds-scaled follow, and the adult pops up from small with a little overshoot while its wings unfurl. Nothing pauses: this only reads
    /// the beat and dresses it. Created once at start-up and kept across scenes.
    /// </summary>
    public sealed class MoltTransitionFx : MonoBehaviour
    {
        private const int ShardCount = 14;
        private const float ShardSeconds = 0.6f;
        private const float ShardSpeed = 4.5f;
        private const float ChrysalisGrowth = 0.45f;
        private static readonly Color GlowColor = new Color(1f, 0.86f, 0.42f);

        private MoltTransition beat;
        private TopDownCamera topDown;
        private ChaseCamera chase;
        private Transform juvenile;
        private Transform chrysalis;
        private Material chrysalisMaterial;
        private Material shardMaterial;
        private float chrysalisSize = 1f;
        private Vector3 burstPoint;
        private bool hooked;

        private Transform popTarget;
        private CreatureSize popSize;
        private Vector3 popRestScale;
        private float popAge = -1f;
        private bool popPending;

        private readonly Transform[] shards = new Transform[ShardCount];
        private readonly Vector3[] shardVelocity = new Vector3[ShardCount];
        private float shardAge = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("MoltTransitionFx");
            DontDestroyOnLoad(go);
            go.AddComponent<MoltTransitionFx>();
        }

        private void OnDestroy()
        {
            if (hooked && GameSession.Exists) GameSession.Instance.MoltBurst -= OnBurst;
            if (chrysalisMaterial != null) Destroy(chrysalisMaterial);
            if (shardMaterial != null) Destroy(shardMaterial);
        }

        private void Update()
        {
            if (!GameSession.Exists) return;
            if (!hooked)
            {
                GameSession.Instance.MoltBurst += OnBurst;
                hooked = true;
            }

            MoltTransition current = GameSession.Instance.MoltBeat;
            if (current != beat)
            {
                if (beat != null) EndBeat();
                if (current != null) BeginBeat(current);
            }
            if (beat != null) DressBeat();
            TickPop();
            TickShards();
        }

        private void BeginBeat(MoltTransition next)
        {
            beat = next;
            LiveMarsh marsh = FindAnyObjectByType<LiveMarsh>();
            GameObject body = marsh != null ? marsh.ActiveJuvenileBody : null;
            juvenile = body != null ? body.transform : null;
            topDown = FindAnyObjectByType<TopDownCamera>();
            chase = FindAnyObjectByType<ChaseCamera>(FindObjectsInactive.Include);
            chrysalisSize = juvenile != null ? Mathf.Max(0.25f, BodySize(juvenile) * 1.3f) : 0.6f;
            burstPoint = juvenile != null ? juvenile.position : Vector3.zero;
            EnsureChrysalis();
            chrysalis.gameObject.SetActive(juvenile != null);
        }

        private void DressBeat()
        {
            if (!beat.HasBurst)
            {
                if (juvenile != null) burstPoint = juvenile.position;
                if (topDown != null && topDown.isActiveAndEnabled) topDown.ZoomScale = beat.CameraZoom;
            }
            if (chrysalis == null || !chrysalis.gameObject.activeSelf) return;
            float glow = beat.Glow;
            // A breathing swell that quickens toward the burst.
            float pulse = 1f + 0.06f * Mathf.Sin(beat.Elapsed * (12f + 18f * beat.Charge));
            float size = chrysalisSize * (1f + ChrysalisGrowth * beat.Charge) * pulse * (beat.HasBurst ? 1f + 0.8f * (1f - glow) : 1f);
            chrysalis.position = burstPoint;
            chrysalis.localScale = new Vector3(size * 0.8f, size * 0.8f, size * 1.15f);
            if (juvenile != null) chrysalis.rotation = juvenile.rotation;
            SetGlow(chrysalisMaterial, glow * 3f);
            if (glow <= 0f && beat.HasBurst) chrysalis.gameObject.SetActive(false);
        }

        private void OnBurst()
        {
            if (topDown != null) topDown.ZoomScale = 1f;
            if (chase != null)
            {
                chase.BlendFromCurrent(MoltTransition.HandoffSeconds);
                chase.Punch(MoltTransition.BurstPunch);
            }
            SpawnShards(burstPoint);
            popPending = true;
            popAge = -1f;
        }

        private void EndBeat()
        {
            if (topDown != null) topDown.ZoomScale = 1f;
            if (chrysalis != null) chrysalis.gameObject.SetActive(false);
            // A networked adult that never showed during the beat appears at full size.
            popPending = false;
            beat = null;
        }

        // The adult the chase camera follows (local, or this player's networked bug once it arrives) pops up from small.
        // Its root is scaled, not its model: the model's scale belongs to LifeGrowth.
        // No bug's NetworkTransform syncs scale, so the pop stays on this machine.
        private void TickPop()
        {
            if (popPending && chase != null)
            {
                IChaseTarget followed = chase.Following;
                // Online the stand-in local adult stays switched off: wait for the networked bug to arrive.
                if (followed != null && followed.transform.gameObject.activeInHierarchy)
                {
                    popPending = false;
                    popSize = CreatureSize.Ensure(followed.transform.gameObject);
                    popTarget = followed.transform;
                    popRestScale = popTarget.localScale;
                    popAge = 0f;
                    // An adult that arrives late, over the network, still has them open as the beat ends.
                    WingFlap wings = popTarget.GetComponentInChildren<WingFlap>(true);
                    if (wings != null && beat != null) wings.Unfurl(MoltTransition.TotalSeconds - beat.Elapsed);
                }
            }
            if (popTarget == null || popAge < 0f) return;
            popAge += Time.deltaTime;
            if (popAge >= MoltTransition.PopSeconds)
            {
                popTarget.localScale = popRestScale;
                popSize.PassingScale = 1f;
                popTarget = null;
                popAge = -1f;
                return;
            }
            float pop = MoltTransition.PopScale(popAge);
            popTarget.localScale = popRestScale * pop;
            popSize.PassingScale = pop;
        }

        private void SpawnShards(Vector3 at)
        {
            EnsureShards();
            float size = Mathf.Clamp(chrysalisSize * 0.22f, 0.06f, 0.3f);
            for (int i = 0; i < ShardCount; i++)
            {
                float angle = (i + Random.value * 0.6f) / ShardCount * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0.55f + Random.value * 0.6f, Mathf.Sin(angle)).normalized;
                shardVelocity[i] = dir * ShardSpeed * (0.7f + Random.value * 0.6f);
                shards[i].position = at;
                shards[i].localScale = Vector3.one * size;
                shards[i].gameObject.SetActive(true);
            }
            shardAge = 0f;
            SetGlow(shardMaterial, 4f);
        }

        private void TickShards()
        {
            if (shardAge < 0f) return;
            float dt = Time.deltaTime;
            shardAge += dt;
            float t = shardAge / ShardSeconds;
            bool done = t >= 1f;
            for (int i = 0; i < ShardCount; i++)
            {
                if (shards[i] == null) continue;
                if (done)
                {
                    shards[i].gameObject.SetActive(false);
                    continue;
                }
                shardVelocity[i] += Vector3.down * (6f * dt);
                shards[i].position += shardVelocity[i] * dt;
                shards[i].localScale *= Mathf.Exp(-3f * dt);
            }
            if (done) shardAge = -1f;
            else SetGlow(shardMaterial, 4f * (1f - t));
        }

        private void EnsureChrysalis()
        {
            if (chrysalis != null) return;
            chrysalisMaterial ??= MakeGlowMaterial("Chrysalis (runtime)");
            chrysalis = MakeShape(PrimitiveType.Sphere, "Chrysalis", chrysalisMaterial);
        }

        private void EnsureShards()
        {
            shardMaterial ??= MakeGlowMaterial("Molt Shard (runtime)");
            for (int i = 0; i < ShardCount; i++)
            {
                if (shards[i] == null) shards[i] = MakeShape(PrimitiveType.Cube, "MoltShard", shardMaterial);
            }
        }

        private Transform MakeShape(PrimitiveType type, string shapeName, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = shapeName;
            Destroy(go.GetComponent<Collider>());
            Renderer renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            return go.transform;
        }

        private static Material MakeGlowMaterial(string materialName)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { color = GlowColor, name = materialName };
            if (mat.HasProperty("_EmissionColor")) mat.EnableKeyword("_EMISSION");
            return mat;
        }

        private static void SetGlow(Material mat, float intensity)
        {
            if (mat != null && mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", GlowColor * Mathf.Max(0f, intensity));
        }

        // The juvenile's longest side from its renderers, so the chrysalis wraps a nymph, a larva or a mantis alike.
        private static float BodySize(Transform body)
        {
            Renderer[] renderers = body.GetComponentsInChildren<Renderer>();
            bool any = false;
            var bounds = new Bounds(body.position, Vector3.zero);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!renderers[i].enabled) continue;
                if (!any) bounds = renderers[i].bounds;
                else bounds.Encapsulate(renderers[i].bounds);
                any = true;
            }
            Vector3 size = bounds.size;
            return any ? Mathf.Max(size.x, Mathf.Max(size.y, size.z)) : 0.5f;
        }
    }
}
