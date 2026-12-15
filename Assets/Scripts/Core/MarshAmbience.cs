using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The marsh's layered ambient sound (wind, water, daytime insects, the dusk chorus of crickets and frogs): each
    /// looping layer fades between its day and dusk volume with <see cref="MarshDayCycle.Dusk"/>. Under the water
    /// (the nymph's camera is below the marsh floor) everything is muffled and quieter. Every layer plays through
    /// the mixer's Ambience group, so the Ambience volume slider covers it.
    /// </summary>
    public class MarshAmbience : MonoBehaviour
    {
        [Serializable]
        public class Layer
        {
            public AudioSource source;
            [Range(0f, 1f)] public float dayVolume = 0.5f;
            [Range(0f, 1f)] public float duskVolume = 0.5f;
            [Tooltip("Gentle low pass above water, in Hz: takes the hiss off noisy layers. 22000 leaves the layer as recorded.")]
            public float cutoff = 22000f;
            [NonSerialized] public AudioLowPassFilter muffle;
        }

        [SerializeField] private MarshDayCycle cycle;
        [SerializeField] private Layer[] layers = new Layer[0];
        [Tooltip("The listener counts as under water below this height.")]
        [SerializeField] private float underwaterBelow = -2f;
        [SerializeField] private float underwaterCutoff = 650f;
        [SerializeField, Range(0f, 1f)] private float underwaterVolume = 0.55f;
        [Tooltip("Seconds to fade in and out of the muffled sound.")]
        [SerializeField] private float muffleSeconds = 0.6f;

        private float underwater;
        private Transform listener;

        public void Configure(MarshDayCycle dayCycle, Layer[] soundLayers)
        {
            cycle = dayCycle;
            layers = soundLayers;
        }

        private void Awake()
        {
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i].source == null) continue;
                layers[i].muffle = layers[i].source.GetComponent<AudioLowPassFilter>();
                GameAudio.Route(layers[i].source, AudioBus.Ambience);
            }
        }

        private void Update()
        {
            if (listener == null)
            {
                AudioListener found = FindAnyObjectByType<AudioListener>();
                if (found != null) listener = found.transform;
            }
            bool below = listener != null && listener.position.y < underwaterBelow;
            float step = muffleSeconds > 0f ? Time.unscaledDeltaTime / muffleSeconds : 1f;
            underwater = Mathf.MoveTowards(underwater, below ? 1f : 0f, step);

            float dusk = cycle != null ? cycle.Dusk : 0f;
            float gain = Mathf.Lerp(1f, underwaterVolume, underwater);
            for (int i = 0; i < layers.Length; i++)
            {
                Layer layer = layers[i];
                if (layer.source == null) continue;
                layer.source.volume = Mathf.Lerp(layer.dayVolume, layer.duskVolume, dusk) * gain;
                if (layer.muffle != null)
                    layer.muffle.cutoffFrequency = Mathf.Lerp(Mathf.Clamp(layer.cutoff, 10f, 22000f), Mathf.Min(underwaterCutoff, layer.cutoff), underwater);
            }
        }
    }
}
