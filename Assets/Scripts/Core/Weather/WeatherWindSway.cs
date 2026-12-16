using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Publishes the wind to every shader as globals, for reeds and plants to sway with. <c>_DH_WindSway</c> is 0 to 1;
    /// <c>_DH_WindParams</c> is (direction x, direction z, wind speed, phase). The phase advances faster in stronger wind,
    /// so a shader that uses <c>sin(phase)</c> speeds up smoothly instead of jumping when the wind changes.
    /// <c>_DH_Rain</c> is the rain strength, for wet looks. Plain C#: the weather driver owns one and calls it every frame.
    /// </summary>
    public sealed class WeatherWindSway
    {
        public const float CalmRate = 0.6f;
        public const float WindyRate = 2.4f;
        // Wrapping keeps float precision in long sessions; 2 pi times 100 so sin(phase) does not jump at the wrap.
        public const float PhaseWrap = Mathf.PI * 200f;

        public static readonly int SwayId = Shader.PropertyToID("_DH_WindSway");
        public static readonly int ParamsId = Shader.PropertyToID("_DH_WindParams");
        public static readonly int RainId = Shader.PropertyToID("_DH_Rain");

        private float phase;

        public float Phase => phase;

        /// <summary>The phase after <paramref name="deltaTime"/> seconds of wind at <paramref name="sway"/> (0 to 1).</summary>
        public static float AdvancePhase(float phase, float sway, float deltaTime)
        {
            float rate = CalmRate + (WindyRate - CalmRate) * Mathf.Clamp01(sway);
            float next = phase + rate * Mathf.Max(0f, deltaTime);
            return next >= PhaseWrap ? next - PhaseWrap : next;
        }

        public void Push(in WeatherState state, float deltaTime)
        {
            phase = AdvancePhase(phase, state.WindSway, deltaTime);
            Shader.SetGlobalFloat(SwayId, Mathf.Clamp01(state.WindSway));
            Shader.SetGlobalVector(ParamsId, new Vector4(state.WindDirection.x, state.WindDirection.y, state.WindSpeed, phase));
            Shader.SetGlobalFloat(RainId, state.Rain);
        }

        /// <summary>Still air and dry, for when the weather stops (another scene), so plants do not keep swaying.</summary>
        public void Clear()
        {
            Shader.SetGlobalFloat(SwayId, 0f);
            Shader.SetGlobalVector(ParamsId, new Vector4(0f, 1f, 0f, phase));
            Shader.SetGlobalFloat(RainId, 0f);
        }
    }
}
