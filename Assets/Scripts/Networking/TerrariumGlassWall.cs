using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The terrarium glass round a generated marsh. It is invisible from afar: the glass shader shows a faint tint,
    /// shimmer, sky reflection and grazing-angle (fresnel) sheen only within
    /// <see cref="MarshGenSettings.GlassFadeInDistance"/> of this machine's own bug (or the camera, when it has none in
    /// the air). That bug's flight box is moved out to the glass, and in the last metre
    /// (<see cref="TerrariumGlassRules.ContactZone"/>) it is nudged back with <see cref="MarshGenSettings.GlassBounceStrength"/>:
    /// a soft bump, never damage. Each machine bumps only the bug it flies, as it does for everything else about it.
    /// The look comes from <see cref="MarshGenSettings"/> (Terrarium glass), and the tint leans toward the current haze
    /// colour so the pane belongs to the time of day. Added and configured by <see cref="MarshSpawner"/>.
    /// </summary>
    // After the flight controllers, so the bump is the last word on this physics step's velocity.
    [DefaultExecutionOrder(100)]
    public sealed class TerrariumGlassWall : MonoBehaviour
    {
        private const float WallBottom = -3f;
        private const float WallTop = 40f;
        // The flight box stops this far inside the glass, so a bug can touch it but never pass.
        private const float BoxInset = 0.3f;

        private static readonly int ViewerId = Shader.PropertyToID("_GlassViewer");
        private static readonly int FadeInId = Shader.PropertyToID("_GlassFadeIn");
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int ReflectionId = Shader.PropertyToID("_Reflection");
        private static readonly int ShimmerSpeedId = Shader.PropertyToID("_ShimmerSpeed");
        private static readonly int BandScaleId = Shader.PropertyToID("_BandScale");

        private Rect bounds;
        private float fadeIn;
        private float bounce;
        private Material material;
        private Color tint = Color.white;
        private float skyTint;
        private Transform ownBody;
        private Rigidbody ownRigidbody;

        /// <param name="look">The glass's fade-in, bounce and look (tint, opacity, reflection, shimmer).</param>
        public void Configure(Rect glassBounds, MarshGenSettings look, Material glass)
        {
            bounds = glassBounds;
            fadeIn = look.GlassFadeInDistance;
            bounce = look.GlassBounceStrength;
            tint = look.GlassTint;
            skyTint = look.GlassSkyTint;
            if (glass == null) return;
            material = new Material(glass) { name = "TerrariumGlass (instance)" };
            material.SetFloat(FadeInId, fadeIn);
            material.SetColor(TintId, tint);
            material.SetFloat(OpacityId, look.GlassOpacity);
            material.SetFloat(ReflectionId, look.GlassReflection);
            material.SetFloat(ShimmerSpeedId, look.GlassShimmerSpeed);
            material.SetFloat(BandScaleId, look.GlassBandScale);
            var walls = new GameObject("Glass");
            walls.transform.SetParent(transform, false);
            walls.AddComponent<MeshFilter>().sharedMesh = MarshMeshes.GlassWalls(bounds, WallBottom, WallTop);
            var renderer = walls.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }

        private void LateUpdate()
        {
            FindOwnBug();
            if (material == null) return;
            Vector3 viewer = ownBody != null ? ownBody.position : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            material.SetVector(ViewerId, new Vector4(viewer.x, viewer.y, viewer.z, 1f));
            // The day cycle sets the haze every frame: leaning the pane toward it keeps the glass in the scene's light.
            Color c = Color.Lerp(tint, RenderSettings.fogColor, skyTint);
            c.a = tint.a;
            material.SetColor(TintId, c);
        }

        private void FixedUpdate()
        {
            if (ownRigidbody == null || ownRigidbody.isKinematic) return;
            Vector3 v = ownRigidbody.linearVelocity;
            Vector3 bumped = TerrariumGlassRules.Bump(bounds, ownRigidbody.position, v, bounce);
            if (bumped != v) ownRigidbody.linearVelocity = bumped;
        }

        /// <summary>The bug this machine flies: its networked player object online, the scene's own adult offline.</summary>
        private void FindOwnBug()
        {
            Transform body = null;
            if (NetSession.IsActive)
            {
                NetworkManager manager = NetworkManager.Singleton;
                NetworkObject player = manager != null && manager.SpawnManager != null ? manager.SpawnManager.GetLocalPlayerObject() : null;
                if (player != null) body = player.transform;
            }
            else
            {
                var bugs = MarshBugs.All;
                for (int i = 0; i < bugs.Count; i++)
                {
                    if (bugs[i] != null && bugs[i].IsPlayerControlled && bugs[i].Body != null && bugs[i].Body.gameObject.activeInHierarchy)
                    {
                        body = bugs[i].Body;
                        break;
                    }
                }
            }
            if (body == ownBody) return;
            ownBody = body;
            ownRigidbody = body != null ? body.GetComponent<Rigidbody>() : null;
            if (body == null) return;
            var half = new Vector2(bounds.width * 0.5f - BoxInset, bounds.height * 0.5f - BoxInset);
            if (body.TryGetComponent(out DragonflyController dragonfly)) dragonfly.SetArenaHalfSize(half);
            if (body.TryGetComponent(out MothController moth)) moth.SetArenaHalfSize(half);
            if (body.TryGetComponent(out MantisController mantis)) mantis.SetArenaHalfSize(half);
        }
    }
}
