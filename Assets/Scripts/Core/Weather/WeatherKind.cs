namespace DragonflyHunter.Core
{
    /// <summary>
    /// The four kinds of weather, ordered as a ladder of intensity. The schedule only ever steps one rung at a time, so
    /// the sky never jumps from calm straight into a storm.
    /// </summary>
    public enum WeatherKind
    {
        Calm = 0,
        Breezy = 1,
        LightRain = 2,
        RainGusts = 3,
    }
}
