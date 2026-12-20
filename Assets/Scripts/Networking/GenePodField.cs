using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The Gene Pods lying in the marsh: samples dropped by a dead bug or by a full abdomen, glowing where anyone with a
    /// free slot can fly through and take them. Offline this machine decides everything. Online the host's
    /// <see cref="GenePodLedger"/> decides: drops and claims go through the owner's <see cref="PlayerCombat"/> RPCs and
    /// every machine mirrors the result, so a pod is taken by exactly one player. A player with no networked body (a
    /// juvenile) drops pods only it can see. Driven by <see cref="MarshExtraction"/>, which knows the local player.
    /// </summary>
    public sealed class GenePodField : MonoBehaviour
    {
        private const float ClaimRetrySeconds = 0.5f;
        private static readonly Color PodColor = new Color(0.55f, 1f, 0.6f);
        private static GenePodField found;

        private readonly GenePodLedger shared = new GenePodLedger();
        private readonly GenePodLedger localOnly = new GenePodLedger();
        private readonly Dictionary<int, GameObject> sharedViews = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> localViews = new Dictionary<int, GameObject>();
        private readonly List<int> scratchIds = new List<int>();

        private Material podMaterial;
        private AbdomenLoot abdomen;
        private int claimId;
        private float claimAt = -100f;

        /// <summary>The marsh the pods settle on; null before one is built.</summary>
        public MarshLayout Layout { get; set; }

        /// <summary>Pods this machine can see.</summary>
        public int Count => shared.Count + localOnly.Count;

        /// <summary>Raised on this machine when the local player picks up a pod.</summary>
        public event System.Action<GeneSample> PickedUp;

        public static GenePodField Find() => found != null ? found : found = FindAnyObjectByType<GenePodField>();

        private void OnDestroy()
        {
            Clear();
            if (podMaterial != null) Destroy(podMaterial);
            if (found == this) found = null;
        }

        /// <summary>Removes every pod, for a new marsh.</summary>
        public void Clear()
        {
            shared.Clear();
            localOnly.Clear();
            DestroyViews(sharedViews);
            DestroyViews(localViews);
        }

        // ---------- Dropping ----------

        /// <summary>
        /// Drops pod <paramref name="index"/> of <paramref name="count"/> around <paramref name="origin"/>. Online the host
        /// is asked through <paramref name="owned"/>, this player's networked body.
        /// </summary>
        public void Drop(GeneSample sample, Vector3 origin, int index, int count, PlayerCombat owned)
        {
            if (!sample.IsValid) return;
            Vector3 at = Settle(GenePodRules.DropPosition(origin, index, count));
            if (!NetSession.IsActive) HostAdd(sample, at);
            else if (owned != null && owned.IsSpawned) owned.RequestDropPod(sample, at);
            else AddView(localViews, localOnly.Add(sample, at), at);
        }

        // ---------- Where the world is decided ----------

        public int HostAdd(GeneSample sample, Vector3 position)
        {
            int id = shared.Add(sample, position);
            AddView(sharedViews, id, position);
            return id;
        }

        public bool HostTake(int id, out GenePodRecord pod)
        {
            if (!shared.TryTake(id, out pod)) return false;
            RemoveView(sharedViews, id);
            return true;
        }

        // ---------- Mirrors ----------

        public void MirrorPut(int id, GeneSample sample, Vector3 position)
        {
            if (shared.Put(id, sample, position)) AddView(sharedViews, id, position);
        }

        public void MirrorRemove(int id)
        {
            shared.Remove(id);
            RemoveView(sharedViews, id);
        }

        /// <summary>The host gave this machine's player a pod it claimed.</summary>
        public void Granted(GeneSample sample)
        {
            if (abdomen == null) return;
            if (abdomen.Collect(sample) == LootCollectResult.Carried) PickedUp?.Invoke(sample);
        }

        // ---------- Every frame ----------

        /// <summary>Picks up a pod the local player at <paramref name="player"/> is touching, if its abdomen has room.</summary>
        public void Tick(bool hasPlayer, Vector3 player, AbdomenLoot carried, PlayerCombat owned)
        {
            abdomen = carried;
            Animate();
            if (!hasPlayer || carried == null || !carried.HasRoom) return;

            if (localOnly.TryFindNearest(player, GenePodRules.PickupRadius * Traits.SenseScale, out GenePodRecord own) && localOnly.TryTake(own.Id, out own))
            {
                RemoveView(localViews, own.Id);
                Granted(own.Sample);
                return;
            }
            if (!shared.TryFindNearest(player, GenePodRules.PickupRadius * Traits.SenseScale, out GenePodRecord pod)) return;
            if (!NetSession.IsActive)
            {
                if (HostTake(pod.Id, out pod)) Granted(pod.Sample);
                return;
            }
            if (owned == null || !owned.IsSpawned) return;
            if (claimId == pod.Id && Time.unscaledTime - claimAt < ClaimRetrySeconds) return;
            claimId = pod.Id;
            claimAt = Time.unscaledTime;
            owned.RequestClaimPod(pod.Id);
        }

        private void Animate()
        {
            float t = Time.time;
            AnimateViews(shared, sharedViews, t);
            AnimateViews(localOnly, localViews, t);
        }

        private static void AnimateViews(GenePodLedger ledger, Dictionary<int, GameObject> views, float t)
        {
            IReadOnlyList<GenePodRecord> pods = ledger.Pods;
            for (int i = 0; i < pods.Count; i++)
            {
                if (!views.TryGetValue(pods[i].Id, out GameObject view) || view == null) continue;
                float phase = pods[i].Id * 1.7f;
                view.transform.position = pods[i].Position + Vector3.up * (Mathf.Sin(t * 2f + phase) * 0.15f);
                view.transform.rotation = Quaternion.Euler(0f, t * 60f + phase * 30f, 20f);
            }
        }

        // ---------- Placement and looks ----------

        private Vector3 Settle(Vector3 at)
        {
            if (Layout == null) return at;
            var flat = new Vector2(at.x, at.z);
            float surface = MarshLayoutQueries.GroundAt(Layout, flat);
            for (int i = 0; i < Layout.Ponds.Count; i++)
            {
                MarshPond pond = Layout.Ponds[i];
                if (MarshLayoutQueries.InWater(pond, flat)) surface = Mathf.Max(surface, MarshLayoutQueries.WaterLevel(Layout, pond));
            }
            return new Vector3(at.x, surface + GenePodRules.HoverHeight, at.z);
        }

        private void AddView(Dictionary<int, GameObject> views, int id, Vector3 position)
        {
            if (id <= 0 || views.ContainsKey(id)) return;
            GameObject pod = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pod.name = "GenePod";
            Destroy(pod.GetComponent<Collider>());
            pod.transform.SetParent(transform, false);
            pod.transform.position = position;
            pod.transform.localScale = new Vector3(0.38f, 0.55f, 0.38f);
            pod.GetComponent<Renderer>().sharedMaterial = PodMaterial();
            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(pod.transform, false);
            light.type = LightType.Point;
            light.color = PodColor;
            light.range = 4f;
            light.intensity = 1.4f;
            light.shadows = LightShadows.None;
            views[id] = pod;
        }

        private static void RemoveView(Dictionary<int, GameObject> views, int id)
        {
            if (!views.TryGetValue(id, out GameObject view)) return;
            views.Remove(id);
            if (view != null) Destroy(view);
        }

        private void DestroyViews(Dictionary<int, GameObject> views)
        {
            scratchIds.Clear();
            scratchIds.AddRange(views.Keys);
            for (int i = 0; i < scratchIds.Count; i++) RemoveView(views, scratchIds[i]);
        }

        private Material PodMaterial()
        {
            if (podMaterial != null) return podMaterial;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            podMaterial = new Material(shader != null ? shader : Shader.Find("Standard")) { name = "GenePod" };
            podMaterial.color = PodColor * 0.6f;
            podMaterial.EnableKeyword("_EMISSION");
            podMaterial.SetColor("_EmissionColor", PodColor * 2.2f);
            return podMaterial;
        }
    }
}
