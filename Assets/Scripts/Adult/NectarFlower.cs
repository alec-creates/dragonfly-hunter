using System;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// A bloom an adult moth sips from by hovering in it. A sip is one <see cref="MothRules.NectarPerFlower"/>;
    /// the bloom then closes and refills after a while. A rare bloom pollinates once per life for its milestone
    /// (which also gives nectar). A moth wearing a mouth that cannot feed on nectar (Hunter Jaws)
    /// gets nothing here. Only the moth this machine flies can drink here; other players drink on theirs.
    /// </summary>
    public class NectarFlower : MonoBehaviour
    {
        [SerializeField] private MothLife life;
        [SerializeField] private bool rareBloom;
        [SerializeField] private float radius = 1.3f;
        [Tooltip("Seconds of hovering inside the bloom to take a sip.")]
        [SerializeField] private float sipSeconds = 0.6f;
        [SerializeField] private float refillSeconds = 20f;
        [Tooltip("The petals, shown open while the bloom has nectar.")]
        [SerializeField] private GameObject petals;

        private float sipTimer;

        /// <summary>The local moth took a sip: the moth and the bloom. Hit feedback plays the eater's catch effect.</summary>
        public static event Action<Transform, Vector3> AnySipped;
        private float refillAt;

        public bool HasNectar => Time.time >= refillAt;

        /// <summary>Wires a bloom grown at runtime, such as in a generated marsh.</summary>
        public void Configure(MothLife mothLife, GameObject petalsObject, bool rare)
        {
            life = mothLife;
            petals = petalsObject;
            rareBloom = rare;
        }
        public bool IsRare => rareBloom;

        private void Update()
        {
            bool open = HasNectar;
            if (petals != null && petals.activeSelf != open) petals.SetActive(open);
            Transform moth = life != null ? life.LocalMoth : null;
            PartBuild build = GameSession.Exists ? GameSession.Instance.LocalBuild : null;
            // Hunter Jaws (and any mouth with No Nectar Feeding) cannot drink here, the rare bloom included.
            if (!open || moth == null || GameSession.GameplayPaused || !PartsEvolutionRules.CanDrinkNectar(build))
            {
                sipTimer = 0f;
                return;
            }

            // Long Proboscis: sip from farther off, hovering out of reach of whatever waits on the bloom.
            float hover = build != null ? build.AbilityStrength(PartAbility.HoverFeeding) : 0f;
            float reach = radius * (1f + PartsEvolutionRules.HoverFeedingReach * hover);
            if ((moth.position - transform.position).sqrMagnitude > reach * reach)
            {
                sipTimer = 0f;
                return;
            }

            sipTimer += Time.deltaTime;
            if (sipTimer < sipSeconds) return;
            sipTimer = 0f;
            refillAt = Time.time + refillSeconds;
            AnySipped?.Invoke(moth, transform.position);
            if (rareBloom && !life.Tracker.HasRareBloom) life.DiscoverRareBloom();
            else life.AddNectar(MothRules.NectarPerFlower);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = rareBloom ? Color.magenta : Color.yellow;
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
