using System;
using DragonflyHunter.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Runs the marsh's weather. Added at runtime to the scenes in <see cref="Scenes"/>, so no scene edit is needed.
    /// The weather is a pure function of a seed and seconds into the run (<see cref="WeatherClock"/>), so the host only
    /// shares the seed and the server time the run started; every machine then computes the same sky, wind and rain.
    /// A client asks the host with a named message when it arrives (and again until answered); the host answers, and
    /// tells everyone when it starts hosting. Offline the local clock drives it. Each frame it feeds the rain particles,
    /// the wind sway shader globals, the sky's darkness and the rain that <see cref="MarshSight"/> scales every bug's
    /// visibility by. Gameplay reads <see cref="Current"/>,
    /// <see cref="FlightWeatherFor"/>, <see cref="RainAt"/> and <see cref="VisibilityMultiplier"/> (through
    /// <see cref="WeatherLookup"/>); visibility maths itself lives with the senses that use it.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public sealed class WeatherDriver : MonoBehaviour
    {
        public static readonly string[] Scenes = { "MarshRun" };

        private const string HelloMessage = "weather-hello";
        private const string SyncMessage = "weather-sync";
        private const float HelloRetrySeconds = 2f;
        private const float SkyLookupSeconds = 1f;

        private readonly WeatherRunClock runClock = new WeatherRunClock();
        private readonly WeatherWindSway sway = new WeatherWindSway();
        private WeatherSettings settings;
        private WeatherEffectTuning effectTuning;
        private WeatherClock clock;
        private WorldRole role;
        private double runSeconds;
        private CustomMessagingManager registeredWith;
        private bool registeredAsServer;
        private float nextHello;
        private WeatherRainFx rainFx;
        private MarshSky sky;
        private float nextSkyLookup;

        /// <summary>False on a client until the host's seed arrives; the weather reads as calm until then.</summary>
        public bool HasWeather => clock != null;
        public WeatherState Current => clock != null ? clock.Current : default;
        public WeatherEffectTuning EffectTuning => effectTuning;
        public int Seed => clock != null ? clock.Seed : 0;
        /// <summary>
        /// Seconds the marsh has run: carried over when a session starts or ends, and the host's on every client. The time of
        /// day reads it too (<see cref="DayCycleNetClock"/>).
        /// </summary>
        public double RunSeconds => runSeconds;
        /// <summary>Rain strength 0 to 1 in the open.</summary>
        public float Rain => clock != null ? clock.Current.Rain : 0f;
        /// <summary>How much of the normal view range is left in this rain: 1 when dry, never below the tuned floor.</summary>
        public float VisibilityMultiplier => WeatherEffects.VisibilityMultiplier(Rain, effectTuning);

        /// <summary>Every tick, with the new state.</summary>
        public event Action<WeatherState> Changed;
        public event Action RainBegan;
        public event Action RainEnded;
        /// <summary>A new spell began: (from, to).</summary>
        public event Action<WeatherKind, WeatherKind> TransitionStarted;

        // ---------- Finding the scenes that get weather ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            for (int i = 0; i < SceneManager.sceneCount; i++) Attach(SceneManager.GetSceneAt(i));
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach(scene);

        private static void Attach(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || Array.IndexOf(Scenes, scene.name) < 0) return;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.GetComponentInChildren<WeatherDriver>(true) != null) return;
            var go = new GameObject("Weather");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<WeatherDriver>();
        }

        // ---------- Lifetime ----------

        private void Awake()
        {
            settings = WeatherSettings.Load();
            effectTuning = settings.EffectTuning;
            role = NetSession.Role;
            EnterRole(role);

            var rain = new GameObject("Rain");
            rain.transform.SetParent(transform, false);
            rainFx = rain.AddComponent<WeatherRainFx>();
        }

        private void OnDisable()
        {
            sway.Clear();
            MarshSight.SetWeather(0f, effectTuning);
            if (sky != null) sky.WeatherDarkness = 0f;
            if (rainFx != null) rainFx.Apply(0f, Vector3.zero);
        }

        private void OnDestroy()
        {
            Unregister();
            UseClock(null);
        }

        // ---------- Every frame ----------

        private void Update()
        {
            Listen();
            WorldRole current = NetSession.Role;
            if (current != role)
            {
                role = current;
                EnterRole(current);
            }

            if (role == WorldRole.Remote && clock == null && registeredWith != null && NetworkManager.Singleton.IsConnectedClient
                && Time.unscaledTime >= nextHello)
            {
                nextHello = Time.unscaledTime + HelloRetrySeconds;
                SayHello(registeredWith);
            }

            runSeconds = runClock.Advance(runSeconds, ClockNow(), Time.deltaTime);
            if (clock == null)
            {
                ApplyLooks(default(WeatherState), Time.deltaTime);
                return;
            }
            clock.Tick(runSeconds);
            ApplyLooks(clock.Current, Time.deltaTime);
        }

        /// <summary>What rain, wind and darkness do to a flyer of <paramref name="species"/> at <paramref name="position"/>.</summary>
        public FlightWeather FlightWeatherFor(SpeciesId species, Vector3 position)
        {
            if (clock == null) return FlightWeather.Calm;
            bool sheltered = ShelterMarker.Covers(position, WeatherEffects.FitsLowShelter(species));
            return FlightWeather.For(clock.Current, species, sheltered, effectTuning);
        }

        /// <summary>Rain strength at a point: 0 under a <see cref="ShelterMarker"/>.</summary>
        public float RainAt(Vector3 position) => ShelterMarker.Covers(position) ? 0f : Rain;

        /// <summary>How many times faster eaten nectar grows back in this rain (the host applies it).</summary>
        public float NectarRegrowRate => WeatherEffects.NectarRefillMultiplier(Rain, effectTuning);

        private void ApplyLooks(in WeatherState state, float deltaTime)
        {
            sway.Push(state, deltaTime);
            MarshSight.SetWeather(state.Rain, effectTuning);
            if (rainFx != null) rainFx.Apply(state.Rain, state.Wind);
            if (sky == null && Time.unscaledTime >= nextSkyLookup)
            {
                nextSkyLookup = Time.unscaledTime + SkyLookupSeconds;
                sky = FindAnyObjectByType<MarshSky>();
            }
            if (sky != null) sky.WeatherDarkness = state.SkyDarkness;
        }

        // ---------- Clocks ----------

        private static double ClockNow()
        {
            // A private host pauses, and server time does not.
            return NetSession.IsShared ? NetworkManager.Singleton.ServerTime.Time : Time.timeAsDouble;
        }

        /// <summary>
        /// Offline and on the host the weather carries on from where it was on the new clock (a fresh seed if there was no
        /// weather yet). A client drops what it had and waits for the host's seed, so it never shows a different sky.
        /// </summary>
        private void EnterRole(WorldRole newRole)
        {
            if (newRole == WorldRole.Remote)
            {
                UseClock(null);
                runClock.Clear();
                nextHello = 0f;
                return;
            }
            if (clock == null) UseClock(WeatherClock.FromSettings(NewSeed(), settings));
            runClock.Rebase(ClockNow(), runSeconds);
            if (newRole == WorldRole.Authority) SendSync(null);
        }

        private static int NewSeed() => new System.Random().Next(int.MinValue, int.MaxValue);

        private void UseClock(WeatherClock next)
        {
            if (clock != null)
            {
                clock.Changed -= OnChanged;
                clock.RainBegan -= OnRainBegan;
                clock.RainEnded -= OnRainEnded;
                clock.TransitionStarted -= OnTransitionStarted;
            }
            clock = next;
            if (clock == null) return;
            clock.Changed += OnChanged;
            clock.RainBegan += OnRainBegan;
            clock.RainEnded += OnRainEnded;
            clock.TransitionStarted += OnTransitionStarted;
        }

        private void OnChanged(WeatherState state) => Changed?.Invoke(state);
        private void OnRainBegan() => RainBegan?.Invoke();
        private void OnRainEnded() => RainEnded?.Invoke();
        private void OnTransitionStarted(WeatherKind from, WeatherKind to) => TransitionStarted?.Invoke(from, to);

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
                return;
            }
            current.RegisterNamedMessageHandler(SyncMessage, OnSync);
            nextHello = 0f;
        }

        private void Unregister()
        {
            if (registeredWith == null) return;
            if (registeredAsServer) registeredWith.UnregisterNamedMessageHandler(HelloMessage);
            else registeredWith.UnregisterNamedMessageHandler(SyncMessage);
            registeredWith = null;
        }

        private static void SayHello(CustomMessagingManager messaging)
        {
            using var writer = new FastBufferWriter(4, Allocator.Temp);
            writer.WriteValueSafe((byte)0);
            messaging.SendNamedMessage(HelloMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
        }

        /// <summary>Host: a client arrived in the marsh and wants the weather.</summary>
        private void OnHello(ulong senderId, FastBufferReader reader) => SendSync(senderId);

        /// <summary>Host: sends the seed and start to one client, or to every other client when <paramref name="to"/> is null.</summary>
        private void SendSync(ulong? to)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (clock == null || manager == null || !manager.IsListening || !manager.IsServer || manager.CustomMessagingManager == null) return;
            using var writer = new FastBufferWriter(16, Allocator.Temp);
            writer.WriteValueSafe(clock.Seed);
            writer.WriteValueSafe(runClock.Origin);
            CustomMessagingManager messaging = manager.CustomMessagingManager;
            if (to.HasValue)
            {
                messaging.SendNamedMessage(SyncMessage, to.Value, writer, NetworkDelivery.ReliableSequenced);
                return;
            }
            var connected = manager.ConnectedClientsIds;
            for (int i = 0; i < connected.Count; i++)
                if (connected[i] != manager.LocalClientId)
                    messaging.SendNamedMessage(SyncMessage, connected[i], writer, NetworkDelivery.ReliableSequenced);
        }

        /// <summary>Client: the host's seed and the server time its run started.</summary>
        private void OnSync(ulong senderId, FastBufferReader reader)
        {
            if (senderId != NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out int seed);
            reader.ReadValueSafe(out double origin);
            if (clock == null || clock.Seed != seed) UseClock(WeatherClock.FromSettings(seed, settings));
            runClock.SetOrigin(origin);
        }
    }
}
