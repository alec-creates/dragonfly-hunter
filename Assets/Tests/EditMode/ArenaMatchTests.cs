using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class ArenaMatchTests
    {
        private const ulong Host = 0;
        private const ulong Guest = 1;
        private const ulong Third = 2;

        [Test]
        public void RoundOneStartsOnDefaultsAndTheLastBugStandingWinsIt()
        {
            ArenaMatch match = Started(3);
            var order = new List<string>();
            match.Eliminated += _ => order.Add("out");
            match.RoundEnded += _ => order.Add("round");

            Assert.AreEqual(ArenaPhase.Fighting, match.Phase);
            Assert.AreEqual(1, match.Round);
            Assert.AreEqual(3, match.AliveCount);
            Assert.AreEqual(90f, match.PhaseTimeRemaining);
            var ids = new List<string>();
            Assert.IsTrue(match.CopyBuildIds(Guest, ids));
            for (int i = 0; i < ids.Count; i++)
                Assert.AreEqual(PartCatalog.GetDefault(SpeciesId.Dragonfly, (PartSlot)i).Id, ids[i]);

            Assert.IsTrue(match.TryAuthorizeStrike(Host, Guest).Allowed);
            ArenaKillResult first = match.TryRecordKill(Host, Guest);
            Assert.IsTrue(first.Applied);
            Assert.IsTrue(first.KillCredited);
            Assert.AreEqual(1, first.AttackerKills);
            Assert.IsFalse(first.EndedRound);
            Assert.AreEqual(ArenaPhase.Fighting, match.Phase);

            ArenaKillResult second = match.TryRecordKill(Third, Host);
            Assert.IsTrue(second.EndedRound);
            Assert.AreEqual(ArenaPhase.RoundOver, match.Phase);
            Assert.AreEqual(4f, match.PhaseTimeRemaining);
            Assert.IsTrue(match.TryGetRoundResult(out ArenaRoundResult round));
            Assert.AreEqual(1, round.Round);
            Assert.IsTrue(round.HasWinner);
            Assert.AreEqual(Third, round.WinnerId);
            Assert.IsFalse(round.ByTimeout);
            Assert.IsFalse(round.EndedMatch);
            CollectionAssert.AreEqual(new[] { "out", "out", "round" }, order);

            Assert.IsTrue(match.TryGetPlayer(Third, out ArenaStanding third));
            Assert.AreEqual(1, third.RoundWins);
            Assert.AreEqual(1, third.Kills);
            Assert.IsFalse(third.LostLastRound);
            Assert.IsTrue(match.TryGetPlayer(Host, out ArenaStanding host));
            Assert.AreEqual(0, host.RoundWins);
            Assert.AreEqual(1, host.Deaths);
            Assert.IsTrue(host.LostLastRound);
        }

        [Test]
        public void AnEliminatedBugIsOutForTheRestOfTheRound()
        {
            ArenaMatch match = Started(3);
            Assert.IsTrue(match.TryRecordKill(Host, Guest).Applied);

            ArenaStrikeAuthorization atCorpse = match.TryAuthorizeStrike(Third, Guest);
            Assert.IsFalse(atCorpse.Allowed);
            Assert.AreEqual(ArenaDeny.Participation, atCorpse.Deny);
            Assert.AreEqual(StrikeOutcome.DefenderDead, atCorpse.Block);
            Assert.IsFalse(match.TryAuthorizeStrike(Guest, Third).Allowed);

            ArenaKillResult twice = match.TryRecordKill(Third, Guest);
            Assert.IsFalse(twice.Applied);
            Assert.AreEqual(ArenaDeny.Participation, twice.Deny);
            Assert.IsFalse(match.TryRecordEnvironmentDeath(Guest).Applied);

            // Waiting does not bring anyone back: there are no respawns in a round.
            match.Tick(30f);
            Assert.IsTrue(match.TryGetPlayer(Guest, out ArenaStanding guest));
            Assert.IsFalse(guest.IsAlive);
            Assert.AreEqual(2, match.AliveCount);
        }

        [Test]
        public void RoundStartShieldBlocksStrikesUntilItRunsOut()
        {
            ArenaMatch match = new ArenaMatch(Settings(protection: 2f), 1);
            Join(match, Host, Guest);
            Assert.IsTrue(match.TryStart());

            Assert.IsTrue(match.IsSpawnProtected(Guest));
            ArenaStrikeAuthorization shielded = match.TryAuthorizeStrike(Host, Guest);
            Assert.IsFalse(shielded.Allowed);
            Assert.AreEqual(ArenaDeny.Participation, shielded.Deny);
            Assert.IsFalse(match.TryRecordKill(Host, Guest).Applied);

            match.Tick(2.5f);
            Assert.IsFalse(match.IsSpawnProtected(Guest));
            Assert.IsTrue(match.TryAuthorizeStrike(Host, Guest).Allowed);
        }

        [Test]
        public void TimeoutGoesToTheHighestHealthAndAnExactTieIsADraw()
        {
            ArenaMatch match = Started(3);
            match.ReportHealth(Host, 0.4f);
            match.ReportHealth(Guest, 0.75f);
            match.ReportHealth(Third, 0.5f);
            match.Tick(89f);
            Assert.AreEqual(ArenaPhase.Fighting, match.Phase);
            match.Tick(2f);

            Assert.AreEqual(ArenaPhase.RoundOver, match.Phase);
            Assert.IsTrue(match.TryGetRoundResult(out ArenaRoundResult round));
            Assert.IsTrue(round.ByTimeout);
            Assert.AreEqual(Guest, round.WinnerId);

            ArenaMatch tie = Started(2);
            tie.ReportHealth(Host, 0.6f);
            tie.ReportHealth(Guest, 0.6f);
            tie.Tick(90f);
            Assert.IsTrue(tie.TryGetRoundResult(out ArenaRoundResult drawn));
            Assert.IsTrue(drawn.IsDraw);
            Assert.IsTrue(drawn.ByTimeout);
            Assert.IsTrue(tie.TryGetPlayer(Host, out ArenaStanding host));
            Assert.AreEqual(0, host.RoundWins);
            Assert.IsFalse(host.LostLastRound);

            ArenaMatch ruled = new ArenaMatch(Settings(rule: ArenaTimeoutRule.Draw), 1);
            Join(ruled, Host, Guest);
            ruled.TryStart();
            ruled.ReportHealth(Host, 1f);
            ruled.ReportHealth(Guest, 0.1f);
            ruled.Tick(90f);
            Assert.IsTrue(ruled.TryGetRoundResult(out ArenaRoundResult always));
            Assert.IsTrue(always.IsDraw);
        }

        [Test]
        public void ReportedHealthOnlyCountsForStandingBugs()
        {
            ArenaMatch match = Started(3);
            match.ReportHealth(Host, 2f);
            match.ReportHealth(Guest, float.NaN);
            Assert.IsTrue(match.TryRecordKill(Guest, Third).Applied);
            match.ReportHealth(Third, 1f);

            Assert.IsTrue(match.TryGetPlayer(Host, out ArenaStanding host));
            Assert.AreEqual(1f, host.HealthFraction);
            Assert.IsTrue(match.TryGetPlayer(Guest, out ArenaStanding guest));
            Assert.AreEqual(1f, guest.HealthFraction);
            Assert.IsTrue(match.TryGetPlayer(Third, out ArenaStanding third));
            Assert.AreEqual(0f, third.HealthFraction);
        }

        [Test]
        public void PickPhaseOffersSpecialPartsAndCatchUpForTheLosers()
        {
            ArenaMatch match = Started(3);
            int pickedForRound = 0;
            match.PickPhaseStarted += next => pickedForRound = next;
            WinRound(match, Host);
            match.Tick(4f);

            Assert.AreEqual(ArenaPhase.Picking, match.Phase);
            Assert.AreEqual(2, pickedForRound);
            Assert.AreEqual(15f, match.PhaseTimeRemaining);

            var offer = new List<string>();
            Assert.IsTrue(match.CopyOffer(Host, offer));
            Assert.AreEqual(3, offer.Count, "the round winner gets the normal offer");
            AssertGoodOffer(match, Host, offer);

            Assert.IsTrue(match.CopyOffer(Guest, offer));
            Assert.AreEqual(4, offer.Count, "a loser gets the catch-up offer");
            AssertGoodOffer(match, Guest, offer);
            Assert.IsTrue(match.CopyOffer(Third, offer));
            Assert.AreEqual(4, offer.Count);
        }

        [Test]
        public void PickingReplacesThePartInThatSlotAndTheBuildCarriesOver()
        {
            ArenaMatch match = Started(2);
            WinRound(match, Host);
            match.Tick(4f);
            ArenaPickResult picked = default;
            match.PartPicked += result => picked = result;

            var offer = new List<string>();
            match.CopyOffer(Host, offer);
            CatalogPart part = PartCatalog.Get(offer[0]);
            string replaced = PartCatalog.GetDefault(SpeciesId.Dragonfly, part.Slot).Id;

            ArenaPickResult wrong = match.TryPick(Host, "df_clear_wings");
            Assert.IsFalse(wrong.Applied);
            Assert.AreEqual(ArenaDeny.NotOffered, wrong.Deny);

            ArenaPickResult result = match.TryPick(Host, part.Id);
            Assert.IsTrue(result.Applied);
            Assert.AreEqual(part.Slot, result.Slot);
            Assert.AreEqual(part.Id, result.PartId);
            Assert.AreEqual(replaced, result.ReplacedPartId);
            Assert.IsFalse(result.AutoPicked);
            Assert.AreEqual(part.Id, picked.PartId);
            Assert.AreEqual(ArenaDeny.AlreadyPicked, match.TryPick(Host, offer[1]).Deny);
            Assert.AreEqual(ArenaPhase.Picking, match.Phase, "the round waits for everyone");

            var ids = new List<string>();
            match.CopyBuildIds(Host, ids);
            Assert.AreEqual(part.Id, ids[(int)part.Slot]);
            Assert.AreEqual(PartCatalog.SlotCount, ids.Count);

            match.CopyOffer(Guest, offer);
            match.TryPick(Guest, offer[0]);
            Assert.AreEqual(ArenaPhase.Fighting, match.Phase, "the last pick starts the round");
            Assert.AreEqual(2, match.Round);
            Assert.AreEqual(2, match.AliveCount);
            Assert.IsTrue(match.TryGetPlayer(Host, out ArenaStanding host));
            Assert.AreEqual(1f, host.HealthFraction);
            Assert.IsTrue(match.TryGetBuild(Host, out PartBuild build));
            Assert.AreEqual(part.Id, build.PartAt(part.Slot).Id);
            Assert.IsTrue(match.CopyOffer(Host, offer));
            Assert.AreEqual(0, offer.Count, "no offer outside the pick phase");
        }

        [Test]
        public void ThePickTimerAutoPicksForAnyoneWhoHasNotChosen()
        {
            ArenaMatch match = Started(2);
            WinRound(match, Guest);
            match.Tick(4f);
            var offer = new List<string>();
            match.CopyOffer(Guest, offer);
            match.TryPick(Guest, offer[0]);
            var hostOffer = new List<string>();
            match.CopyOffer(Host, hostOffer);
            var picks = new List<ArenaPickResult>();
            match.PartPicked += picks.Add;

            match.Tick(15f);

            Assert.AreEqual(ArenaPhase.Fighting, match.Phase);
            Assert.AreEqual(1, picks.Count);
            Assert.IsTrue(picks[0].AutoPicked);
            Assert.AreEqual(Host, picks[0].PlayerId);
            CollectionAssert.Contains(hostOffer, picks[0].PartId);
            var ids = new List<string>();
            match.CopyBuildIds(Host, ids);
            CollectionAssert.Contains(ids, picks[0].PartId);
        }

        [Test, Category("Smoke")]
        public void FirstToThreeRoundWinsTakesTheMatch()
        {
            ArenaMatch match = Started(2);
            var events = new List<string>();
            match.RoundEnded += r => events.Add("round" + r.Round);
            match.MatchEnded += _ => events.Add("end");

            ulong[] winners = { Host, Guest, Host, Host };
            for (int i = 0; i < winners.Length; i++)
            {
                Assert.AreEqual(i + 1, match.Round);
                WinRound(match, winners[i]);
                if (i == winners.Length - 1) break;
                Assert.AreEqual(ArenaPhase.RoundOver, match.Phase);
                match.Tick(4f);
                match.Tick(15f);
            }

            Assert.AreEqual(ArenaPhase.Ended, match.Phase);
            Assert.IsTrue(match.TryGetOutcome(out ArenaMatchOutcome outcome));
            Assert.IsTrue(outcome.HasWinner);
            Assert.AreEqual(Host, outcome.WinnerId);
            Assert.AreEqual(4, outcome.RoundsPlayed);
            Assert.IsFalse(outcome.ByForfeit);
            Assert.IsTrue(match.TryGetRoundResult(out ArenaRoundResult last));
            Assert.IsTrue(last.EndedMatch);
            CollectionAssert.AreEqual(new[] { "round1", "round2", "round3", "round4", "end" }, events);

            match.Tick(100f);
            Assert.AreEqual(ArenaPhase.Ended, match.Phase);
            Assert.IsFalse(match.TryRecordKill(Guest, Host).Applied);
            Assert.IsFalse(match.TryJoin(Third, SpeciesId.Dragonfly));
        }

        /// <summary>Plays one round to <paramref name="winner"/> by killing everyone else, starting from the round's clock.</summary>
        private static void WinRound(ArenaMatch match, ulong winner)
        {
            var standings = new List<ArenaStanding>();
            match.CopyStandings(standings);
            match.Tick(match.SpawnProtectionSeconds + 0.01f);
            for (int i = 0; i < standings.Count; i++)
            {
                if (standings[i].PlayerId == winner || !standings[i].IsAlive) continue;
                Assert.IsTrue(match.TryRecordKill(winner, standings[i].PlayerId).Applied);
            }
        }

        [Test]
        public void DrawsRunToTheRoundCapAndTheLeaderTakesIt()
        {
            ArenaMatch match = new ArenaMatch(Settings(maxRounds: 4), 3);
            Join(match, Host, Guest);
            match.TryStart();
            WinRound(match, Guest);
            for (int round = 2; round <= 4; round++)
            {
                match.Tick(4f);
                match.Tick(15f);
                match.ReportHealth(Host, 0.5f);
                match.ReportHealth(Guest, 0.5f);
                match.Tick(90f);
            }

            Assert.AreEqual(ArenaPhase.Ended, match.Phase);
            Assert.IsTrue(match.TryGetOutcome(out ArenaMatchOutcome outcome));
            Assert.AreEqual(Guest, outcome.WinnerId);
            Assert.AreEqual(4, outcome.RoundsPlayed);

            ArenaMatch even = new ArenaMatch(Settings(roundsToWin: 1, maxRounds: 1), 3);
            Join(even, Host, Guest);
            even.TryStart();
            even.Tick(90f);
            Assert.IsTrue(even.TryGetOutcome(out ArenaMatchOutcome drawn));
            Assert.IsTrue(drawn.IsDraw);
        }

        [Test]
        public void RematchReturnsToTheLobbyWithDefaultBuilds()
        {
            ArenaMatch match = Started(2);
            WinRound(match, Host);
            match.Tick(4f);
            var offer = new List<string>();
            match.CopyOffer(Host, offer);
            match.TryPick(Host, offer[0]);

            match.Rematch();

            Assert.AreEqual(ArenaPhase.Waiting, match.Phase);
            Assert.AreEqual(0, match.Round);
            Assert.IsFalse(match.TryGetOutcome(out _));
            Assert.IsFalse(match.TryGetRoundResult(out _));
            Assert.IsTrue(match.TryGetPlayer(Host, out ArenaStanding host));
            Assert.AreEqual(0, host.RoundWins);
            Assert.AreEqual(0, host.Kills);
            var ids = new List<string>();
            match.CopyBuildIds(Host, ids);
            for (int i = 0; i < ids.Count; i++)
                Assert.AreEqual(PartCatalog.GetDefault(SpeciesId.Dragonfly, (PartSlot)i).Id, ids[i]);

            Assert.IsTrue(match.TryStart());
            Assert.AreEqual(1, match.Round);
        }

        [Test]
        public void TheSameSeedDealsTheSameOffers()
        {
            List<string> a = FirstOffer(42);
            List<string> b = FirstOffer(42);
            CollectionAssert.AreEqual(a, b);

            bool anyDifferent = false;
            for (int seed = 1; seed < 20 && !anyDifferent; seed++)
                anyDifferent = !Same(a, FirstOffer(seed));
            Assert.IsTrue(anyDifferent, "other seeds deal other offers");
        }

        [Test, Category("Smoke")]
        public void LeavingEndsTheRoundOrForfeitsTheMatch()
        {
            ArenaMatch match = Started(3);
            Assert.IsTrue(match.TryLeave(Third));
            Assert.AreEqual(ArenaPhase.Fighting, match.Phase);
            Assert.IsTrue(match.TryRecordKill(Host, Guest).Applied);
            Assert.AreEqual(ArenaPhase.RoundOver, match.Phase);

            ArenaMatchOutcome ended = default;
            match.MatchEnded += o => ended = o;
            Assert.IsTrue(match.TryLeave(Guest));
            Assert.AreEqual(ArenaPhase.Ended, match.Phase);
            Assert.IsTrue(ended.ByForfeit);
            Assert.AreEqual(Host, ended.WinnerId);
            Assert.IsFalse(match.TryLeave(Guest));
        }

        [Test]
        public void AMidMatchJoinerSitsOutTheRoundThenGetsCatchUpOffers()
        {
            ArenaMatch match = Started(2);
            Assert.IsTrue(match.TryJoin(Third, SpeciesId.Dragonfly));
            Assert.IsTrue(match.TryGetPlayer(Third, out ArenaStanding late));
            Assert.IsFalse(late.IsAlive);
            Assert.AreEqual(2, match.AliveCount);

            WinRound(match, Host);
            match.Tick(4f);
            var offer = new List<string>();
            match.CopyOffer(Third, offer);
            Assert.AreEqual(4, offer.Count);
            match.Tick(15f);
            Assert.AreEqual(3, match.AliveCount);
        }

        [Test]
        public void SelfAndEnvironmentDeathsEliminateWithoutCredit()
        {
            ArenaMatch match = new ArenaMatch(Settings(protection: 5f), 1);
            Join(match, Host, Guest, Third);
            match.TryStart();

            ArenaKillResult self = match.TryRecordKill(Guest, Guest);
            Assert.IsTrue(self.Applied, "a self-kill ignores the shield");
            Assert.AreEqual(ArenaDeathKind.Self, self.Kind);
            Assert.IsFalse(self.KillCredited);

            ArenaKillResult world = match.TryRecordEnvironmentDeath(Third);
            Assert.IsTrue(world.Applied);
            Assert.AreEqual(ArenaDeathKind.Environment, world.Kind);
            Assert.IsTrue(world.EndedRound);
            Assert.IsTrue(match.TryGetRoundResult(out ArenaRoundResult round));
            Assert.AreEqual(Host, round.WinnerId);
            Assert.IsTrue(match.TryGetPlayer(Host, out ArenaStanding host));
            Assert.AreEqual(0, host.Kills);
        }

        [Test]
        public void ArenaBuildsIgnoreTheBudgetAndFillGapsWithDefaults()
        {
            var ids = new List<string>();
            for (int i = 0; i < PartCatalog.All.Length; i++)
            {
                CatalogPart part = PartCatalog.All[i];
                if (!part.IsDefault && !ids.Exists(id => PartCatalog.Get(id).Slot == part.Slot)) ids.Add(part.Id);
            }
            ids.Add("not_a_part");

            PartBuild build = ArenaMatch.BuildFromIds(SpeciesId.Dragonfly, ids);
            for (int slot = 0; slot < PartCatalog.SlotCount; slot++)
                Assert.IsFalse(build.PartAt((PartSlot)slot).IsDefault);
            Assert.Greater(build.TotalComplexity, PartsEvolutionRules.ComplexityBudget);

            PartBuild sparse = ArenaMatch.BuildFromIds(SpeciesId.Dragonfly, new[] { "df_razor_wings", "df_speedy_wings" });
            Assert.AreEqual("df_razor_wings", sparse.PartAt(PartSlot.Wings).Id, "the first part for a slot wins");
            Assert.AreEqual(PartCatalog.GetDefault(SpeciesId.Dragonfly, PartSlot.Eyes).Id, sparse.PartAt(PartSlot.Eyes).Id);
        }

        [Test]
        public void LobbyRulesStillHold()
        {
            var match = new ArenaMatch(Settings(), 1);
            Assert.IsTrue(match.TryJoin(Host, SpeciesId.Dragonfly));
            Assert.IsFalse(match.TryJoin(Host, SpeciesId.PrayingMantis));
            Assert.IsFalse(match.TryStart(), "one player cannot start");
            Assert.IsTrue(match.TryJoin(Guest, SpeciesId.Dragonfly));
            Assert.IsTrue(match.TrySetSpecies(Guest, SpeciesId.PrayingMantis));
            var ids = new List<string>();
            match.CopyBuildIds(Guest, ids);
            Assert.AreEqual(PartCatalog.GetDefault(SpeciesId.PrayingMantis, PartSlot.Wings).Id, ids[(int)PartSlot.Wings]);
            Assert.IsFalse(match.TryAuthorizeStrike(Host, Guest).Allowed);
            Assert.AreEqual(ArenaDeny.MatchNotRunning, match.TryPick(Host, "df_razor_wings").Deny);
            Assert.IsTrue(match.TryStart());
            Assert.IsFalse(match.TrySetSpecies(Guest, SpeciesId.Dragonfly), "species locks when the match starts");
        }

        [Test]
        public void NobodyPlaysTheMothAndAskingForItGivesADragonfly()
        {
            var match = new ArenaMatch(Settings(), 1);
            Assert.IsTrue(match.TryJoin(Host, SpeciesId.Moth));
            Assert.IsTrue(match.TryJoin(Guest, SpeciesId.PrayingMantis));
            Assert.IsTrue(match.TrySetSpecies(Guest, SpeciesId.Moth));
            foreach (ulong player in new[] { Host, Guest })
            {
                Assert.IsTrue(match.TryGetPlayer(player, out ArenaStanding standing));
                Assert.AreEqual(SpeciesId.Dragonfly, standing.Species);
            }
        }

        [Test]
        public void BadTicksAndBadSettingsAreRefused()
        {
            ArenaMatch match = Started(2);
            match.Tick(float.NaN);
            match.Tick(-5f);
            match.Tick(float.PositiveInfinity);
            Assert.AreEqual(90f, match.PhaseTimeRemaining);

            Assert.Throws<ArgumentNullException>(() => new ArenaMatch(null, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Settings(roundsToWin: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => Settings(offers: 4, catchUp: 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => Settings(roundsToWin: 3, maxRounds: 2));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new ArenaSettings(3, 0f, 15f, 4f, 2f, 3, 4, 9, ArenaTimeoutRule.HighestHealth));
            var defaults = new ArenaSettings();
            Assert.AreEqual(3, defaults.RoundsToWin);
            Assert.AreEqual(3, defaults.OfferCount);
            Assert.AreEqual(4, defaults.CatchUpOfferCount);
            Assert.AreEqual(ArenaBuildMode.Presets, defaults.BuildMode);
            Assert.DoesNotThrow(defaults.Validate);
        }

        // ---------- Helpers ----------

        private static void AssertGoodOffer(ArenaMatch match, ulong player, List<string> offer)
        {
            var worn = new List<string>();
            match.CopyBuildIds(player, worn);
            var slots = new HashSet<PartSlot>();
            for (int i = 0; i < offer.Count; i++)
            {
                CatalogPart part = PartCatalog.Get(offer[i]);
                Assert.IsNotNull(part);
                Assert.IsFalse(part.IsDefault, "offers are special parts");
                CollectionAssert.DoesNotContain(worn, part.Id, "never offer a part already worn");
                Assert.IsTrue(slots.Add(part.Slot), "no two offers share a slot while the pool allows");
            }
        }

        private static List<string> FirstOffer(int seed)
        {
            var match = new ArenaMatch(Settings(), seed);
            Join(match, Host, Guest);
            match.TryStart();
            WinRound(match, Host);
            match.Tick(4f);
            var offer = new List<string>();
            match.CopyOffer(Guest, offer);
            return offer;
        }

        private static bool Same(List<string> a, List<string> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        private static ArenaMatch Started(int playerCount)
        {
            var match = new ArenaMatch(Settings(), 7);
            if (playerCount >= 1) match.TryJoin(Host, SpeciesId.Dragonfly);
            if (playerCount >= 2) match.TryJoin(Guest, SpeciesId.Dragonfly);
            if (playerCount >= 3) match.TryJoin(Third, SpeciesId.Dragonfly);
            Assert.IsTrue(match.TryStart());
            return match;
        }

        private static void Join(ArenaMatch match, params ulong[] ids)
        {
            for (int i = 0; i < ids.Length; i++) Assert.IsTrue(match.TryJoin(ids[i], SpeciesId.Dragonfly));
        }

        private static ArenaSettings Settings(int roundsToWin = 3, float protection = 0f, int offers = 3, int catchUp = 4,
                                              int maxRounds = 9, ArenaTimeoutRule rule = ArenaTimeoutRule.HighestHealth) =>
            new ArenaSettings(roundsToWin, 90f, 15f, 4f, protection, offers, catchUp, maxRounds, rule, ArenaBuildMode.Draft);
    }
}
