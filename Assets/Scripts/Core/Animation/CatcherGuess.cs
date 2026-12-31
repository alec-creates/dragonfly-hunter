using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Which dragonfly took the prey that just vanished, on a machine that was not told. Offer it every one that could have
    /// and it keeps at most one: the one whose legs were closest, measured against how far that one could have reached, so a
    /// dash that shows late still beats a bystander. Looks only.
    /// </summary>
    public struct CatcherGuess
    {
        /// <summary>How far ahead of the body the legs catch.</summary>
        private const float BasketAhead = 0.7f;
        // Other machines see a dragonfly and the fly it takes a little apart, more so at speed.
        private const float Reach = 2.5f;
        private const float SecondsOfLag = 0.08f;

        private readonly Vector3 prey;
        private bool found;
        private float bestShare;

        public CatcherGuess(Vector3 prey)
        {
            this.prey = prey;
            found = false;
            bestShare = 0f;
        }

        /// <summary>True when this one is in reach and a better guess than every one offered before it.</summary>
        public bool Offer(Vector3 position, Vector3 forward, float speed)
        {
            float distance = (prey - (position + forward * BasketAhead)).magnitude;
            float share = distance / (Reach + speed * SecondsOfLag);
            if (share > 1f || (found && share >= bestShare)) return false;
            found = true;
            bestShare = share;
            return true;
        }
    }
}
