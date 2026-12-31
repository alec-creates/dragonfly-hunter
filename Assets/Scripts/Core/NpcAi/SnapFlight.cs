using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Fast erratic flight that can still be read: everything about the course (where it heads, which side it leans to,
    /// whether it runs from a hunter) changes only on the <see cref="JukeRhythm"/> beat, all at once. Between snaps the
    /// velocity is constant, so a dash released just after one meets the prey where it was predicted to be.
    /// </summary>
    public sealed class SnapFlight
    {
        private const int CourseTries = 4;

        private readonly float speed;
        private readonly float sideSpeed;
        private readonly INpcRandom random;
        private float clock;
        private bool started;

        public SnapFlight(float speed, float sideSpeed, INpcRandom random)
        {
            this.speed = speed;
            this.sideSpeed = sideSpeed;
            this.random = random;
        }

        public Vector3 Velocity { get; private set; }

        /// <summary>Advances the beat and returns the velocity to fly at. The hunter is only looked at on a snap.</summary>
        public Vector3 Tick(float deltaTime, Vector3 position, Vector3 centre, Vector3 halfSize, bool hunted, Vector3 hunter)
        {
            int side = JukeRhythm.SideAt(clock);
            clock += deltaTime;
            int next = JukeRhythm.SideAt(clock);
            if (started && next == side) return Velocity;
            started = true;
            Velocity = Snap(position, centre, halfSize, next, hunted, hunter);
            return Velocity;
        }

        private Vector3 Snap(Vector3 from, Vector3 centre, Vector3 halfSize, int side, bool hunted, Vector3 hunter)
        {
            float height = centre.y + Mathf.Lerp(-halfSize.y, halfSize.y, random.NextUnitFloat());
            if (hunted)
            {
                Vector3 away = Course(from, from + (from - hunter), height, side);
                if (EndsInside(from, away, centre, halfSize)) return away;
            }
            for (int i = 0; i < CourseTries; i++)
            {
                var aim = new Vector3(
                    centre.x + Mathf.Lerp(-halfSize.x, halfSize.x, random.NextUnitFloat()), 0f,
                    centre.z + Mathf.Lerp(-halfSize.z, halfSize.z, random.NextUnitFloat()));
                Vector3 course = Course(from, aim, height, side);
                if (EndsInside(from, course, centre, halfSize)) return course;
            }
            return Course(from, centre, height, side);
        }

        // The climb is spread over the whole hold, so it arrives at the new height just as the next snap comes.
        private Vector3 Course(Vector3 from, Vector3 aim, float height, int side)
        {
            var forward = new Vector3(aim.x - from.x, 0f, aim.z - from.z);
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            var lateral = new Vector3(forward.z, 0f, -forward.x);
            Vector3 velocity = forward * speed + lateral * (side * sideSpeed);
            velocity.y = (height - from.y) / JukeRhythm.HoldSeconds;
            return velocity;
        }

        private static bool EndsInside(Vector3 from, Vector3 velocity, Vector3 centre, Vector3 halfSize)
        {
            Vector3 off = from + velocity * JukeRhythm.HoldSeconds - centre;
            return Mathf.Abs(off.x) <= halfSize.x && Mathf.Abs(off.z) <= halfSize.z;
        }
    }
}
