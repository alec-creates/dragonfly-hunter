namespace DragonflyHunter.Core
{
    /// <summary>
    /// How the local microphone opens in a marsh. Push-to-talk is the playtest default;
    /// open mic is the saved alternative <c>ProximityVoice</c> already understands.
    /// </summary>
    public enum VoiceMode
    {
        PushToTalk = 0,
        OpenMic = 1,
    }
}
