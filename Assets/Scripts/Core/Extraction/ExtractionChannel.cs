using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The hold-to-extract timer. Stay inside an allowed zone for <see cref="Seconds"/>; leaving, dying, or taking damage
    /// starts it over. <see cref="Tick"/> returns true exactly once, on the frame the channel completes. Plain C#.
    /// </summary>
    public sealed class ExtractionChannel
    {
        private float elapsed;

        public ExtractionChannel(float seconds = ExtractionZoneRules.ChannelSeconds)
        {
            Seconds = seconds > 0.01f ? seconds : ExtractionZoneRules.ChannelSeconds;
        }

        public float Seconds { get; }
        public float Progress => Mathf.Clamp01(elapsed / Seconds);
        public float SecondsLeft => Mathf.Max(0f, Seconds - elapsed);
        public bool IsChanneling => elapsed > 0f && !IsComplete;
        public bool IsComplete { get; private set; }

        /// <summary>Times the channel was broken by damage, for the HUD's "interrupted" flash.</summary>
        public int Interruptions { get; private set; }

        /// <summary>
        /// Advances while <paramref name="inside"/> and <paramref name="canChannel"/> (alive, not paused); otherwise
        /// starts over. Returns true on the one frame it completes.
        /// </summary>
        public bool Tick(float deltaTime, bool inside, bool canChannel)
        {
            if (IsComplete) return false;
            if (!inside || !canChannel)
            {
                elapsed = 0f;
                return false;
            }
            if (deltaTime > 0f) elapsed += deltaTime;
            if (elapsed < Seconds) return false;
            elapsed = Seconds;
            IsComplete = true;
            return true;
        }

        /// <summary>A hit while channeling throws the progress away.</summary>
        public void NotifyDamaged()
        {
            if (IsComplete || elapsed <= 0f) return;
            elapsed = 0f;
            Interruptions++;
        }

        /// <summary>Ready for another extraction (a new life).</summary>
        public void Reset()
        {
            elapsed = 0f;
            IsComplete = false;
        }
    }
}
