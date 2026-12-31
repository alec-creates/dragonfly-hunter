using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The sound of a strike closing on nothing: a short dry swish, made in code so it needs no asset. It has none of the
    /// low end or crack of a catch, so the two are told apart by ear. Heard only by the player who missed.
    /// </summary>
    public class WhiffCue : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private const float Seconds = 0.16f;
        private const float Volume = 0.35f;
        private const int NoiseSeed = 577;

        private AudioSource source;
        private AudioClip clip;

        /// <summary>Makes the cue on a child of <paramref name="body"/>, away from the body's own sound source.</summary>
        public static WhiffCue Create(Transform body)
        {
            var go = new GameObject("WhiffCue");
            go.transform.SetParent(body, false);
            return go.AddComponent<WhiffCue>();
        }

        public void Play() => source.PlayOneShot(clip, Volume);

        private void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            GameAudio.Route(source, AudioBus.Effects);
            clip = MakeSwish();
        }

        private void OnDestroy()
        {
            if (clip != null) Destroy(clip);
        }

        /// <summary>Noise with its lows taken out, swelling and falling away as the pitch of the air drops.</summary>
        private static AudioClip MakeSwish()
        {
            var rng = new System.Random(NoiseSeed);
            int length = Mathf.RoundToInt(SampleRate * Seconds);
            var data = new float[length];
            float smooth = 0f;
            float low = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                smooth += Mathf.Lerp(0.5f, 0.15f, t) * (noise - smooth);
                low += 0.05f * (smooth - low);
                float swell = Mathf.Sin(Mathf.Sqrt(t) * Mathf.PI);
                data[i] = (smooth - low) * swell * swell;
            }
            AudioClip made = AudioClip.Create("WhiffSwish", length, 1, SampleRate, false);
            made.SetData(data, 0);
            return made;
        }
    }
}
