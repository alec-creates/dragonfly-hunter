using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// A short, soft click for menu presses, made in code so it needs no asset. It plays through the mixer's UI
    /// group, which the effects volume setting drives. One hidden source is kept across scenes.
    /// </summary>
    public static class UiSound
    {
        private const int SampleRate = 44100;
        private const float Seconds = 0.045f;
        private const float Volume = 0.22f;

        private static AudioSource source;
        private static AudioClip click;

        public static void Click()
        {
            if (!Application.isPlaying) return;
            if (source == null)
            {
                var go = new GameObject("UiSound") { hideFlags = HideFlags.HideInHierarchy };
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.ignoreListenerPause = true;
                GameAudio.Route(source, AudioBus.UI);
            }
            if (click == null) click = MakeClick();
            source.PlayOneShot(click, Volume);
        }

        /// <summary>A quick pitch drop from 1.6 kHz to 900 Hz with a fast decay: a muted wooden tick.</summary>
        private static AudioClip MakeClick()
        {
            int length = Mathf.RoundToInt(SampleRate * Seconds);
            var data = new float[length];
            float phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float frequency = Mathf.Lerp(1600f, 900f, t);
                phase += frequency / SampleRate;
                float envelope = Mathf.Exp(-t * 7f) * Mathf.Clamp01(i / 60f);
                data[i] = Mathf.Sin(phase * 2f * Mathf.PI) * envelope;
            }
            AudioClip clip = AudioClip.Create("UiClick", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
