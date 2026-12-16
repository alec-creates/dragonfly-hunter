using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The dust clouds one moth has released, where the world is decided (offline, or on the host). Each frame it ticks
    /// them and dusts every other bug inside one: players and NPCs alike, but not the moth, its family, or a bug the
    /// match's referee says it may not touch (the Arena's shields and eliminations). A mantis inside a cloud drops its grab.
    /// Plain C#, no allocation per frame.
    /// </summary>
    public sealed class DustField
    {
        private readonly List<DustCloud> clouds = new List<DustCloud>(2);

        public bool HasClouds => clouds.Count > 0;

        public void Release(Vector3 centre, ICombatBug caster, SpeciesCombatProfile profile)
        {
            clouds.Add(new DustCloud(centre, profile.DustRadius, profile.DustLifetime, MarshStrikes.IdOf(caster.Bug.Body),
                caster.Bug.LineageId));
        }

        public void Clear() => clouds.Clear();

        public void Tick(float deltaTime, ICombatBug caster, SpeciesCombatProfile profile)
        {
            for (int i = clouds.Count - 1; i >= 0; i--)
            {
                clouds[i].Tick(deltaTime);
                if (!clouds[i].IsActive) clouds.RemoveAt(i);
            }
            if (clouds.Count == 0) return;

            var bugs = MarshBugs.All;
            for (int b = bugs.Count - 1; b >= 0; b--)
            {
                IMarshBug other = bugs[b];
                if (other == null || other.Body == null || !other.IsHuntable || ReferenceEquals(other, caster.Bug)) continue;
                if (!Inside(other)) continue;
                IDustable dustable = other as IDustable ?? other.Body.GetComponent<IDustable>();
                if (dustable == null) continue;
                if (MarshStrikes.Referee != null)
                {
                    ICombatBug combat = other as ICombatBug ?? other.Body.GetComponent<ICombatBug>();
                    if (combat == null || !MarshStrikes.Referee.MayStrike(caster, combat, out _)) continue;
                }
                dustable.Dust(profile.DustLinger);
                // A Dust Burst on a mantis makes it let go of whatever it holds.
                if (other is NetworkMantis mantis && mantis.Grabber != null) mantis.Grabber.BreakByDust();
            }
        }

        private bool Inside(IMarshBug bug)
        {
            Vector3 position = bug.Body.position;
            int id = MarshStrikes.IdOf(bug.Body);
            for (int i = 0; i < clouds.Count; i++)
                if (clouds[i].Contains(position) && clouds[i].Affects(id, bug.LineageId)) return true;
            return false;
        }
    }
}
