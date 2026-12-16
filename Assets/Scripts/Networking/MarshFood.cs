using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Makes eaten nectar flowers and larva leaves grow back slowly, near where they were, the same for everyone.
    /// The flower and leaf scripts still decide when the local moth eats; this watches for that, shrinks the eaten one
    /// away, switches it off, and lets the world's <see cref="FoodRegrowth"/> planner (offline, or on the host) decide
    /// when and where it grows back, capped per area. A client that eats tells the host; the host tells every client
    /// what was eaten and what grew back, and a joining client asks for what is currently missing. Everything grows in
    /// softly on every machine. Every machine finds the same food in the same order (sorted by position), so an index
    /// names an item in messages. Created once at start-up and kept across scenes, like <see cref="HitFeedback"/>.
    /// Numbers: <see cref="FoodRegrowthSettings"/>. The flower's and leaf's own refill timers (20 and 25 seconds) still
    /// run underneath; a regrown item stays uneatable until its own timer is done too.
    /// </summary>
    public sealed class MarshFood : MonoBehaviour
    {
        private const string HelloMessage = "food-hello";
        private const string EatenMessage = "food-eaten";
        private const string StateMessage = "food-state";
        private const byte OpEaten = 0;
        private const byte OpRegrown = 1;
        private const int EntryBytes = 1 + 2 + 12;
        private const float TickSeconds = 0.25f;

        private sealed class Entry
        {
            public FoodKind Kind;
            public Behaviour Food;
            public NectarFlower Flower;
            public GameObject Visual;
            public Vector3 FullScale;
            public bool Alive = true;
            public float FadeStarted = -1f;
            public float GrowStarted = -1f;
            /// <summary>Grown back but not eatable yet: the flower's or leaf's own refill timer is still running here.</summary>
            public bool Waiting;
            /// <summary>When the local leaf's own regrow timer ends (only on the machine whose larva ate it).</summary>
            public float LeafReadyAt;
        }

        // LeafFood's default regrow time, plus a little: its own timer hides the leaf again if it wakes up early.
        private const float LeafOwnRegrowSeconds = 25.5f;

        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<int> regrown = new List<int>();
        private readonly List<ulong> recipients = new List<ulong>();
        private readonly List<int> pending = new List<int>();
        private FoodRegrowth planner;
        private readonly WeatherLookup weather = new WeatherLookup();
        private FoodRegrowthSettings settings;
        private CustomMessagingManager registeredWith;
        private bool registeredAsServer;
        private WorldRole role;
        private float tickTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("MarshFood");
            DontDestroyOnLoad(go);
            go.AddComponent<MarshFood>();
        }

        private void Awake()
        {
            settings = FoodRegrowthSettings.Load();
            role = NetSession.Role;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            Collect();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            Unregister();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Collect();
        private void OnSceneUnloaded(Scene scene) => Collect();

        /// <summary>
        /// The food in the scene changed (a generated marsh was built): find it all again. A client asks the host again
        /// what is missing, since the old indices named the old food.
        /// </summary>
        public void Rescan()
        {
            Collect();
            if (registeredWith != null && !registeredAsServer) SayHello(registeredWith);
        }

        /// <summary>Finds every flower and leaf in the loaded scenes, in a fixed order, all standing.</summary>
        private void Collect()
        {
            entries.Clear();
            var found = new List<Entry>();
            foreach (NectarFlower flower in FindObjectsByType<NectarFlower>(FindObjectsInactive.Include))
            {
                Transform petals = flower.transform.Find("Petals");
                found.Add(MakeEntry(FoodKind.Nectar, flower, petals != null ? petals.gameObject : FirstVisual(flower.transform), flower));
            }
            foreach (LeafFood leaf in FindObjectsByType<LeafFood>(FindObjectsInactive.Include))
            {
                Transform blade = leaf.transform.Find("Blade");
                found.Add(MakeEntry(FoodKind.Leaf, leaf, blade != null ? blade.gameObject : FirstVisual(leaf.transform), null));
            }
            found.Sort(Compare);
            entries.AddRange(found);

            planner = FoodRegrowth.From(settings, new SeededNpcRandom(entries.Count * 7919 + 17));
            for (int i = 0; i < entries.Count; i++) planner.Add(entries[i].Kind, entries[i].Food.transform.position);
        }

        private static Entry MakeEntry(FoodKind kind, Behaviour food, GameObject visual, NectarFlower flower) => new Entry
        {
            Kind = kind,
            Food = food,
            Flower = flower,
            Visual = visual,
            FullScale = visual != null ? visual.transform.localScale : Vector3.one,
        };

        private static GameObject FirstVisual(Transform root)
        {
            Renderer renderer = root.GetComponentInChildren<Renderer>(true);
            return renderer != null ? renderer.gameObject : null;
        }

        private static int Compare(Entry a, Entry b)
        {
            if (a.Kind != b.Kind) return a.Kind.CompareTo(b.Kind);
            Vector3 pa = a.Food.transform.position;
            Vector3 pb = b.Food.transform.position;
            int c = Round(pa.x).CompareTo(Round(pb.x));
            if (c != 0) return c;
            c = Round(pa.z).CompareTo(Round(pb.z));
            return c != 0 ? c : Round(pa.y).CompareTo(Round(pb.y));
        }

        // Centimetres: identical scenes sort identically even with float noise.
        private static int Round(float value) => Mathf.RoundToInt(value * 100f);

        private void Update()
        {
            Listen();
            WorldRole current = NetSession.Role;
            if (current != role)
            {
                role = current;
                // A new session or the end of one: everything stands again and the new world decides from here.
                for (int i = 0; i < entries.Count; i++)
                    if (!entries[i].Alive) Regrow(i, entries[i].Food != null ? entries[i].Food.transform.position : Vector3.zero, false);
                Collect();
            }

            Animate();
            WatchForEating();

            if (role == WorldRole.Remote || planner == null) return;
            tickTimer -= Time.deltaTime;
            if (tickTimer > 0f) return;
            tickTimer = TickSeconds;
            // Rain hurries nectar, decided here with the rest of regrowth so clients just hear what grew back.
            planner.NectarRegrowRate = weather.NectarRegrowRate;
            if (planner.Tick(Time.time, regrown) == 0) return;
            for (int i = 0; i < regrown.Count; i++)
            {
                int id = regrown[i];
                Vector3 position = planner.PositionOf(id);
                Regrow(id, position, true);
                pending.Add(id);
            }
            Broadcast(OpRegrown, pending, null);
            pending.Clear();
        }

        // ---------- Every machine ----------

        /// <summary>The local moth or larva ate something: the flower or leaf script hid it. Take it from there.</summary>
        private void WatchForEating()
        {
            for (int i = 0; i < entries.Count; i++)
            {
                Entry entry = entries[i];
                if (!entry.Alive || entry.Food == null || !entry.Food.isActiveAndEnabled) continue;
                bool eaten = entry.Flower != null ? !entry.Flower.HasNectar : entry.Visual != null && !entry.Visual.activeSelf;
                if (!eaten) continue;

                if (entry.Flower == null) entry.LeafReadyAt = Time.time + LeafOwnRegrowSeconds;
                Wither(i, true);
                if (role == WorldRole.Remote)
                {
                    SendEaten(i);
                    continue;
                }
                planner.Eat(i, Time.time);
                pending.Add(i);
                Broadcast(OpEaten, pending, null);
                pending.Clear();
            }
        }

        /// <summary>Takes an item out of play: no eating, and its visual shrinks away (or vanishes for a late joiner).</summary>
        private void Wither(int id, bool fade)
        {
            Entry entry = entries[id];
            if (!entry.Alive) return;
            entry.Alive = false;
            entry.GrowStarted = -1f;
            entry.Waiting = false;
            if (entry.Food != null) entry.Food.enabled = false;
            if (entry.Visual == null) return;
            entry.Visual.SetActive(fade);
            entry.FadeStarted = fade ? Time.time : -1f;
            if (!fade) entry.Visual.transform.localScale = entry.FullScale;
        }

        /// <summary>Puts an item back at <paramref name="position"/>: it grows in, then can be eaten again.</summary>
        private void Regrow(int id, Vector3 position, bool grow)
        {
            Entry entry = entries[id];
            if (entry.Alive || entry.Food == null) return;
            entry.Alive = true;
            entry.FadeStarted = -1f;
            entry.Food.transform.position = position;
            if (entry.Visual != null)
            {
                entry.Visual.SetActive(true);
                entry.Visual.transform.localScale = grow ? entry.FullScale * 0.01f : entry.FullScale;
            }
            entry.GrowStarted = grow ? Time.time : -1f;
            // Eatable only once fully grown, and once its own refill timer has run out.
            if (!grow) entry.Waiting = true;
        }

        private void Animate()
        {
            float now = Time.time;
            for (int i = 0; i < entries.Count; i++)
            {
                Entry entry = entries[i];
                if (entry.Waiting && entry.Food != null && Ready(entry))
                {
                    entry.Waiting = false;
                    entry.Food.enabled = true;
                }
                if (entry.Visual == null) continue;
                FoodRegrowthTuning tuning = settings.TuningFor(entry.Kind);
                if (entry.FadeStarted >= 0f)
                {
                    float t = tuning.FadeOutSeconds > 0f ? (now - entry.FadeStarted) / tuning.FadeOutSeconds : 1f;
                    if (t >= 1f)
                    {
                        entry.FadeStarted = -1f;
                        entry.Visual.SetActive(false);
                        entry.Visual.transform.localScale = entry.FullScale;
                        continue;
                    }
                    // Wilt: shrink, flattening a little faster than it narrows.
                    float k = 1f - t * t;
                    entry.Visual.transform.localScale = new Vector3(entry.FullScale.x * k, entry.FullScale.y * k * k, entry.FullScale.z * k);
                }
                else if (entry.GrowStarted >= 0f)
                {
                    float t = tuning.GrowInSeconds > 0f ? (now - entry.GrowStarted) / tuning.GrowInSeconds : 1f;
                    if (t >= 1f)
                    {
                        entry.GrowStarted = -1f;
                        entry.Visual.transform.localScale = entry.FullScale;
                        entry.Waiting = true;
                        continue;
                    }
                    float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                    entry.Visual.transform.localScale = entry.FullScale * Mathf.Max(0.01f, eased);
                }
            }
        }

        /// <summary>
        /// The flower and leaf scripts keep their own refill timers running underneath. Switching one back on before
        /// its timer ends would hide it again at once (and read as eaten), so it stays off, fully grown, until then.
        /// </summary>
        private static bool Ready(Entry entry) =>
            entry.Flower != null ? entry.Flower.HasNectar : Time.time >= entry.LeafReadyAt;

        // ---------- Messages ----------

        /// <summary>Follows the NetworkManager: a fresh messaging manager comes with every session.</summary>
        private void Listen()
        {
            NetworkManager manager = NetworkManager.Singleton;
            CustomMessagingManager current = manager != null && manager.IsListening ? manager.CustomMessagingManager : null;
            bool asServer = current != null && manager.IsServer;
            if (current == registeredWith && asServer == registeredAsServer) return;
            Unregister();
            if (current == null) return;
            registeredWith = current;
            registeredAsServer = asServer;
            if (asServer)
            {
                current.RegisterNamedMessageHandler(HelloMessage, OnHello);
                current.RegisterNamedMessageHandler(EatenMessage, OnEatenRequest);
                return;
            }
            current.RegisterNamedMessageHandler(StateMessage, OnState);
            SayHello(current);
        }

        /// <summary>Client: asks the host what is missing right now.</summary>
        private static void SayHello(CustomMessagingManager messaging)
        {
            using var writer = new FastBufferWriter(4, Allocator.Temp);
            writer.WriteValueSafe((byte)0);
            messaging.SendNamedMessage(HelloMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
        }

        private void Unregister()
        {
            if (registeredWith == null) return;
            if (registeredAsServer)
            {
                registeredWith.UnregisterNamedMessageHandler(HelloMessage);
                registeredWith.UnregisterNamedMessageHandler(EatenMessage);
            }
            else registeredWith.UnregisterNamedMessageHandler(StateMessage);
            registeredWith = null;
        }

        private void SendEaten(int id)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || manager.CustomMessagingManager == null) return;
            using var writer = new FastBufferWriter(4, Allocator.Temp);
            writer.WriteValueSafe((ushort)id);
            manager.CustomMessagingManager.SendNamedMessage(EatenMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
        }

        /// <summary>Host: a client's moth or larva ate something.</summary>
        private void OnEatenRequest(ulong senderId, FastBufferReader reader)
        {
            reader.ReadValueSafe(out ushort id);
            if (planner == null || id >= entries.Count || !planner.Eat(id, Time.time)) return;
            Wither(id, true);
            pending.Add(id);
            Broadcast(OpEaten, pending, null);
            pending.Clear();
        }

        /// <summary>Host: a client joined. Tell it everything that is growing back now.</summary>
        private void OnHello(ulong senderId, FastBufferReader reader)
        {
            if (planner == null) return;
            for (int i = 0; i < entries.Count; i++)
                if (!planner.IsAlive(i)) pending.Add(i);
            if (pending.Count > 0)
            {
                recipients.Clear();
                recipients.Add(senderId);
                Broadcast(OpEaten, pending, recipients);
            }
            pending.Clear();
        }

        /// <summary>Client: what the host says was eaten or grew back.</summary>
        private void OnState(ulong senderId, FastBufferReader reader)
        {
            if (senderId != NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out ushort count);
            for (int i = 0; i < count; i++)
            {
                reader.ReadValueSafe(out byte op);
                reader.ReadValueSafe(out ushort id);
                reader.ReadValueSafe(out Vector3 position);
                if (id >= entries.Count) continue;
                if (op == OpEaten) Wither(id, entries[id].Visual != null && entries[id].Visual.activeInHierarchy);
                else if (op == OpRegrown) Regrow(id, position, true);
            }
        }

        /// <summary>Host: sends <paramref name="ids"/> with one op to the given clients, or every other client.</summary>
        private void Broadcast(byte op, List<int> ids, List<ulong> to)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (ids.Count == 0 || manager == null || !manager.IsListening || !manager.IsServer || manager.CustomMessagingManager == null) return;
            if (to == null)
            {
                recipients.Clear();
                IReadOnlyList<ulong> connected = manager.ConnectedClientsIds;
                for (int i = 0; i < connected.Count; i++)
                    if (connected[i] != manager.LocalClientId) recipients.Add(connected[i]);
                to = recipients;
            }
            if (to.Count == 0) return;

            using var writer = new FastBufferWriter(2 + ids.Count * EntryBytes, Allocator.Temp);
            writer.WriteValueSafe((ushort)ids.Count);
            for (int i = 0; i < ids.Count; i++)
            {
                writer.WriteValueSafe(op);
                writer.WriteValueSafe((ushort)ids[i]);
                writer.WriteValueSafe(planner.PositionOf(ids[i]));
            }
            manager.CustomMessagingManager.SendNamedMessage(StateMessage, to, writer, NetworkDelivery.ReliableSequenced);
        }
    }
}
