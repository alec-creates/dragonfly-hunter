using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The rest of an NPC mantis's tell, on every machine: the forelegs cock and it rasps as it rears up, then they snap.
    /// The rear-up itself is the body's own tilt, set where the world is decided (<see cref="NpcAiDriver"/>) and carried by
    /// its synced transform, so this reads the tilt back (<see cref="MantisTellPose.IsRearedUp"/>) and nothing more has to be
    /// sent. It decides nothing.
    /// </summary>
    public sealed class NpcMantisTell : MonoBehaviour
    {
        private const float RaspVolume = 0.6f;
        private const float SnapVolume = 0.5f;

        private Transform forelegL;
        private Transform forelegR;
        private Quaternion restForelegL;
        private Quaternion restForelegR;
        private readonly MantisIdleBlend idle = new MantisIdleBlend();
        private AudioSource source;
        private bool ready;
        private bool reared;
        private float windUp;
        private float sinceStrike = float.PositiveInfinity;

        public static NpcMantisTell Ensure(GameObject body) =>
            body.TryGetComponent(out NpcMantisTell tell) ? tell : body.AddComponent<NpcMantisTell>();

        private void Awake()
        {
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
            if (!ready) FindForelegs();
            float dt = Time.deltaTime;
            windUp += dt;
            sinceStrike += dt;

            bool now = MantisTellPose.IsRearedUp(transform.forward);
            if (now && !reared)
            {
                windUp = 0f;
                source.PlayOneShot(MantisSounds.Rasp, RaspVolume);
            }
            else if (!now && reared)
            {
                sinceStrike = 0f;
                source.PlayOneShot(MantisSounds.Snap, SnapVolume);
            }
            reared = now;

            MantisGrabPhase phase = reared ? MantisGrabPhase.WindUp : MantisGrabPhase.Ready;
            idle.Tick(phase, sinceStrike, dt);
            Quaternion swing = idle.Rotation * Quaternion.Euler(MantisTellPose.At(phase, windUp, sinceStrike, 0f).ForelegPitch, 0f, 0f);
            if (forelegL != null) forelegL.localRotation = swing * restForelegL;
            if (forelegR != null) forelegR.localRotation = swing * restForelegR;
        }

        // The species look makes the forelegs in NpcBug.Start, so they are there by the first LateUpdate.
        private void FindForelegs()
        {
            ready = true;
            Transform model = transform.Find("Model");
            if (model == null) return;
            forelegL = model.Find("ForelegL");
            forelegR = model.Find("ForelegR");
            if (forelegL != null) restForelegL = forelegL.localRotation;
            if (forelegR != null) restForelegR = forelegR.localRotation;
            MantisAnimator.Ensure(gameObject, idle);
        }
    }
}
