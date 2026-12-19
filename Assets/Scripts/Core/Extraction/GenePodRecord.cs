using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>One Gene Pod lying in the marsh: a dropped sample anyone with room can pick up.</summary>
    public readonly struct GenePodRecord
    {
        public readonly int Id;
        public readonly GeneSample Sample;
        public readonly Vector3 Position;

        public GenePodRecord(int id, GeneSample sample, Vector3 position)
        {
            Id = id;
            Sample = sample;
            Position = position;
        }
    }
}
