using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The small things a waiting mantis does at odd moments: it cocks its head, and flicks one antenna or the other. It
    /// has its own dice, so looks never disturb the random numbers the game plays by.
    /// </summary>
    public sealed class MantisFidget
    {
        private const float TiltDegrees = 14f;
        private const float TiltDegreesPerSecond = 50f;
        private const float FlickSeconds = 0.22f;
        private const float FlickDegrees = -22f;

        private readonly System.Random dice;
        private float tiltTarget;
        private float untilTilt;
        private float untilFlick;
        private float flickAge = float.PositiveInfinity;
        private int flicked;

        public MantisFidget(int seed)
        {
            dice = new System.Random(seed);
            untilTilt = Between(2f, 7f);
            untilFlick = Between(0.5f, 4f);
        }

        /// <summary>Degrees the head is cocked to a side.</summary>
        public float HeadTilt { get; private set; }

        public void Tick(float deltaTime)
        {
            untilTilt -= deltaTime;
            if (untilTilt <= 0f)
            {
                bool wasTilted = tiltTarget != 0f;
                tiltTarget = wasTilted ? 0f : Between(0.5f, 1f) * (dice.Next(2) == 0 ? -TiltDegrees : TiltDegrees);
                untilTilt = wasTilted ? Between(4f, 10f) : Between(0.6f, 1.6f);
            }
            HeadTilt = Mathf.MoveTowards(HeadTilt, tiltTarget, TiltDegreesPerSecond * deltaTime);

            flickAge += deltaTime;
            untilFlick -= deltaTime;
            if (untilFlick > 0f) return;
            untilFlick = Between(1.2f, 5f);
            flickAge = 0f;
            flicked = dice.Next(2);
        }

        /// <summary>Degrees antenna <paramref name="index"/> is thrown up right now.</summary>
        public float Flick(int index) =>
            index == flicked && flickAge < FlickSeconds ? FlickDegrees * Mathf.Sin(flickAge / FlickSeconds * Mathf.PI) : 0f;

        private float Between(float from, float to) => Mathf.Lerp(from, to, (float)dice.NextDouble());
    }
}
