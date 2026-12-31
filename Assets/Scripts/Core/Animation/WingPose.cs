namespace DragonflyHunter.Core
{
    /// <summary>What an animator asks of a bug's wings this frame, on top of the beat its prefab is tuned to.</summary>
    public struct WingPose
    {
        public float FrequencyScale;
        /// <summary>0 holds the wings still.</summary>
        public float AmplitudeScale;
        /// <summary>Degrees the wings are held up, both sides alike; negative droops them.</summary>
        public float Raise;
        /// <summary>Degrees the wings are swept back.</summary>
        public float Sweep;

        public static WingPose Flying => new WingPose { FrequencyScale = 1f, AmplitudeScale = 1f };

        public static WingPose Lerp(in WingPose a, in WingPose b, float t) => new WingPose
        {
            FrequencyScale = UnityEngine.Mathf.Lerp(a.FrequencyScale, b.FrequencyScale, t),
            AmplitudeScale = UnityEngine.Mathf.Lerp(a.AmplitudeScale, b.AmplitudeScale, t),
            Raise = UnityEngine.Mathf.Lerp(a.Raise, b.Raise, t),
            Sweep = UnityEngine.Mathf.Lerp(a.Sweep, b.Sweep, t),
        };
    }
}
