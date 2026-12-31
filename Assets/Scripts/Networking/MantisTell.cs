using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Shows and sounds what a player mantis is about to do, on every machine: the rear-up and rasp of a wind-up, the snap
    /// of the forelegs, the rush of a pounce, and the low body of a stalk, which makes no sound at all. It only reads what
    /// is already replicated (the grab's phase, the stalk flag and the pounce cooldown) and only moves the model, so it decides
    /// nothing. <see cref="NetworkMantis"/> adds it once the species look is on, since that makes the foreleg sockets.
    /// </summary>
    [RequireComponent(typeof(NetworkMantis))]
    public sealed class MantisTell : MonoBehaviour
    {
        private const float RaspVolume = 0.6f;
        private const float SnapVolume = 0.5f;
        private const float LeapVolume = 0.55f;
        private const float LowPerSecond = 6f;

        private NetworkMantis mantis;
        private Transform model;
        private Transform forelegL;
        private Transform forelegR;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private Quaternion restForelegL;
        private Quaternion restForelegR;
        private AudioSource source;
        private MantisGrabPhase phase = MantisGrabPhase.Ready;
        private float windUp;
        private float sinceStrike = float.PositiveInfinity;
        private float low;
        private bool pouncing;
        private bool started;

        /// <summary>Lets the animator move the forelegs a little while no tell plays.</summary>
        public MantisIdleBlend Idle { get; } = new MantisIdleBlend();

        public static MantisTell Ensure(GameObject body) =>
            body.TryGetComponent(out MantisTell tell) ? tell : body.AddComponent<MantisTell>();

        private void Awake()
        {
            mantis = GetComponent<NetworkMantis>();
            model = transform.Find("Model");
            if (model != null)
            {
                restPosition = model.localPosition;
                restRotation = model.localRotation;
                forelegL = model.Find("ForelegL");
                forelegR = model.Find("ForelegR");
                if (forelegL != null) restForelegL = forelegL.localRotation;
                if (forelegR != null) restForelegR = forelegR.localRotation;
            }

            var go = new GameObject("MantisTell");
            go.transform.SetParent(transform, false);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = MantisTellPose.AudibleRange;
            GameAudio.Route(source, AudioBus.Creatures);
        }

        private void LateUpdate()
        {
            MantisGrabber grabber = mantis.Grabber;
            if (grabber == null || !grabber.IsSpawned) return;
            if (!started) Begin(grabber.Phase);
            float dt = Time.deltaTime;
            Follow(grabber.Phase, dt);
            Idle.Tick(phase, sinceStrike, dt);

            bool leaping = mantis.Controller.IsPouncing;
            if (leaping && !pouncing) Play(MantisSounds.Leap, LeapVolume);
            pouncing = leaping;

            low = Mathf.MoveTowards(low, mantis.IsLow && !leaping ? 1f : 0f, LowPerSecond * dt);
            Apply(MantisTellPose.At(phase, windUp, sinceStrike, low));
        }

        /// <summary>What the mantis was already doing when this machine first saw it is a pose to hold, not news to play.</summary>
        private void Begin(MantisGrabPhase now)
        {
            started = true;
            phase = now;
            // How long it has been winding up is unknown: show it fully reared.
            if (IsWinding(now)) windUp = float.PositiveInfinity;
            pouncing = mantis.Controller.IsPouncing;
            low = mantis.IsLow && !pouncing ? 1f : 0f;
        }

        private void Follow(MantisGrabPhase now, float dt)
        {
            windUp += dt;
            sinceStrike += dt;
            if (now == phase) return;
            bool wasWinding = IsWinding(phase);
            bool winding = IsWinding(now);
            phase = now;
            if (winding && !wasWinding)
            {
                windUp = 0f;
                Play(MantisSounds.Rasp, RaspVolume);
            }
            else if (wasWinding && !winding && mantis.IsHuntable)
            {
                // Out of play the wind-up was cancelled, not struck.
                sinceStrike = 0f;
                Play(MantisSounds.Snap, SnapVolume);
            }
        }

        private static bool IsWinding(MantisGrabPhase phase) =>
            phase == MantisGrabPhase.WindUp || phase == MantisGrabPhase.Resolving;

        private void Play(AudioClip clip, float volume)
        {
            if (mantis.IsHuntable) source.PlayOneShot(clip, volume);
        }

        private void Apply(in MantisTellPose pose)
        {
            if (model == null) return;
            model.localPosition = restPosition + Vector3.up * pose.Drop;
            model.localRotation = Quaternion.Euler(pose.BodyPitch, 0f, 0f) * restRotation;
            Quaternion swing = Idle.Rotation * Quaternion.Euler(pose.ForelegPitch, 0f, 0f);
            if (forelegL != null) forelegL.localRotation = swing * restForelegL;
            if (forelegR != null) forelegR.localRotation = swing * restForelegR;
        }
    }
}
