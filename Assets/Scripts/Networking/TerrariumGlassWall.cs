using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The terrarium glass round a generated marsh. It is invisible from afar: the glass shader shows a faint shimmer
    /// and reflection only within <see cref="MarshGenSettings.GlassFadeInDistance"/> of this machine's own bug (or the
    /// camera, when it has none in the air). That bug's flight box is moved out to the glass, and in the last metre
    /// (<see cref="TerrariumGlassRules.ContactZone"/>) it is nudged back with <see cref="MarshGenSettings.GlassBounceStrength"/>:
    /// a soft bump, never damage. Each machine bumps only the bug it flies, as it does for everything else about it.
    /// Added and configured by <see cref="MarshSpawner"/>.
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

        private Rect bounds;
        private float fadeIn;
        private float bounce;
        private Material material;
        private Transform ownBody;
        private Rigidbody ownRigidbody;

        public void Configure(Rect glassBounds, float fadeInDistance, float bounceStrength, Material glass)
        {
            bounds = glassBounds;
            fadeIn = fadeInDistance;
            bounce = bounceStrength;
            if (glass == null) return;
            material = new Material(glass) { name = "TerrariumGlass (instance)" };
            material.SetFloat(FadeInId, fadeIn);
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
        }
    }
}
