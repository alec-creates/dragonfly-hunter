using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The single-player dragonfly as a marsh bug, so NPCs sense it the same way they sense a networked player.
    /// It is listed in <see cref="MarshBugs"/> only while it is switched on, so a nymph (the adult body off) or
    /// a session (the networked bug stands in) takes it out of the list. Huntable only while the run is alive,
    /// unpaused, and no session is running.
    /// </summary>
    [RequireComponent(typeof(DragonflyController))]
    public class LocalPlayerBug : MonoBehaviour, IMarshBug
    {
        private DragonflyController controller;

        public Transform Body => transform;
        public SpeciesId Species => GameSession.Exists ? GameSession.Instance.Lineage.SpeciesId : SpeciesId.Dragonfly;
        public bool IsPlayerControlled => true;
        public bool IsHuntable =>
            isActiveAndEnabled && !NetSession.IsActive && !GameSession.GameplayPaused &&
            RunState.Instance != null && !RunState.Instance.IsDead;
        public Vector3 Velocity => controller != null ? controller.Velocity : Vector3.zero;
        public bool StunsPredators => RunState.Instance != null && RunState.Instance.PredatorsStunned;

        private void Awake() => controller = GetComponent<DragonflyController>();

        private void OnEnable() => MarshBugs.Register(this);

        private void OnDisable() => MarshBugs.Unregister(this);
    }
}
