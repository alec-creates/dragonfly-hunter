using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The local player's moth life: one <see cref="MothLifeTracker"/> from the larva's first bite to the eggs.
    /// The larva, the flowers, the host plant and the escape watcher all report here; the moth HUD reads it.
    /// A fresh tracker starts with every new juvenile life in the live marsh, so a death or a hatch starts clean.
    /// Laying eggs hands the tracker's <see cref="LifeCompletion"/> to <see cref="GameSession.CompleteGeneration"/>,
    /// so the account banks the moth's milestones and eggs. Only gameplay glue: the rules stay in the tracker.
    /// </summary>
    public class MothLife : MonoBehaviour
    {
        [SerializeField] private LiveMarsh liveMarsh;
        [Tooltip("EP for each sip of nectar.")]
        [SerializeField] private int nectarEvolutionPoints = 3;

        /// <summary>The current life's tracker. Replaced, never reset, when a new life starts.</summary>
        public MothLifeTracker Tracker { get; private set; } = new MothLifeTracker();

        /// <summary>A short line for the HUD when a milestone lands, with the unscaled time it landed.</summary>
        public string LastNews { get; private set; } = "";
        public float LastNewsTime { get; private set; } = -100f;

        /// <summary>Raised when a milestone or nectar changes the tracker.</summary>
        public event Action Changed;

        /// <summary>The adult moth this machine flies right now (offline or its own networked moth), or null.</summary>
        public Transform LocalMoth { get; private set; }

        /// <summary>Called by a moth's flight controller as it takes or gives up the local player's controls.</summary>
        public void SetLocalMoth(Transform moth, bool active)
        {
            if (active) LocalMoth = moth;
            else if (LocalMoth == moth) LocalMoth = null;
        }

        /// <summary>True while the local player is living a moth life in its adult stage.</summary>
        public bool IsAdultMoth => liveMarsh != null && liveMarsh.CurrentSpecies == SpeciesId.Moth && liveMarsh.IsAdult;

        private void OnEnable()
        {
            if (liveMarsh != null) liveMarsh.StageStarted += OnStageStarted;
        }

        private void OnDisable()
        {
            if (liveMarsh != null) liveMarsh.StageStarted -= OnStageStarted;
        }

        private void OnStageStarted(LifeStageId stage)
        {
            if (stage == LifeStageId.Adult) return;
            Tracker = new MothLifeTracker();
            LastNews = "";
            Changed?.Invoke();
        }

        public void FeedLarva()
        {
            if (Tracker.TryFeedLarva()) News("Milestone: the larva has fed");
        }

        public void AddNectar(float amount)
        {
            float before = Tracker.NectarCollected;
            Tracker.AddNectar(amount);
            if (Tracker.NectarCollected <= before) return;
            if (RunState.Instance != null) RunState.Instance.AddEvolutionPoints(nectarEvolutionPoints);
            News(Tracker.ForageProgress >= 1f ? "Nectar full: find the host plant to lay eggs" : "Nectar " + Tracker.NectarCollected + "/" + MothRules.NectarToFinish);
        }

        public void DiscoverRareBloom()
        {
            if (!Tracker.TryDiscoverRareBloom()) return;
            if (RunState.Instance != null) RunState.Instance.AddEvolutionPoints(nectarEvolutionPoints * 3);
            News("Milestone: rare bloom pollinated");
        }

        public void EvadePredator()
        {
            if (Tracker.TryEvadePredator()) News("Milestone: escaped a predator");
            else Changed?.Invoke();
        }

        public void ReachHostPlant()
        {
            if (Tracker.TryReachHostPlant()) News("Milestone: found the host plant");
        }

        /// <summary>At the host plant with full nectar: lay the eggs and finish the generation.</summary>
        public bool TryLayEggs()
        {
            if (!GameSession.Exists || GameSession.Instance.GenerationComplete || !Tracker.TryLayEggs()) return false;
            GameSession.Instance.CompleteGeneration(Tracker.ToLifeCompletion(null));
            News("Eggs laid");
            return true;
        }

        private void News(string line)
        {
            LastNews = line;
            LastNewsTime = Time.unscaledTime;
            Changed?.Invoke();
        }
    }
}
