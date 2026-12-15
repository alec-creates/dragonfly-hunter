using System;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// The nymph's attack. Real dragonfly nymphs shoot out a hinged lower jaw (the labium)
    /// to grab prey in a few milliseconds. Here: press strike, the jaw extends, and any prey
    /// inside a small sphere in front of the head is caught.
    /// </summary>
    public class NymphStrike : MonoBehaviour
    {
        [SerializeField] private float reach = 1.1f;
        [SerializeField] private float catchRadius = 0.6f;
        [SerializeField] private float strikeDuration = 0.12f;
        [SerializeField] private float cooldown = 0.35f;

        [Tooltip("Optional visual that stretches forward during a strike.")]
        [SerializeField] private Transform jawVisual;
        [SerializeField] private float jawExtendedLength = 1.2f;

        private readonly Collider[] hits = new Collider[16];

        /// <summary>Any nymph caught prey: the nymph and where the prey was. Hit feedback plays the eater's catch effect.</summary>
        public static event Action<Transform, Vector3> AnyPreyCaught;
        private NymphController nymph;
        private float strikeTimeLeft;
        private float cooldownLeft;
        private Vector3 jawRestScale;

        private float Reach => reach * Traits.Get(Stat.NymphStrikeReach);
        private float CatchRadius => catchRadius * Traits.Get(Stat.NymphStrikeReach);
        private Vector3 CatchCenter => transform.position + transform.forward * Reach;

        private void Awake()
        {
            nymph = GetComponent<NymphController>();
            if (jawVisual != null) jawRestScale = jawVisual.localScale;
        }

        private void Update()
        {
            strikeTimeLeft = Mathf.Max(0f, strikeTimeLeft - Time.deltaTime);
            cooldownLeft = Mathf.Max(0f, cooldownLeft - Time.deltaTime);

            if (GameSession.GameplayPaused)
            {
                UpdateJawVisual();
                return;
            }

            if (cooldownLeft <= 0f && NymphInput.StrikePressed)
            {
                strikeTimeLeft = strikeDuration;
                cooldownLeft = cooldown * Traits.Get(Stat.NymphStrikeCooldown);
                if (RunState.Instance != null) RunState.Instance.RaiseFeedback(ThreatBeat.JawStrike);
                TryCatch();
            }

            UpdateJawVisual();
        }

        private void TryCatch()
        {
            int count = Physics.OverlapSphereNonAlloc(CatchCenter, CatchRadius, hits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Prey prey = hits[i].GetComponentInParent<Prey>();
                if (prey != null)
                {
                    bool ambush = nymph != null && nymph.InAmbushWindow && Traits.HasHook(MutationHook.ReedAmbush);
                    if (RunState.Instance != null) RunState.Instance.RaiseFeedback(ThreatBeat.PreyCatch);
                    AnyPreyCaught?.Invoke(transform, hits[i].transform.position);
                    prey.GetCaught();
                    if (ambush && RunState.Instance != null && !RunState.Instance.IsDead)
                    {
                        RunState.Instance.AddEvolutionPoints(EvolutionCatalog.ReedAmbushBonusEp);
                        nymph.ResetDashCooldown();
                        RunState.Instance.RaiseFeedback(ThreatBeat.ReedAmbush);
                    }
                    return; // one catch per strike
                }
            }
        }

        private void UpdateJawVisual()
        {
            if (jawVisual == null) return;
            float t = strikeTimeLeft > 0f ? 1f : 0f;
            Vector3 scale = jawRestScale;
            scale.z = Mathf.Lerp(jawRestScale.z, jawExtendedLength, t);
            jawVisual.localScale = scale;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(CatchCenter, CatchRadius);
        }
    }
}
