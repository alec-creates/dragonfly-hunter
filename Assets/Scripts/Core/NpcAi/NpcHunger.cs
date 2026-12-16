using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Runtime hunger for one NPC; a MonoBehaviour owns it and feeds <see cref="Value"/> to the brain.
    /// Scale: 0 full, 1 starving. <c>DragonflyHunger.Normalized</c> runs the other way (1 is full),
    /// so convert with <c>Hunger = 1 - Normalized</c>.
    /// </summary>
    public sealed class NpcHunger
    {
        private readonly float hungerPerSecond;

        public NpcHunger(float hungerPerSecond, float startHunger = 0f)
        {
            if (float.IsNaN(hungerPerSecond) || float.IsInfinity(hungerPerSecond) || hungerPerSecond < 0f)
                throw new ArgumentOutOfRangeException(nameof(hungerPerSecond), "Hunger rate must be a finite value of at least 0.");
            this.hungerPerSecond = hungerPerSecond;
            Value = NpcAiMath.Clamp01(startHunger);
        }

        public float Value { get; private set; }

        public void Tick(float dt)
        {
            if (float.IsNaN(dt) || dt <= 0f) return;
            Value = NpcAiMath.Clamp01(Value + hungerPerSecond * dt);
        }

        public void Eat(float amount)
        {
            if (float.IsNaN(amount) || amount <= 0f) return;
            Value = NpcAiMath.Clamp01(Value - amount);
        }
    }
}
