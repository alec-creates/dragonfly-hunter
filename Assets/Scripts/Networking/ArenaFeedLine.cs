namespace DragonflyHunter.Networking
{
    /// <summary>One kill feed line ("Player 1 got Player 2") and when this machine heard it, in unscaled seconds.</summary>
    public readonly struct ArenaFeedLine
    {
        public readonly string Text;
        public readonly float Time;

        public ArenaFeedLine(string text, float time)
        {
            Text = text;
            Time = time;
        }
    }
}
