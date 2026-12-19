using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The Gene Pods lying in one marsh. Where the world is decided (the host, or a single-player game) it hands out ids
    /// with <see cref="Add"/> and settles who gets a pod with <see cref="TryTake"/>, which succeeds once per pod, so two
    /// players grabbing the same pod never both get it. Other machines mirror it with <see cref="Put"/> and
    /// <see cref="Remove"/>. Plain C#.
    /// </summary>
    public sealed class GenePodLedger
    {
        private readonly List<GenePodRecord> pods = new List<GenePodRecord>();
        private int nextId = 1;

        public int Count => pods.Count;
        public IReadOnlyList<GenePodRecord> Pods => pods;

        /// <summary>Authority: a new pod with a fresh id. Returns the id, or 0 for an invalid sample.</summary>
        public int Add(GeneSample sample, Vector3 position)
        {
            if (!sample.IsValid) return 0;
            int id = nextId++;
            pods.Add(new GenePodRecord(id, sample, position));
            return id;
        }

        /// <summary>Mirror: records a pod the authority announced. Ignores repeats and invalid ids.</summary>
        public bool Put(int id, GeneSample sample, Vector3 position)
        {
            if (id <= 0 || !sample.IsValid || IndexOf(id) >= 0) return false;
            pods.Add(new GenePodRecord(id, sample, position));
            if (id >= nextId) nextId = id + 1;
            return true;
        }

        /// <summary>Authority: removes the pod and hands its record over. False if it is already gone.</summary>
        public bool TryTake(int id, out GenePodRecord record)
        {
            int index = IndexOf(id);
            if (index < 0)
            {
                record = default;
                return false;
            }
            record = pods[index];
            pods.RemoveAt(index);
            return true;
        }

        public bool Remove(int id) => TryTake(id, out _);

        public bool Contains(int id) => IndexOf(id) >= 0;

        /// <summary>The nearest pod within <paramref name="radius"/> of <paramref name="from"/>, if any.</summary>
        public bool TryFindNearest(Vector3 from, float radius, out GenePodRecord record)
        {
            record = default;
            float best = radius * radius;
            bool found = false;
            for (int i = 0; i < pods.Count; i++)
            {
                float sqr = (pods[i].Position - from).sqrMagnitude;
                if (sqr > best) continue;
                best = sqr;
                record = pods[i];
                found = true;
            }
            return found;
        }

        public void Clear() => pods.Clear();

        private int IndexOf(int id)
        {
            for (int i = 0; i < pods.Count; i++)
                if (pods[i].Id == id) return i;
            return -1;
        }
    }
}
