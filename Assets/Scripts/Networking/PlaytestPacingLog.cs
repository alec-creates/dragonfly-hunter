// Unity 6000.6 deprecates DEVELOPMENT_BUILD but still defines it in development builds. It is due to go in 6000.8: use
// UNITY_ENABLE_CHECKS (with a Checked managed code variant) from then on.
#pragma warning disable UAC0009
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Globalization;
using System.Text;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// How fast the local player's marsh life is going, for playtests: one console line every minute of play and one when
    /// the life ends. Compiled into the Editor and development builds only, and it changes nothing in the game.
    /// All times are time in play, so the pause menu offline, menus, fades and the recap do not count; an online marsh runs
    /// on behind the pause menu, and so does this.
    /// <list type="bullet">
    /// <item>Catches: prey the nymph ate, and flies and moths the dragonfly really got (on a client, once the host agrees).</item>
    /// <item>Strikes: intercept dashes launched, and how many of them caught something. A strike that sweeps up two flies
    /// caught once. Only the dragonfly has them. On a client, a late host answer still counts for the strike that made the
    /// catch (<see cref="StrikeLedger"/>).</item>
    /// <item>Kills: bugs that died to this player's bite or grab, the same ones that pay growth.</item>
    /// </list>
    /// It listens for these itself because the life's own counters keep points and streaks, not totals over time.
    /// Created automatically and kept across scene loads. The Arena has no <see cref="LiveMarsh"/>, so it writes nothing there.
    /// </summary>
    public sealed class PlaytestPacingLog : MonoBehaviour
    {
        private const int WindowSeconds = 60;
        private const string LeftMarsh = "left the marsh";

        private readonly Tally catches = new Tally();
        private readonly Tally strikes = new Tally();
        private readonly Tally strikesCaught = new Tally();
        private readonly Tally kills = new Tally();
        private readonly StrikeLedger ledger = new StrikeLedger();
        private static readonly Predicate<object> IsLost = IsLostFly;
        // Seconds in play when each stage began, by GrowthStage.
        private readonly float[] stageAt = new float[(int)GrowthStage.ApexElder + 1];
        private readonly StringBuilder line = new StringBuilder(512);

        private LiveMarsh marsh;
        private RunState run;
        private bool isOpen;
        private SpeciesId species;
        private GrowthStage stage;
        private float alive;
        private float nextLineAt;

        private GameObject body;
        private DragonflyController flyer;
        private DragonflyCatcher catcher;
        private bool wasStriking;
        private Vector3 strikeLine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("PlaytestPacingLog");
            DontDestroyOnLoad(go);
            go.AddComponent<PlaytestPacingLog>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            NymphStrike.AnyPreyCaught += OnPreyCaught;
            MantisNymphController.AnyPreyCaught += OnPreyCaught;
            EnterMarsh();
        }

        private void OnDisable()
        {
            End(LeftMarsh);
            SceneManager.sceneLoaded -= OnSceneLoaded;
            NymphStrike.AnyPreyCaught -= OnPreyCaught;
            MantisNymphController.AnyPreyCaught -= OnPreyCaught;
            Watch(null);
            LeaveRun();
            marsh = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (marsh != null) return;
            End(LeftMarsh);
            EnterMarsh();
        }

        private void EnterMarsh()
        {
            LeaveRun();
            marsh = FindAnyObjectByType<LiveMarsh>();
            run = marsh != null ? RunState.Instance : null;
            if (run == null) return;
            run.Died += OnDied;
            run.Respawned += Begin;
            run.Feedback += OnFeedback;
            // A save can open on a finished life's recap; the next hatch begins the count then.
            if (!run.IsDead && !GameSession.Instance.GenerationComplete) Begin();
        }

        private void LeaveRun()
        {
            if (run != null)
            {
                run.Died -= OnDied;
                run.Respawned -= Begin;
                run.Feedback -= OnFeedback;
            }
            run = null;
        }

        private void Begin()
        {
            isOpen = true;
            stage = GrowthStage.Nymph;
            alive = 0f;
            nextLineAt = WindowSeconds;
            wasStriking = false;
            ledger.StartLife();
            catches.Reset();
            strikes.Reset();
            strikesCaught.Reset();
            kills.Reset();
        }

        // Late, so a strike launched in this frame's Update is seen before a physics step can finish it.
        private void LateUpdate()
        {
            if (!isOpen) return;
            if (marsh == null || !GameSession.Exists)
            {
                End(LeftMarsh);
                return;
            }
            GameSession session = GameSession.Instance;
            // Kept from the last living frame: a death replaces the lineage before anyone hears of it.
            species = session.Lineage.SpeciesId;
            if (session.GenerationComplete)
            {
                End("laid eggs");
                return;
            }

            Watch(LocalBody());
            WatchStrikes();
            NoteStage();
            if (GameSession.GameplayPaused) return;
            Advance(Time.deltaTime);
            if (alive < nextLineAt) return;
            nextLineAt += WindowSeconds;
            Write(null);
        }

        private void Advance(float deltaTime)
        {
            int second = (int)alive;
            alive += deltaTime;
            while (second < (int)alive)
            {
                second++;
                catches.StartSecond(second);
                strikes.StartSecond(second);
                strikesCaught.StartSecond(second);
                kills.StartSecond(second);
            }
        }

        private void NoteStage()
        {
            if (!GameSession.Exists) return;
            GrowthStage now = GameSession.Instance.Life.Growth.Stage;
            while (stage < now) stageAt[(int)++stage] = alive;
        }

        // ---------- What is counted ----------

        /// <summary>Online the bug this player owns; offline the marsh's own adult, switched off until the molt.</summary>
        private GameObject LocalBody()
        {
            NetworkManager manager = NetworkManager.Singleton;
            NetworkObject player = manager != null && manager.IsListening && manager.SpawnManager != null
                ? manager.SpawnManager.GetLocalPlayerObject()
                : null;
            return player != null ? player.gameObject : marsh.ActiveAdultBody;
        }

        private void Watch(GameObject next)
        {
            if (next == body) return;
            if (catcher != null)
            {
                catcher.ClosedOnFly -= ledger.Close;
                catcher.CaughtFly -= OnCaughtFly;
            }
            body = next;
            flyer = null;
            catcher = null;
            wasStriking = false;
            if (body == null) return;
            body.TryGetComponent(out flyer);
            if (!body.TryGetComponent(out catcher)) return;
            catcher.ClosedOnFly += ledger.Close;
            catcher.CaughtFly += OnCaughtFly;
        }

        private void WatchStrikes()
        {
            bool striking = flyer != null && flyer.IsFlownHere && flyer.IsIntercepting;
            if (striking)
            {
                // A strike cannot be steered, so a new line is a new strike even with no gap seen between the two.
                Vector3 direction = flyer.StrikeDirection;
                if (!wasStriking || !direction.Equals(strikeLine))
                {
                    strikeLine = direction;
                    ledger.Launch();
                    strikes.Add(alive);
                }
            }
            wasStriking = striking;
        }

        private void OnCaughtFly(FlyCatch caught)
        {
            // Between lives too, so the claims stay in step with the host's answers.
            bool landed = ledger.Confirm(caught.OnIntercept, IsLost);
            if (!isOpen) return;
            catches.Add(alive);
            if (landed) strikesCaught.Add(alive);
        }

        // Taken by another player (despawned) or refused by the host (shown again). Where the world is decided a catch
        // counts at once, after its fly has already left the network.
        private static bool IsLostFly(object prey)
        {
            var fly = (FlyPrey)prey;
            return fly == null || !fly.IsGone || (!NetSession.HasWorldAuthority && !fly.IsSpawned);
        }

        private void OnPreyCaught(Transform hunter, Vector3 where)
        {
            if (isOpen) catches.Add(alive);
        }

        private void OnFeedback(ThreatBeat beat)
        {
            if (isOpen && beat == ThreatBeat.BugKill) kills.Add(alive);
        }

        // ---------- The line ----------

        private void OnDied() => End(run.DeathCause == RunAbandon.Cause ? "abandoned" : "died, " + run.DeathCause);

        private void End(string how)
        {
            if (!isOpen) return;
            isOpen = false;
            // Left from Species Select: nothing was played.
            if (alive <= 0f) return;
            NoteStage();
            Write(how);
        }

        /// <param name="ending">How the life ended, or null while it goes on.</param>
        private void Write(string ending)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            line.Clear().Append("[Pacing] ");
            if (ending != null) line.Append("LIFE OVER (").Append(ending).Append(") ");
            line.Append(definition != null ? definition.Name : species.ToString()).Append(", ").Append(GrowthLifecycle.NameOf(stage));
            line.Append(" | alive ");
            AppendTime(alive);
            if (stage != GrowthStage.Nymph)
            {
                line.Append(", adult ");
                AppendTime(alive - stageAt[(int)GrowthStage.YoungAdult]);
            }

            // The tallies hold the last 60 whole seconds and the one in progress.
            float window = Mathf.Min(alive, WindowSeconds + (alive - (int)alive));
            line.Append(" | last 60 s: ");
            AppendRates(window, catches.Recent, strikes.Recent, strikesCaught.Recent, kills.Recent);
            line.Append(" | whole life: ");
            AppendRates(alive, catches.Total, strikes.Total, strikesCaught.Total, kills.Total);
            if (strikes.Total > 0) line.Append(", ").Append(100 * strikesCaught.Total / strikes.Total).Append("% of strikes caught");

            line.Append(" | stages: ");
            if (stage == GrowthStage.Nymph) line.Append("not molted yet");
            for (GrowthStage reached = GrowthStage.YoungAdult; reached <= stage; reached++)
            {
                if (reached == GrowthStage.YoungAdult)
                {
                    line.Append("molted at ");
                    AppendTime(stageAt[(int)reached]);
                    continue;
                }
                line.Append(", ").Append(GrowthLifecycle.NameOf(reached)).Append(' ');
                AppendTime(stageAt[(int)reached] - stageAt[(int)GrowthStage.YoungAdult]);
                line.Append(" after the molt (");
                AppendTime(stageAt[(int)reached]);
                line.Append(" alive)");
            }
            Debug.Log(line.ToString());
        }

        private void AppendRates(float seconds, int caught, int launched, int landed, int killed)
        {
            line.Append("catches ");
            AppendPerMinute(caught, seconds);
            if (species == SpeciesId.Dragonfly)
            {
                line.Append(", strikes launched ");
                AppendPerMinute(launched, seconds);
                line.Append(", strikes that caught ");
                AppendPerMinute(landed, seconds);
            }
            line.Append(", kills ");
            AppendPerMinute(killed, seconds);
        }

        private void AppendPerMinute(int count, float seconds) =>
            line.Append((seconds > 0f ? count * 60f / seconds : 0f).ToString("0.0", CultureInfo.InvariantCulture)).Append("/min");

        private void AppendTime(float seconds)
        {
            int whole = (int)seconds;
            line.Append(whole / 60).Append(':').Append((whole % 60).ToString("00", CultureInfo.InvariantCulture));
        }

        /// <summary>One thing counted over a life, and over its last <see cref="WindowSeconds"/>.</summary>
        private sealed class Tally
        {
            // One slot more than the window, for the second in progress.
            private readonly int[] perSecond = new int[WindowSeconds + 1];

            public int Total { get; private set; }

            public int Recent
            {
                get
                {
                    int sum = 0;
                    for (int i = 0; i < perSecond.Length; i++) sum += perSecond[i];
                    return sum;
                }
            }

            public void Reset()
            {
                Array.Clear(perSecond, 0, perSecond.Length);
                Total = 0;
            }

            public void Add(float at)
            {
                perSecond[(int)at % perSecond.Length]++;
                Total++;
            }

            /// <summary>Drops the count from a window ago to make room for <paramref name="second"/>.</summary>
            public void StartSecond(int second) => perSecond[second % perSecond.Length] = 0;
        }
    }
}
#endif
