using System;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// A tender leaf in the moth larva's grass. Crawling over it eats it: EP and growth like a tadpole, and the
    /// first leaf of a life is the "larva fed" milestone. It grows back after a while.
    /// </summary>
    public class LeafFood : MonoBehaviour
    {
        [SerializeField] private MothLarvaController larva;
        [SerializeField] private MothLife life;
        [SerializeField] private int evolutionPoints = 2;
        [Tooltip("Leaves to a full molt bar.")]
        [SerializeField] private float leavesToMolt = 6f;
        [SerializeField] private float radius = 0.9f;
        [SerializeField] private float regrowSeconds = 25f;
        [SerializeField] private GameObject visual;

        private float regrowAt;

        /// <summary>A larva ate a leaf: the larva and where the leaf was. Hit feedback plays the eater's catch effect.</summary>
        public static event Action<Transform, Vector3> AnyEaten;

        /// <summary>Wires a leaf grown at runtime, such as in a generated marsh.</summary>
        public void Configure(MothLarvaController larvaBody, MothLife mothLife, GameObject leafVisual)
        {
            larva = larvaBody;
            life = mothLife;
            visual = leafVisual;
        }

        private void Update()
        {
            bool grown = Time.time >= regrowAt;
            if (visual != null && visual.activeSelf != grown) visual.SetActive(grown);
            if (!grown || larva == null || !larva.isActiveAndEnabled || GameSession.GameplayPaused) return;
            Vector3 offset = larva.transform.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > radius * radius) return;

            RunState run = RunState.Instance;
            if (run == null || run.IsDead) return;
            regrowAt = Time.time + regrowSeconds;
            run.AddCatch(evolutionPoints, run.GrowthToMolt / Mathf.Max(1f, leavesToMolt));
            run.RaiseFeedback(ThreatBeat.FlyCatch);
            AnyEaten?.Invoke(larva.transform, transform.position);
            if (life != null) life.FeedLarva();
        }
    }
}
