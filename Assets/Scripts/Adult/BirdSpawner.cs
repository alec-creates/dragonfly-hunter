using System.Collections.Generic;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Sends birds into the marsh now and then instead of keeping them overhead: every so often (see
    /// <see cref="BirdPacing"/>) a bird flies in from past the edge, circles over a flying player, warns, dives and
    /// leaves. It also keeps each player's cooldown after an attack, so the next bird looks for someone else.
    /// Dragonfly players come first. With none flying, a player moth draws birds too, at
    /// <see cref="BirdPacing.MothOnlyVisitRate"/> of the normal rate, so a marsh of moths is not bird-free.
    /// Offline the birds are local. In a network session only the host sends them, as networked objects every player
    /// sees; clients show the host's birds. Switching between the two clears the sky.
    /// The light sets the pressure (<see cref="NightThreatRules"/>): the day loops by default, and from Dusk birds come
    /// more often, more of them at once, and rest less between players, easing off again as the light returns. Under the
    /// optional one-way clock Night holds, and the birds with it.
    /// </summary>
    public class BirdSpawner : MonoBehaviour
    {
        private struct Cooldown
        {
            public Transform Player;
            public float SecondsLeft;
        }

        [SerializeField] private BirdPredator birdPrefab;
        [SerializeField] private BirdPacing pacing;
        [Tooltip("Half the marsh's size on X and Z. Birds circle inside it and come and go from past its edge.")]
        [SerializeField] private Vector2 arenaHalfSize = new Vector2(38f, 108f);

        private readonly List<BirdPredator> birds = new List<BirdPredator>();
        private readonly List<Cooldown> cooldowns = new List<Cooldown>();
        private MarshDayCycle dayCycle;
        private WorldRole role;
        private float nextVisit;
        private bool started;

        public BirdPacing Pacing => pacing;
        public Vector2 ArenaHalfSize => arenaHalfSize;

        /// <summary>How hard birds hunt right now: 0 by day, up to <see cref="NightThreatRules.DuskEndLevel"/> in the
        /// looping day's night. Only the optional one-way clock's deep Night reaches 1.</summary>
        public float ThreatLevel => dayCycle != null ? dayCycle.ThreatLevel : 0f;

        private void Start()
        {
            role = NetSession.Role;
            dayCycle = FindAnyObjectByType<MarshDayCycle>();
            nextVisit = pacing != null ? pacing.PickFirstVisitDelay() : 0f;
            started = true;
        }

        private void Update()
        {
            if (!started) return;
            WorldRole current = NetSession.Role;
            if (current != role)
            {
                role = current;
                ClearSky();
            }
            if (role == WorldRole.Remote || birdPrefab == null || pacing == null) return;
            // A network session never pauses: one player's menu must not freeze the marsh for the other.
            if (GameSession.GameplayPaused && !NetSession.IsActive) return;

            float dt = Time.deltaTime;
            TickCooldowns(dt);
            for (int i = birds.Count - 1; i >= 0; i--)
            {
                if (birds[i] == null) birds.RemoveAt(i);
            }
            float level = ThreatLevel;
            if (birds.Count >= pacing.MaxActiveBirds + NightThreatRules.ExtraBirds(level)) return;

            // Counting the wait down faster (rather than picking shorter waits) makes Dusk bite the moment it begins.
            nextVisit -= dt / NightThreatRules.VisitIntervalScale(level);
            if (nextVisit > 0f) return;
            if (TryPickTarget(out DragonflyController target))
            {
                SendBird(target.transform, target, null);
                nextVisit = pacing.PickVisitInterval();
                return;
            }
            if (!AnyDragonflyFlying() && TryPickMoth(out IMarshBug moth))
            {
                // Moths alone draw birds less often: a due visit goes ahead only at the moth-only rate.
                if (Random.value < NightThreatRules.MothOnlyVisitRate(pacing.MothOnlyVisitRate, level)) SendBird(moth.Body, null, moth);
                nextVisit = pacing.PickVisitInterval();
                return;
            }
            // Nobody is flying yet (everyone is a nymph, or resting after an attack): look again soon.
            nextVisit = 5f;
        }

        /// <summary>True while a bird dove at this player recently, so birds leave them alone.</summary>
        public bool IsCoolingDown(DragonflyController player) => player != null && IsCoolingDown(player.transform);

        /// <summary>True while a bird dove at this bug's body recently (a player dragonfly or moth).</summary>
        public bool IsCoolingDown(Transform player)
        {
            for (int i = 0; i < cooldowns.Count; i++)
            {
                if (cooldowns[i].Player == player) return true;
            }
            return false;
        }

        /// <summary>A bird dove at this player: every bird leaves them alone for the cooldown.</summary>
        public void NoteAttack(Transform player)
        {
            if (player == null || pacing == null) return;
            float seconds = pacing.PlayerCooldownAfterAttack * NightThreatRules.CooldownScale(ThreatLevel);
            for (int i = 0; i < cooldowns.Count; i++)
            {
                if (cooldowns[i].Player != player) continue;
                cooldowns[i] = new Cooldown { Player = player, SecondsLeft = seconds };
                return;
            }
            cooldowns.Add(new Cooldown { Player = player, SecondsLeft = seconds });
        }

        /// <summary>A bird has flown off past the edge: take it out of the marsh.</summary>
        public void Release(BirdPredator bird)
        {
            birds.Remove(bird);
            NetSession.Remove(bird.gameObject);
        }

        /// <summary>A point past the marsh edge nearest to <paramref name="from"/>, at travel height.</summary>
        public Vector3 OffstagePoint(Vector3 from)
        {
            float margin = pacing != null ? pacing.OffstageDistance : 30f;
            float height = pacing != null ? pacing.TravelHeight : 32f;
            float toSide = arenaHalfSize.x - Mathf.Abs(from.x);
            float toEnd = arenaHalfSize.y - Mathf.Abs(from.z);
            Vector3 point = from;
            if (toSide < toEnd) point.x = Mathf.Sign(from.x == 0f ? 1f : from.x) * (arenaHalfSize.x + margin);
            else point.z = Mathf.Sign(from.z == 0f ? 1f : from.z) * (arenaHalfSize.y + margin);
            point.y = height;
            return point;
        }

        /// <summary>Keeps a circle centre inside the marsh so a bird never circles over the banks.</summary>
        public Vector3 ClampToArena(Vector3 point)
        {
            point.x = Mathf.Clamp(point.x, -arenaHalfSize.x + 6f, arenaHalfSize.x - 6f);
            point.z = Mathf.Clamp(point.z, -arenaHalfSize.y + 6f, arenaHalfSize.y - 6f);
            point.y = 0f;
            return point;
        }

        /// <summary>A flying player no bird is resting from, chosen at random so visits spread between players.</summary>
        public bool TryPickTarget(out DragonflyController target)
        {
            target = null;
            int seen = 0;
            IReadOnlyList<IMarshBug> all = MarshBugs.All;
            for (int i = 0; i < all.Count; i++)
            {
                IMarshBug bug = all[i];
                if (bug == null || !bug.IsPlayerControlled || !bug.IsHuntable || bug.Body == null) continue;
                if (!bug.Body.TryGetComponent(out DragonflyController dragonfly) || !dragonfly.isActiveAndEnabled) continue;
                if (IsCoolingDown(dragonfly)) continue;
                seen++;
                // Reservoir pick: each candidate ends up chosen with equal chance, with no list to fill.
                if (Random.Range(0, seen) == 0) target = dragonfly;
            }
            return target != null;
        }

        /// <summary>True when any player is in play as a flying dragonfly, resting after an attack or not.</summary>
        private static bool AnyDragonflyFlying()
        {
            IReadOnlyList<IMarshBug> all = MarshBugs.All;
            for (int i = 0; i < all.Count; i++)
            {
                IMarshBug bug = all[i];
                if (bug == null || !bug.IsPlayerControlled || !bug.IsHuntable || bug.Body == null) continue;
                if (bug.Body.TryGetComponent(out DragonflyController dragonfly) && dragonfly.isActiveAndEnabled) return true;
            }
            return false;
        }

        /// <summary>A player moth in play that no bird is resting from, chosen at random.</summary>
        private bool TryPickMoth(out IMarshBug target)
        {
            target = null;
            int seen = 0;
            IReadOnlyList<IMarshBug> all = MarshBugs.All;
            for (int i = 0; i < all.Count; i++)
            {
                IMarshBug bug = all[i];
                if (bug == null || bug.Species != SpeciesId.Moth || !bug.IsPlayerControlled || !bug.IsHuntable || bug.Body == null) continue;
                if (IsCoolingDown(bug.Body)) continue;
                seen++;
                if (Random.Range(0, seen) == 0) target = bug;
            }
            return target != null;
        }

        private void SendBird(Transform over, DragonflyController dragonfly, IMarshBug moth)
        {
            Vector3 centre = ClampToArena(over.position);
            Vector3 entry = OffstagePoint(centre);
            Transform parent = role == WorldRole.Offline ? transform : null;
            BirdPredator bird = Instantiate(birdPrefab, entry, Quaternion.identity, parent);
            if (moth != null) bird.BeginVisit(this, moth, centre);
            else bird.BeginVisit(this, dragonfly, centre);
            birds.Add(bird);
            NetSession.SpawnIfAuthority(bird.gameObject);
        }

        private void TickCooldowns(float dt)
        {
            for (int i = cooldowns.Count - 1; i >= 0; i--)
            {
                Cooldown c = cooldowns[i];
                c.SecondsLeft -= dt;
                if (c.SecondsLeft <= 0f || c.Player == null) cooldowns.RemoveAt(i);
                else cooldowns[i] = c;
            }
        }

        private void ClearSky()
        {
            for (int i = 0; i < birds.Count; i++)
            {
                if (birds[i] != null) NetSession.Remove(birds[i].gameObject);
            }
            birds.Clear();
            cooldowns.Clear();
            nextVisit = pacing != null ? pacing.PickFirstVisitDelay() : 0f;
        }
    }
}
