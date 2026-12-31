namespace DragonflyHunter.Core
{
    /// <summary>
    /// What a puppet makes of the stage codes its owner sends (<see cref="SharedLook"/>). A client's first code arrives about
    /// a round trip after its body, so the body stays unseen until then instead of showing the wrong size and colours. Never
    /// for longer than <see cref="MaxSeconds"/>: an owner that sends nothing, or takes its code back, must not be invisible.
    /// </summary>
    public sealed class SharedStageWait
    {
        public const float MaxSeconds = 0.5f;
        // The spawn frame can carry a loading stall from before the body existed; it must not use up the wait.
        private const float MaxStepSeconds = 0.1f;

        private float waited;

        /// <summary>True while the body should stay unseen. Once false it stays false.</summary>
        public bool IsWaiting { get; private set; } = true;

        /// <summary>The last stage the owner sent, or a young adult's.</summary>
        public GrowthStage Stage { get; private set; } = GrowthStage.YoungAdult;

        public void Hear(byte code)
        {
            if (code == SharedLook.NotSent) return;
            Stage = SharedLook.DecodeStage(code);
            IsWaiting = false;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime > 0f) waited += deltaTime < MaxStepSeconds ? deltaTime : MaxStepSeconds;
            if (waited >= MaxSeconds) IsWaiting = false;
        }

        /// <summary>Show the body now, whatever has arrived (the Arena, where everyone looks alike).</summary>
        public void Skip() => IsWaiting = false;
    }
}
