using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Sits on a bug's "Model" and dresses it in its style B meshes (<see cref="CreatureSkin"/>) as it wakes, before the
    /// worn parts look for their sockets. Changes looks only: transforms, colliders, networking and animation stay.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class CreatureMeshSkin : MonoBehaviour
    {
        [SerializeField] private CreatureKind kind = CreatureKind.Dragonfly;

        public CreatureKind Kind => kind;

        public void Configure(CreatureKind creature) => kind = creature;

        private void Awake() => CreatureSkin.Apply(transform, kind);
    }
}
