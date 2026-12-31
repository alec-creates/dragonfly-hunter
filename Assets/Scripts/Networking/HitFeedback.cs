using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// What a landed bite looks, sounds and feels like, for everyone nearby. The bite is decided where the world is
    /// decided (offline, or on the host, by <see cref="MarshStrikes"/>); that machine plays the hit and sends it to
    /// every client in one small named message, and each client plays it from there, culled by distance.
    /// Everyone nearby sees the burst (flecks for a bite; sparks and a swoosh streak for a dash hit), the victim's
    /// white flash, and hears the hit. Only the attacker gets the hit-stop, camera kick and hitmarker; only the victim gets
    /// the red screen edge and the hurt sound; the victim's owner applies a dash hit's knockback.
    /// Tuning is <see cref="HitFeedbackSettings"/>. Created once at start-up and kept across scenes.
    /// </summary>
    public sealed class HitFeedback : MonoBehaviour
    {
        private const string MessageName = "hit-fx";
        private const int MessageBytes = 64;
        private const ulong NoObject = ulong.MaxValue;
        // Where on the victim the hit lands: this far in from its centre toward the attacker.
        private const float ContactOffset = 0.25f;
        private const int EdgeTextureSize = 64;

        private readonly List<ulong> recipients = new List<ulong>();

        private HitFeedbackSettings settings;
        private HitFxPool pool;
        private AudioSource hurtSource;
        private Texture2D edgeTex;
        private CustomMessagingManager registeredWith;
        private ChaseCamera chase;
        private TopDownCamera topDown;
        private float hurtStarted = -100f;
        private float markerStarted = -100f;
        private float markerScale = 1f;
        private float markerAlpha = 1f;
        private float hitStopUntil = -1f;
        private float sweepAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("HitFeedback");
            DontDestroyOnLoad(go);
            go.AddComponent<HitFeedback>();
        }

        private void Awake()
        {
            settings = HitFeedbackSettings.Load();
            var poolObject = new GameObject("HitFxPool");
            poolObject.transform.SetParent(transform, false);
            pool = poolObject.AddComponent<HitFxPool>();
            pool.Configure(settings);

            hurtSource = gameObject.AddComponent<AudioSource>();
            hurtSource.playOnAwake = false;
            hurtSource.spatialBlend = 0f;
            RouteToEffects(hurtSource, settings);

            edgeTex = MakeEdgeTexture();
            MarshStrikes.Landed += OnLanded;
            DragonflyCatcher.AnyCaught += OnPreyCaught;
            NymphStrike.AnyPreyCaught += OnPreyCaught;
            MantisNymphController.AnyPreyCaught += OnPreyCaught;
            LeafFood.AnyEaten += OnFed;
            NectarFlower.AnySipped += OnFed;
        }

        private void OnDestroy()
        {
            MarshStrikes.Landed -= OnLanded;
            DragonflyCatcher.AnyCaught -= OnPreyCaught;
            NymphStrike.AnyPreyCaught -= OnPreyCaught;
            MantisNymphController.AnyPreyCaught -= OnPreyCaught;
            LeafFood.AnyEaten -= OnFed;
            NectarFlower.AnySipped -= OnFed;
            Unregister();
            EndHitStop();
            if (edgeTex != null) Destroy(edgeTex);
        }

        private void Update()
        {
            Listen();
            if (hitStopUntil >= 0f && Time.unscaledTime >= hitStopUntil) EndHitStop();
            if (Time.unscaledTime >= sweepAt)
            {
                sweepAt = Time.unscaledTime + 10f;
                pool.ForgetDestroyed();
            }
        }

        // ---------- Where the bite is decided ----------

        private void OnLanded(ICombatBug attacker, ICombatBug defender, BugStrikeResult result)
        {
            Transform a = attacker?.Bug?.Body;
            Transform v = defender?.Bug?.Body;
            if (a == null || v == null) return;

            HitKind kind = attacker.IsDashing ? HitKind.Dash : HitKind.Bite;
            Vector3 direction = v.position - a.position;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : a.forward;
            Vector3 contact = v.position - direction * ContactOffset;

            Play(kind, contact, direction, a, v);
            Broadcast(kind, contact, direction, a, v);
        }

        private void Broadcast(HitKind kind, Vector3 contact, Vector3 direction, Transform attacker, Transform victim)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening || !manager.IsServer || manager.CustomMessagingManager == null) return;

            recipients.Clear();
            IReadOnlyList<ulong> connected = manager.ConnectedClientsIds;
            for (int i = 0; i < connected.Count; i++)
            {
                if (connected[i] != manager.LocalClientId) recipients.Add(connected[i]);
            }
            if (recipients.Count == 0) return;

            using var writer = new FastBufferWriter(MessageBytes, Allocator.Temp);
            writer.WriteValueSafe((byte)kind);
            writer.WriteValueSafe(contact);
            writer.WriteValueSafe(direction);
            writer.WriteValueSafe(IdOf(attacker));
            writer.WriteValueSafe(IdOf(victim));
            manager.CustomMessagingManager.SendNamedMessage(MessageName, recipients, writer, NetworkDelivery.Reliable);
        }

        private static ulong IdOf(Transform body) =>
            body.TryGetComponent(out NetworkObject networkObject) && networkObject.IsSpawned ? networkObject.NetworkObjectId : NoObject;

        // ---------- Clients ----------

        /// <summary>Follows the NetworkManager: a fresh messaging manager comes with every session a client joins.</summary>
        private void Listen()
        {
            NetworkManager manager = NetworkManager.Singleton;
            CustomMessagingManager current = manager != null && manager.IsListening && !manager.IsServer
                ? manager.CustomMessagingManager
                : null;
            if (current == registeredWith) return;
            Unregister();
            if (current == null) return;
            current.RegisterNamedMessageHandler(MessageName, OnMessage);
            registeredWith = current;
        }

        private void Unregister()
        {
            if (registeredWith == null) return;
            registeredWith.UnregisterNamedMessageHandler(MessageName);
            registeredWith = null;
        }

        private void OnMessage(ulong senderId, FastBufferReader reader)
        {
            if (senderId != NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out byte kind);
            reader.ReadValueSafe(out Vector3 contact);
            reader.ReadValueSafe(out Vector3 direction);
            reader.ReadValueSafe(out ulong attackerId);
            reader.ReadValueSafe(out ulong victimId);
            if (kind > (byte)HitKind.Dash) return;
            Play((HitKind)kind, contact, direction, Resolve(attackerId), Resolve(victimId));
        }

        private static Transform Resolve(ulong id)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (id == NoObject || manager == null || manager.SpawnManager == null) return null;
            return manager.SpawnManager.SpawnedObjects.TryGetValue(id, out NetworkObject found) && found != null ? found.transform : null;
        }

        // ---------- Every machine ----------

        private void Play(HitKind kind, Vector3 contact, Vector3 direction, Transform attacker, Transform victim)
        {
            bool dash = kind == HitKind.Dash;
            if (dash) Knockback(victim, direction);

            bool attackerLocal = IsLocalPlayer(attacker);
            bool victimLocal = IsLocalPlayer(victim);
            if (!attackerLocal && !victimLocal && !InRange(contact)) return;

            float intensity = settings.Intensity;
            if (intensity > 0f)
            {
                pool.Burst(kind, contact, direction, intensity);
                if (dash && settings.StreakLength > 0f) pool.Streak(contact - direction * settings.StreakLength, contact);
                pool.FlashWhite(victim);
            }

            AudioClip clip = dash ? Pick(settings.DashClip, HitSounds.Slash) : Pick(settings.BiteClip, HitSounds.Crunch);
            pool.Play(clip, contact, dash ? settings.DashVolume : settings.BiteVolume,
                dash ? settings.DashPitchJitter : settings.BitePitchJitter);

            if (attackerLocal)
            {
                HitStop(dash ? settings.DashHitStop : settings.BiteHitStop);
                Shake(dash ? settings.DashShake : settings.BiteShake);
                markerStarted = Time.unscaledTime;
                markerScale = dash ? settings.DashHitmarkerScale : 1f;
                markerAlpha = 1f;
            }
            if (victimLocal) Hurt();
        }

        /// <summary>
        /// The local player caught live prey: the shared catch burst, plus a crunch and a hit-stop. A catch made by an
        /// intercept dash (read from the catcher, so the event must fire before the dash ends) holds longer, crunches
        /// louder and kicks the camera.
        /// </summary>
        private void OnPreyCaught(Transform catcher, Vector3 where)
        {
            if (!IsEatenHere(catcher)) return;
            CatchEffect(catcher, where);
            bool intercept = catcher.TryGetComponent(out DragonflyController flyer) && flyer.IsIntercepting;
            pool.Play(Pick(settings.BiteClip, HitSounds.Crunch), where,
                intercept ? settings.InterceptCrunchVolume : settings.CatchCrunchVolume, settings.BitePitchJitter);
            HitStop(intercept ? settings.InterceptHitStop : settings.CatchHitStop);
            if (intercept) Shake(settings.InterceptShake);
        }

        /// <summary>The local player ate a leaf or sipped nectar: the same burst, with nothing struck.</summary>
        private void OnFed(Transform eater, Vector3 where)
        {
            if (IsEatenHere(eater)) CatchEffect(eater, where);
        }

        // A networked adult only counts on its owner's machine; a juvenile is local-only and always this player's.
        private static bool IsEatenHere(Transform eater) =>
            eater != null && !(eater.TryGetComponent(out NetworkObject networkObject) && networkObject.IsSpawned && !networkObject.IsOwner);

        /// <summary>Small flecks, a soft pop and a faint hitmarker: a gentle version of a bite, for the eater only.</summary>
        private void CatchEffect(Transform catcher, Vector3 where)
        {
            float intensity = settings.Intensity * settings.CatchIntensity;
            Vector3 direction = where - catcher.position;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : catcher.forward;
            if (intensity > 0f) pool.CatchBurst(where, direction, intensity);
            pool.Play(Pick(settings.CatchClip, HitSounds.Pop), where, settings.CatchVolume, settings.CatchPitchJitter);
            if (intensity > 0f && settings.CatchHitmarkerScale > 0f)
            {
                markerStarted = Time.unscaledTime;
                markerScale = settings.CatchHitmarkerScale;
                markerAlpha = Mathf.Clamp01(settings.CatchIntensity);
            }
        }

        private bool InRange(Vector3 contact)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            float range = settings.EffectRange;
            return (cam.transform.position - contact).sqrMagnitude <= range * range;
        }

        /// <summary>The settings' own group if set, otherwise the game mixer's Effects bus (the effects volume slider).</summary>
        public static void RouteToEffects(AudioSource source, HitFeedbackSettings tuning)
        {
            if (tuning.SfxGroup != null) source.outputAudioMixerGroup = tuning.SfxGroup;
            else GameAudio.Route(source, AudioBus.Effects);
        }

        private static AudioClip Pick(AudioClip chosen, AudioClip fallback) => chosen != null ? chosen : fallback;

        /// <summary>The bug this machine's player flies: their networked adult in a session, the offline adult otherwise.</summary>
        private static bool IsLocalPlayer(Transform body)
        {
            if (body == null) return false;
            if (body.TryGetComponent(out PlayerCombat player)) return player.IsSpawned && player.IsOwner;
            return body.TryGetComponent(out LocalPlayerBug _) && !NetSession.IsActive;
        }

        /// <summary>Only the machine that moves the victim pushes it: its owner for a player, the host for an NPC.</summary>
        private void Knockback(Transform victim, Vector3 direction)
        {
            float speed = settings.DashKnockback;
            if (victim == null || speed <= 0f) return;
            Vector3 push = direction * speed;
            if (victim.TryGetComponent(out NpcBug npc))
            {
                if (NetSession.HasWorldAuthority) npc.Knock(push);
                return;
            }
            if (!victim.TryGetComponent(out Rigidbody body) || body.isKinematic || !NetSession.IsLocallyOwned(victim)) return;
            body.linearVelocity += push;
        }

        /// <summary>
        /// A brief freeze for the attacker or catcher. Offline the whole game pauses; in a session, host or client, only
        /// this player's camera holds and the clock is left alone: the host's runs everyone's world, and a client's own
        /// body would fall behind it.
        /// </summary>
        private void HitStop(float seconds)
        {
            seconds = HitStopRules.Seconds(seconds);
            if (seconds <= 0f) return;
            switch (HitStopRules.ModeFor(NetSession.IsActive, Time.timeScale, hitStopUntil >= 0f, settings.HitStopTimeScale))
            {
                case HitStopRules.Mode.Camera:
                    HoldCamera(seconds);
                    break;
                case HitStopRules.Mode.Clock:
                    Time.timeScale = settings.HitStopTimeScale;
                    hitStopUntil = Mathf.Max(hitStopUntil, Time.unscaledTime + seconds);
                    break;
            }
        }

        /// <summary>Holds whichever camera is showing: the adult's chase camera, or the juvenile's.</summary>
        private void HoldCamera(float seconds)
        {
            ChaseCamera cam = Chase();
            if (cam != null)
            {
                cam.Hold(seconds);
                return;
            }
            if (topDown == null || !topDown.isActiveAndEnabled) topDown = FindAnyObjectByType<TopDownCamera>();
            if (topDown != null && topDown.isActiveAndEnabled) topDown.Hold(seconds);
        }

        private void EndHitStop()
        {
            if (hitStopUntil < 0f) return;
            hitStopUntil = -1f;
            if (Mathf.Approximately(Time.timeScale, settings.HitStopTimeScale)) Time.timeScale = 1f;
        }

        private void Shake(float amplitude)
        {
            ChaseCamera cam = Chase();
            if (cam != null) cam.Punch(amplitude * settings.Intensity);
        }

        private ChaseCamera Chase()
        {
            if (chase == null || !chase.isActiveAndEnabled) chase = FindAnyObjectByType<ChaseCamera>();
            // Switched off while a juvenile is played: a kick would wait and go off at the molt.
            return chase != null && chase.isActiveAndEnabled ? chase : null;
        }

        private void Hurt()
        {
            hurtStarted = Time.unscaledTime;
            AudioClip clip = Pick(settings.HurtClip, HitSounds.Hurt);
            if (settings.HurtVolume > 0f) hurtSource.PlayOneShot(clip, settings.HurtVolume);
        }

        // ---------- Attacker's hitmarker and the victim's red edge ----------

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            DrawHitmarker();
            DrawHurtEdge();
        }

        /// <summary>Four short diagonal ticks around the screen centre (where the bite aims), fading out.</summary>
        private void DrawHitmarker()
        {
            float seconds = Mathf.Max(0.05f, settings.HitmarkerSeconds);
            float t = (Time.unscaledTime - markerStarted) / seconds;
            if (t < 0f || t >= 1f || settings.HitmarkerSize <= 0f) return;
            float alpha = settings.HitmarkerColor.a * markerAlpha * (1f - t * t);
            if (alpha <= 0.004f) return;

            float px = Screen.height / 1080f;
            // A small pop outward as it fades.
            float scale = markerScale * px * (1f + 0.15f * t);
            float length = settings.HitmarkerSize * scale;
            float gap = settings.HitmarkerGap * scale;
            float thickness = Mathf.Max(1f, settings.HitmarkerThickness * px);
            var centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            Color previousColor = GUI.color;
            Matrix4x4 previousMatrix = GUI.matrix;
            Color tint = settings.HitmarkerColor;
            GUI.color = new Color(tint.r, tint.g, tint.b, alpha);
            for (int i = 0; i < 4; i++)
            {
                GUI.matrix = previousMatrix;
                GUIUtility.RotateAroundPivot(45f + 90f * i, centre);
                GUI.DrawTexture(new Rect(centre.x + gap, centre.y - thickness * 0.5f, length, thickness), Texture2D.whiteTexture);
            }
            GUI.matrix = previousMatrix;
            GUI.color = previousColor;
        }

        private void DrawHurtEdge()
        {
            if (edgeTex == null) return;
            float seconds = Mathf.Max(0.05f, settings.HurtEdgeSeconds);
            float t = (Time.unscaledTime - hurtStarted) / seconds;
            if (t < 0f || t >= 1f) return;
            // Fast in, eased out: a pulse, not a wash.
            const float attack = 0.15f;
            float envelope = t < attack ? t / attack : 1f - Mathf.SmoothStep(0f, 1f, (t - attack) / (1f - attack));
            float alpha = settings.HurtEdgeAlpha * Mathf.Clamp01(settings.Intensity) * envelope;
            if (alpha <= 0.004f) return;

            Color previous = GUI.color;
            Color tint = settings.HurtEdgeColor;
            GUI.color = new Color(tint.r, tint.g, tint.b, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), edgeTex, ScaleMode.StretchToFill);
            GUI.color = previous;
        }

        /// <summary>White at the screen's rim, clear in the middle: tinted and faded at draw time.</summary>
        private static Texture2D MakeEdgeTexture()
        {
            var tex = new Texture2D(EdgeTextureSize, EdgeTextureSize, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[EdgeTextureSize * EdgeTextureSize];
            for (int y = 0; y < EdgeTextureSize; y++)
            {
                for (int x = 0; x < EdgeTextureSize; x++)
                {
                    float u = (x + 0.5f) / EdgeTextureSize * 2f - 1f;
                    float v = (y + 0.5f) / EdgeTextureSize * 2f - 1f;
                    float radius = Mathf.Sqrt(u * u + v * v);
                    float edge = Mathf.Clamp01(Mathf.InverseLerp(0.55f, 1.25f, radius));
                    edge = edge * edge * (3f - 2f * edge);
                    pixels[y * EdgeTextureSize + x] = new Color32(255, 255, 255, (byte)(edge * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
