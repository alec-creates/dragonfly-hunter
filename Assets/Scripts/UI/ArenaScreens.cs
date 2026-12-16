using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Everything the Arena draws, in the same theme as the main menus, from <see cref="ArenaDirector.View"/>:
    /// the connect page (Quick Match, host, join by code), the lobby (players, species, Start for the host), the fight HUD
    /// (round, round wins per player, round clock, health and shield, kill feed, Tab scoreboard), the round results card,
    /// the pick screen (3 or 4 part cards with look, ability, trade-off and the part each replaces, a timer, and an
    /// auto-pick when it runs out), and the match results card with Rematch and Back to Main Menu. The lobby also carries
    /// the host's build mode (Draft, Presets, Normalized) and each player's build for it: a preset, or a normalized build
    /// edited slot by slot on its own page. A fixed build can be changed again on the match results card.
    /// </summary>
    public sealed class ArenaScreens : MonoBehaviour
    {
        private static readonly string[] SlotNames = { "Wings", "Mouth", "Forelegs", "Eyes", "Abdomen", "Coloration" };
        private static readonly string[] ModeNames = { "Draft", "Presets", "Normalized" };
        private static readonly Dictionary<SpeciesId, string[]> presetNames = new Dictionary<SpeciesId, string[]>();

        [SerializeField] private ArenaDirector director;

        private string localJoinLabel;

        private readonly UiNav nav = new UiNav();
        private string joinCode = "";
        private int shownPage = -1;
        private float pageOpenedAt;
        private bool editingBuild;
        private readonly List<CatalogPart> fitting = new List<CatalogPart>(8);
        private readonly List<string> requested = new List<string>(6);

        private enum Page { Connect, Lobby, Fight, RoundResult, Pick, MatchResult, Build }

        private ArenaView View => director.View;

        private void Update()
        {
            if (director == null) return;
            Page page = CurrentPage();
            if ((int)page != shownPage)
            {
                shownPage = (int)page;
                pageOpenedAt = Time.unscaledTime;
                nav.Reset();
            }
            if (!PauseMenu.IsOpen) nav.Poll();
            if (page == Page.Pick) PickByNumber();
        }

        private Page CurrentPage()
        {
            if (!director.IsConnected || !View.HasState) return Page.Connect;
            bool canBuild = (View.Phase == ArenaPhase.Waiting || View.Phase == ArenaPhase.Ended)
                            && View.BuildMode == ArenaBuildMode.Normalized && director.Me != null;
            if (!canBuild) editingBuild = false;
            if (editingBuild) return Page.Build;
            switch (View.Phase)
            {
                case ArenaPhase.Fighting: return Page.Fight;
                case ArenaPhase.RoundOver: return Page.RoundResult;
                case ArenaPhase.Picking: return director.Me != null ? Page.Pick : Page.Fight;
                case ArenaPhase.Ended: return Page.MatchResult;
                default: return Page.Lobby;
            }
        }

        private void OnGUI()
        {
            if (director == null || PauseMenu.IsOpen) return;
            UiTheme.Begin();
            GUI.depth = -40;
            Color old = GUI.color;
            Page page = CurrentPage();
            bool menu = page != Page.Fight;
            if (menu) GUI.color = new Color(1f, 1f, 1f, UiWidgets.FadeIn(pageOpenedAt));
            nav.BeginPass();
            switch (page)
            {
                case Page.Connect: DrawConnect(); break;
                case Page.Lobby: DrawLobby(); break;
                case Page.Fight: DrawFight(); break;
                case Page.RoundResult: DrawFightHud(false); DrawRoundResult(); break;
                case Page.Pick: DrawPick(); break;
                case Page.MatchResult: DrawMatchResult(); break;
                case Page.Build: DrawBuildEditor(); break;
            }
            nav.EndPass();
            GUI.color = old;
            if (page != Page.Connect) DrawFeed();
        }

        // ---------- Connect ----------

        private void DrawConnect()
        {
            UiTheme.Dim(0.45f);
            float x = LeftMargin;
            float width = UiTheme.S(420f);
            float itemHeight = UiTheme.S(54f);
            float gap = UiTheme.S(4f);
            float y = Mathf.Max(UiTheme.S(60f), (Screen.height - UiTheme.S(620f)) * 0.5f);

            GUI.Label(new Rect(x, y, UiTheme.S(600f), UiTheme.S(20f)), "PVP TEST MODE", UiTheme.Eyebrow);
            y += UiTheme.S(24f);
            GUI.Label(new Rect(x - UiTheme.S(3f), y, UiTheme.S(900f), UiTheme.S(76f)), "Arena", UiTheme.Title);
            y += UiTheme.S(80f);
            GUI.Label(new Rect(x, y, UiTheme.S(700f), UiTheme.S(24f)),
                "Best of five. Last bug standing wins the round; pick a new part between rounds.", UiTheme.Muted16);
            y += UiTheme.S(48f);

            bool online = director.SignIn.IsSignedIn && !director.IsConnecting;
            var item = new Rect(x - UiTheme.S(22f), y, width, itemHeight);
            if (UiWidgets.MenuItem(nav, item, "Quick Match", online)) director.QuickMatch();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Host Public Arena", online)) director.HostOnline(false);
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Host Private Arena", online)) director.HostOnline(true);
            item.y += itemHeight + gap;

            var field = new Rect(x, item.y + UiTheme.S(6f), UiTheme.S(190f), itemHeight - UiTheme.S(12f));
            UiTheme.Fill(field, UiTheme.Raised, UiTheme.S(6f), UiTheme.LineStrong);
            joinCode = GUI.TextField(new Rect(field.x + UiTheme.S(12f), field.y, field.width - UiTheme.S(24f), field.height),
                joinCode, 12, MiddleLeft(UiTheme.Body)).ToUpperInvariant();
            if (joinCode.Length == 0)
                UiTheme.Label(new Rect(field.x + UiTheme.S(12f), field.y, field.width, field.height), "Join code", MiddleLeft(UiTheme.Body), UiTheme.Faint);
            if (UiWidgets.Button(nav, new Rect(field.xMax + UiTheme.S(10f), field.y, UiTheme.S(120f), field.height), "Join",
                    online && joinCode.Trim().Length > 0)) director.JoinByCode(joinCode);
            item.y += itemHeight + gap;

            // Same-machine testing without sign-in, in the Editor and development builds only.
            if (Debug.isDebugBuild)
            {
                localJoinLabel ??= "Local test: join " + director.LocalAddress;
                if (UiWidgets.MenuItem(nav, item, "Local test: host", !director.IsConnecting)) director.StartLocal(true);
                item.y += itemHeight + gap;
                if (UiWidgets.MenuItem(nav, item, localJoinLabel, !director.IsConnecting)) director.StartLocal(false);
                item.y += itemHeight + gap;
            }
            if (UiWidgets.MenuItem(nav, item, "Back to Main Menu")) director.LeaveToMenu();
            item.y += itemHeight + UiTheme.S(18f);

            string status = director.IsConnecting ? "Connecting..."
                : !string.IsNullOrEmpty(director.Sessions.Message) ? director.Sessions.Message
                : !string.IsNullOrEmpty(director.Message) ? director.Message
                : director.SignIn.Status;
            GUI.Label(new Rect(x, item.y, UiTheme.S(700f), UiTheme.S(48f)), status, UiTheme.Muted16);
        }

        // ---------- Lobby ----------

        private void DrawLobby()
        {
            UiTheme.Dim(0.5f);
            Rect panel = CentrePanel(UiTheme.S(820f), UiTheme.S(760f));
            float pad = UiTheme.S(32f);
            float x = panel.x + pad;
            float y = panel.y + pad;
            float inner = panel.width - pad * 2f;

            GUI.Label(new Rect(x, y, inner, UiTheme.S(20f)), "ARENA LOBBY", UiTheme.Eyebrow);
            string code = director.JoinCode;
            if (!string.IsNullOrEmpty(code))
                UiTheme.Label(new Rect(x, y, inner, UiTheme.S(20f)), "Join code  " + code, UiTheme.SmallRight, UiTheme.Accent);
            y += UiTheme.S(26f);
            GUI.Label(new Rect(x, y, inner, UiTheme.S(40f)), "Best of five", UiTheme.Heading);
            y += UiTheme.S(44f);
            GUI.Label(new Rect(x, y, inner, UiTheme.S(24f)),
                "Elimination rounds of " + Mathf.RoundToInt(View.RoundTimeSeconds) + "s. First to " + View.RoundsToWin +
                " round wins. " + ModeBlurb(View.BuildMode), UiTheme.Muted16);
            y += UiTheme.S(34f);
            var modeRow = new Rect(x - UiTheme.S(16f), y, inner + UiTheme.S(32f), UiTheme.S(48f));
            if (director.IsHost)
            {
                int mode = UiWidgets.Choice(nav, modeRow, "Build mode", ModeNames, (int)View.BuildMode);
                if (mode != (int)View.BuildMode) director.SetBuildMode((ArenaBuildMode)mode);
            }
            else
            {
                UiTheme.Label(new Rect(x, y, inner, UiTheme.S(48f)), "Build mode: " + ModeNames[(int)View.BuildMode] + "   (the host chooses)",
                    MiddleLeft(UiTheme.Body), UiTheme.Text);
            }
            y += UiTheme.S(58f);
            UiTheme.Divider(x, y, inner);
            y += UiTheme.S(18f);

            GUI.Label(new Rect(x, y, inner, UiTheme.S(20f)), "PLAYERS", UiTheme.Eyebrow);
            y += UiTheme.S(28f);
            if (View.Players.Count == 0)
            {
                UiTheme.Label(new Rect(x, y, inner, UiTheme.S(26f)), "Nobody has joined yet.", UiTheme.Body, UiTheme.Muted);
                y += UiTheme.S(32f);
            }
            for (int i = 0; i < View.Players.Count; i++)
            {
                ArenaPlayerView p = View.Players[i];
                string you = p.Id == director.LocalId ? "   (you)" : "";
                UiTheme.Label(new Rect(x, y, inner, UiTheme.S(26f)), p.Name + you, UiTheme.Body, UiTheme.Text);
                UiTheme.Label(new Rect(x, y, inner, UiTheme.S(26f)), SpeciesName(p.Species), UiTheme.BodyRight, UiTheme.Muted);
                y += UiTheme.S(32f);
            }

            y = Mathf.Max(y + UiTheme.S(10f), panel.y + UiTheme.S(420f));
            UiTheme.Divider(x, y, inner);
            y += UiTheme.S(18f);
            GUI.Label(new Rect(x, y, inner, UiTheme.S(20f)), "YOUR SPECIES", UiTheme.Eyebrow);
            y += UiTheme.S(30f);
            ArenaPlayerView me = director.Me;
            SpeciesDefinition[] all = SpeciesCatalog.All;
            float chipGap = UiTheme.S(10f);
            float chipWidth = (inner - chipGap * (all.Length - 1)) / all.Length;
            for (int i = 0; i < all.Length; i++)
            {
                SpeciesId species = all[i].Id;
                bool usable = ArenaDirector.IsArenaSpecies(species);
                bool chosen = me != null && me.Species == species;
                string label = usable ? (chosen ? all[i].Name + "  ✓" : all[i].Name) : all[i].Name + " (not yet)";
                var chip = new Rect(x + i * (chipWidth + chipGap), y, chipWidth, UiTheme.S(48f));
                if (UiWidgets.Button(nav, chip, label, usable, chosen)) director.ChooseSpecies(species);
            }
            y += UiTheme.S(60f);
            UiTheme.Label(new Rect(x, y, inner, UiTheme.S(22f)),
                me == null ? "Pick a species to join the match."
                    : me.Species == SpeciesId.Moth ? "Moth: weak bite, one floaty dash, flutter (right click), Dust Burst (Q)."
                    : me.Species == SpeciesId.PrayingMantis
                        ? "Mantis: walks and hops (Space). Hold still to hide, then grab (right click / Q). Bites only from hiding."
                    : "Dragonfly: strong bite, Double Dash.",
                UiTheme.Small, UiTheme.Muted);
            y += UiTheme.S(34f);
            DrawBuildChoice(x, y, inner, me);

            float buttonHeight = UiTheme.S(50f);
            float by = panel.yMax - pad - buttonHeight;
            if (UiWidgets.Button(nav, new Rect(x, by, UiTheme.S(220f), buttonHeight), "Leave")) director.LeaveToMenu();
            var startRect = new Rect(panel.xMax - pad - UiTheme.S(260f), by, UiTheme.S(260f), buttonHeight);
            if (director.IsHost)
            {
                if (UiWidgets.Button(nav, startRect, "Start Match", director.CanStart, true)) director.StartMatch();
                if (!director.CanStart)
                    UiTheme.Label(new Rect(x, by - UiTheme.S(30f), inner, UiTheme.S(22f)), "Needs at least two players who picked a species.",
                        UiTheme.SmallRight, UiTheme.Muted);
            }
            else
            {
                UiTheme.Label(startRect, "Waiting for the host to start", MiddleRight(UiTheme.Body), UiTheme.Muted);
            }
        }

        // ---------- Fight ----------

        private void DrawFight()
        {
            DrawFightHud(true);
            if (Keyboard.current != null && Keyboard.current.tabKey.isPressed) DrawScoreboard();
        }

        private void DrawFightHud(bool live)
        {
            float top = UiTheme.S(22f);
            float centre = Screen.width * 0.5f;
            string round = View.Phase == ArenaPhase.Picking ? "PICK PHASE" : "ROUND " + View.Round;
            GUI.Label(new Rect(centre - UiTheme.S(200f), top, UiTheme.S(400f), UiTheme.S(20f)), round, Centered(UiTheme.Eyebrow));
            UiTheme.Label(new Rect(centre - UiTheme.S(200f), top + UiTheme.S(18f), UiTheme.S(400f), UiTheme.S(48f)),
                Clock(View.PhaseRemaining), Centered(UiTheme.BigNumber), View.PhaseRemaining <= 10f && live ? UiTheme.Danger : UiTheme.Text);
            DrawRoundWins(top + UiTheme.S(72f));

            if (!live) return;
            ArenaPlayerView me = director.Me;
            PlayerCombat bug = director.LocalBug;
            if (me != null && !me.IsAlive)
            {
                float y = Screen.height * 0.72f;
                UiTheme.Label(new Rect(0f, y, Screen.width, UiTheme.S(34f)), "You're out this round", Centered(UiTheme.Subheading), UiTheme.Text);
                UiTheme.Label(new Rect(0f, y + UiTheme.S(36f), Screen.width, UiTheme.S(24f)), "Hold Tab for the scoreboard", Centered(UiTheme.Small), UiTheme.Muted);
            }
            if (bug != null && bug.MaxVitality > 0f) DrawHealth(bug);
            DrawOtherHealthBars();
            UiTheme.Label(new Rect(UiTheme.S(24f), Screen.height - UiTheme.S(40f), UiTheme.S(600f), UiTheme.S(20f)),
                "Bite  LMB / F      Dash  Shift      Dust Burst  Q (moth)      Grab  RMB / Q (mantis)      Scoreboard  Tab", UiTheme.Small, UiTheme.Faint);
        }

        /// <summary>One small pill per player: name and a dot per round win toward the target.</summary>
        private void DrawRoundWins(float y)
        {
            int count = View.Players.Count;
            if (count == 0) return;
            float pillWidth = UiTheme.S(150f);
            float gap = UiTheme.S(8f);
            float total = count * pillWidth + (count - 1) * gap;
            float x = (Screen.width - total) * 0.5f;
            float dot = UiTheme.S(8f);
            for (int i = 0; i < count; i++)
            {
                ArenaPlayerView p = View.Players[i];
                var pill = new Rect(x + i * (pillWidth + gap), y, pillWidth, UiTheme.S(42f));
                bool mine = p.Id == director.LocalId;
                UiTheme.Fill(pill, UiTheme.Panel, UiTheme.S(8f), mine ? UiTheme.Accent : UiTheme.Line);
                Color text = p.IsAlive || View.Phase != ArenaPhase.Fighting ? UiTheme.Text : UiTheme.Faint;
                UiTheme.Label(new Rect(pill.x, pill.y + UiTheme.S(3f), pill.width, UiTheme.S(20f)), p.Name, Centered(UiTheme.Small), text);
                float dotsWidth = View.RoundsToWin * dot + (View.RoundsToWin - 1) * UiTheme.S(6f);
                float dx = pill.center.x - dotsWidth * 0.5f;
                for (int w = 0; w < View.RoundsToWin; w++)
                {
                    var d = new Rect(dx + w * (dot + UiTheme.S(6f)), pill.y + UiTheme.S(26f), dot, dot);
                    UiTheme.Fill(d, w < p.RoundWins ? UiTheme.Accent : UiTheme.Line, dot * 0.5f);
                }
            }
        }

        private void DrawHealth(PlayerCombat bug)
        {
            float width = UiTheme.S(320f);
            var bar = new Rect(UiTheme.S(24f), Screen.height - UiTheme.S(92f), width, UiTheme.S(14f));
            float fraction = Mathf.Clamp01(bug.Vitality / bug.MaxVitality);
            GUI.Label(new Rect(bar.x, bar.y - UiTheme.S(24f), width, UiTheme.S(20f)), "HEALTH", UiTheme.Eyebrow);
            UiTheme.Label(new Rect(bar.x, bar.y - UiTheme.S(24f), width, UiTheme.S(20f)),
                Mathf.CeilToInt(bug.Vitality) + " / " + Mathf.RoundToInt(bug.MaxVitality), UiTheme.SmallRight, UiTheme.Muted);
            UiTheme.Fill(bar, UiTheme.Panel, bar.height * 0.5f, UiTheme.Line);
            UiTheme.Fill(new Rect(bar.x, bar.y, bar.width * fraction, bar.height), fraction < 0.3f ? UiTheme.Danger : UiTheme.Text, bar.height * 0.5f);
            if (bug.ProtectionRemaining > 0f)
                UiTheme.Label(new Rect(bar.x, bar.yMax + UiTheme.S(4f), width, UiTheme.S(20f)),
                    "Shielded  " + bug.ProtectionRemaining.ToString("0.0") + "s", UiTheme.Small, UiTheme.Accent);
        }

        /// <summary>A thin bar and name over every other bug in view.</summary>
        private void DrawOtherHealthBars()
        {
            Camera view = Camera.main;
            if (Event.current.type != EventType.Repaint || view == null) return;
            var bugs = director.Bugs;
            for (int i = 0; i < bugs.Count; i++)
            {
                PlayerCombat bug = bugs[i];
                if (bug.IsOwner || bug.MaxVitality <= 0f) continue;
                Vector3 screen = view.WorldToScreenPoint(bug.transform.position + Vector3.up * 0.9f);
                if (screen.z <= 0f || screen.z > 60f) continue;
                float width = UiTheme.S(70f);
                var bar = new Rect(screen.x - width * 0.5f, Screen.height - screen.y, width, UiTheme.S(5f));
                UiTheme.Fill(bar, new Color(0f, 0f, 0f, 0.5f), bar.height * 0.5f);
                UiTheme.Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(bug.Vitality / bug.MaxVitality), bar.height),
                    bug.ProtectionRemaining > 0f ? UiTheme.Accent : UiTheme.Danger, bar.height * 0.5f);
                UiTheme.Label(new Rect(bar.x - width, bar.y - UiTheme.S(20f), width * 3f, UiTheme.S(18f)),
                    View.NameOf(bug.OwnerClientId), Centered(UiTheme.Small), UiTheme.Text);
            }
        }

        private void DrawScoreboard()
        {
            Rect panel = CentrePanel(UiTheme.S(640f), UiTheme.S(140f) + View.Players.Count * UiTheme.S(40f));
            DrawStandings(panel, "SCOREBOARD", "Round " + View.Round + "  ·  first to " + View.RoundsToWin);
        }

        /// <summary>The standings table: name, round wins, kills, deaths.</summary>
        private void DrawStandings(Rect panel, string eyebrow, string heading)
        {
            float pad = UiTheme.S(28f);
            float x = panel.x + pad;
            float y = panel.y + pad;
            float inner = panel.width - pad * 2f;
            GUI.Label(new Rect(x, y, inner, UiTheme.S(20f)), eyebrow, UiTheme.Eyebrow);
            y += UiTheme.S(24f);
            GUI.Label(new Rect(x, y, inner, UiTheme.S(32f)), heading, UiTheme.Subheading);
            y += UiTheme.S(42f);
            Columns(x, y, inner, "PLAYER", "ROUNDS", "KILLS", "DEATHS", UiTheme.Muted, UiTheme.Eyebrow);
            y += UiTheme.S(26f);
            for (int i = 0; i < View.Players.Count; i++)
            {
                ArenaPlayerView p = View.Players[i];
                Color color = p.Id == director.LocalId ? UiTheme.Accent : UiTheme.Text;
                Columns(x, y, inner, p.Name, p.RoundWins.ToString(), p.Kills.ToString(), p.Deaths.ToString(), color, UiTheme.Body);
                y += UiTheme.S(40f);
            }
        }

        private static void Columns(float x, float y, float width, string name, string a, string b, string c, Color color, GUIStyle style)
        {
            float col = UiTheme.S(90f);
            UiTheme.Label(new Rect(x, y, width - col * 3f, UiTheme.S(28f)), name, style, color);
            GUIStyle right = Right(style);
            UiTheme.Label(new Rect(x + width - col * 3f, y, col, UiTheme.S(28f)), a, right, color);
            UiTheme.Label(new Rect(x + width - col * 2f, y, col, UiTheme.S(28f)), b, right, color);
            UiTheme.Label(new Rect(x + width - col, y, col, UiTheme.S(28f)), c, right, color);
        }

        // ---------- Round and match results ----------

        private void DrawRoundResult()
        {
            if (!View.HasRoundResult) return;
            ArenaRoundResult round = View.LastRound;
            Rect panel = CentrePanel(UiTheme.S(640f), UiTheme.S(200f) + View.Players.Count * UiTheme.S(40f));
            string heading = round.HasWinner
                ? (round.WinnerId == director.LocalId ? "You win round " : View.NameOf(round.WinnerId) + " wins round ") + round.Round
                : "Round " + round.Round + " is a draw";
            if (round.ByTimeout) heading += round.HasWinner ? " on health" : " on time";
            DrawStandings(panel, "ROUND OVER", heading);
            UiTheme.Label(new Rect(panel.x, panel.yMax - UiTheme.S(46f), panel.width, UiTheme.S(24f)),
                "Pick phase in " + Mathf.CeilToInt(View.PhaseRemaining), Centered(UiTheme.Small), UiTheme.Muted);
        }

        private void DrawMatchResult()
        {
            UiTheme.Dim(0.5f);
            ArenaMatchOutcome outcome = View.Outcome;
            bool fixedBuild = View.BuildMode != ArenaBuildMode.Draft && director.Me != null;
            float buildHeight = fixedBuild ? UiTheme.S(110f) : 0f;
            Rect panel = CentrePanel(UiTheme.S(680f), UiTheme.S(300f) + buildHeight + View.Players.Count * UiTheme.S(40f));
            string heading = !View.HasOutcome ? "Match over"
                : outcome.HasWinner ? (outcome.WinnerId == director.LocalId ? "You win the match!" : View.NameOf(outcome.WinnerId) + " wins the match")
                : "The match is a draw";
            string eyebrow = "MATCH OVER  ·  " + outcome.RoundsPlayed + (outcome.RoundsPlayed == 1 ? " ROUND" : " ROUNDS") +
                             (outcome.ByForfeit ? "  ·  OTHERS LEFT" : "");
            DrawStandings(panel, eyebrow, heading);

            float pad = UiTheme.S(28f);
            float buttonHeight = UiTheme.S(50f);
            float by = panel.yMax - pad - buttonHeight;
            float buttonWidth = UiTheme.S(240f);
            if (fixedBuild) DrawBuildChoice(panel.x + pad, by - UiTheme.S(40f) - buildHeight, panel.width - pad * 2f, director.Me);
            if (UiWidgets.Button(nav, new Rect(panel.x + pad, by, buttonWidth, buttonHeight), "Back to Main Menu")) director.LeaveToMenu();

            ArenaPlayerView me = director.Me;
            int votes = 0;
            for (int i = 0; i < View.Players.Count; i++)
                if (View.Players[i].WantsRematch) votes++;
            var rematch = new Rect(panel.xMax - pad - buttonWidth, by, buttonWidth, buttonHeight);
            bool enough = View.Players.Count >= ArenaMatch.MinPlayers;
            if (director.IsHost)
            {
                if (UiWidgets.Button(nav, rematch, "Rematch", enough, true)) director.Rematch();
                string note = !enough ? "Rematch needs another player." : votes > 0 ? votes + " asked for a rematch."
                    : View.BuildMode == ArenaBuildMode.Draft ? "Builds go back to defaults." : "Builds stay as chosen.";
                UiTheme.Label(new Rect(panel.x + pad, by - UiTheme.S(30f), panel.width - pad * 2f, UiTheme.S(22f)), note, UiTheme.SmallRight, UiTheme.Muted);
            }
            else
            {
                bool asked = me != null && me.WantsRematch;
                if (UiWidgets.Button(nav, rematch, asked ? "Asked for rematch" : "Rematch", !asked && me != null, true)) director.Rematch();
                UiTheme.Label(new Rect(panel.x + pad, by - UiTheme.S(30f), panel.width - pad * 2f, UiTheme.S(22f)),
                    "The host starts the rematch.", UiTheme.SmallRight, UiTheme.Muted);
            }
        }

        // ---------- Build modes ----------

        private static string ModeBlurb(ArenaBuildMode mode)
        {
            switch (mode)
            {
                case ArenaBuildMode.Presets: return "Everyone picks a fixed build: Speed, Stealth or Brawler.";
                case ArenaBuildMode.Normalized: return "Build from every part, within the complexity budget.";
                default: return "Everyone starts on default parts and drafts one between rounds.";
            }
        }

        /// <summary>This player's build for the match's mode: nothing to choose in the draft, a preset, or the build editor.</summary>
        private void DrawBuildChoice(float x, float y, float width, ArenaPlayerView me)
        {
            if (me == null) return;
            switch (View.BuildMode)
            {
                case ArenaBuildMode.Presets:
                {
                    IReadOnlyList<ArenaPreset> presets = ArenaPresets.For(me.Species);
                    if (presets.Count == 0) return;
                    int current = Mathf.Max(0, ArenaPresets.IndexOf(me.Species, me.Build));
                    var row = new Rect(x - UiTheme.S(16f), y, width + UiTheme.S(32f), UiTheme.S(48f));
                    int chosen = UiWidgets.Choice(nav, row, "Your preset", PresetNames(me.Species), current);
                    if (chosen != current) director.ChoosePreset(chosen);
                    UiTheme.Label(new Rect(x, y + UiTheme.S(54f), width, UiTheme.S(22f)), presets[current].Summary + "  " + PartNames(me, true),
                        UiTheme.Small, UiTheme.Muted);
                    break;
                }
                case ArenaBuildMode.Normalized:
                {
                    float buttonWidth = UiTheme.S(220f);
                    if (UiWidgets.Button(nav, new Rect(x, y, buttonWidth, UiTheme.S(48f)), "Edit build")) editingBuild = true;
                    UiTheme.Label(new Rect(x + buttonWidth + UiTheme.S(16f), y, width - buttonWidth - UiTheme.S(16f), UiTheme.S(48f)),
                        Meter(me), MiddleLeft(UiTheme.Small), UiTheme.Text);
                    UiTheme.Label(new Rect(x, y + UiTheme.S(54f), width, UiTheme.S(22f)), PartNames(me, false), UiTheme.Small, UiTheme.Muted);
                    break;
                }
                default:
                    UiTheme.Label(new Rect(x, y, width, UiTheme.S(22f)), "You draft one special part after each round.", UiTheme.Small, UiTheme.Muted);
                    break;
            }
        }

        private static string[] PresetNames(SpeciesId species)
        {
            if (presetNames.TryGetValue(species, out string[] names)) return names;
            IReadOnlyList<ArenaPreset> presets = ArenaPresets.For(species);
            names = new string[presets.Count];
            for (int i = 0; i < names.Length; i++) names[i] = presets[i].Name;
            presetNames[species] = names;
            return names;
        }

        /// <summary>The non-default parts this player wears, or a note that they are all defaults.</summary>
        private static string PartNames(ArenaPlayerView me, bool brief)
        {
            string names = "";
            for (int i = 0; i < me.Build.Length; i++)
            {
                CatalogPart part = PartCatalog.Get(me.Build[i]);
                if (part == null || part == PartCatalog.GetDefault(me.Species, part.Slot)) continue;
                names += (names.Length > 0 ? ", " : "") + part.Name;
            }
            if (names.Length == 0) return brief ? "" : "All default parts.";
            return brief ? "(" + names + ")" : names;
        }

        private static string Meter(ArenaPlayerView me)
        {
            PartBuild build = ArenaMatch.NormalizedBuild(me.Species, me.Build).Build;
            return "Complexity  " + build.TotalComplexity + "/" + PartsEvolutionRules.ComplexityBudget +
                   "      Foreign parts  " + build.ForeignCount + "/" + PartsEvolutionRules.MaxForeignParts;
        }

        /// <summary>Normalized mode: one row per slot with the worn part and arrows that step through every part that keeps the build legal.</summary>
        private void DrawBuildEditor()
        {
            UiTheme.Dim(0.55f);
            ArenaPlayerView me = director.Me;
            if (me == null) return;
            Rect panel = CentrePanel(UiTheme.S(820f), UiTheme.S(720f));
            float pad = UiTheme.S(32f);
            float x = panel.x + pad;
            float y = panel.y + pad;
            float inner = panel.width - pad * 2f;

            GUI.Label(new Rect(x, y, inner, UiTheme.S(20f)), "NORMALIZED BUILD  ·  " + SpeciesName(me.Species).ToUpperInvariant(), UiTheme.Eyebrow);
            y += UiTheme.S(26f);
            GUI.Label(new Rect(x, y, inner, UiTheme.S(40f)), "Your arena build", UiTheme.Heading);
            y += UiTheme.S(44f);
            UiTheme.Label(new Rect(x, y, inner, UiTheme.S(24f)), Meter(me), UiTheme.Body, UiTheme.Text);
            y += UiTheme.S(34f);
            UiTheme.Divider(x, y, inner);
            y += UiTheme.S(14f);

            float rowHeight = UiTheme.S(72f);
            float arrow = UiTheme.S(48f);
            for (int s = 0; s < PartCatalog.SlotCount; s++)
            {
                var slot = (PartSlot)s;
                CatalogPart worn = s < me.Build.Length ? PartCatalog.Get(me.Build[s]) : null;
                if (worn == null) worn = PartCatalog.GetDefault(me.Species, slot);
                GUI.Label(new Rect(x, y + UiTheme.S(4f), UiTheme.S(150f), UiTheme.S(20f)), SlotNames[s].ToUpperInvariant(), UiTheme.Eyebrow);
                float nameX = x + UiTheme.S(150f) + arrow + UiTheme.S(10f);
                float nameWidth = inner - UiTheme.S(150f) - (arrow + UiTheme.S(10f)) * 2f;
                if (UiWidgets.Button(nav, new Rect(x + UiTheme.S(150f), y, arrow, arrow), "<")) Step(me, slot, -1);
                if (UiWidgets.Button(nav, new Rect(nameX + nameWidth + UiTheme.S(10f), y, arrow, arrow), ">")) Step(me, slot, 1);
                string foreign = worn.IsForeignOn(me.Species) ? "   ·   " + SpeciesName(worn.SourceSpecies) + " part" : "";
                string cost = worn.IsDefault ? "" : "   ·   Cx " + worn.ComplexityOn(me.Species);
                UiTheme.Label(new Rect(nameX, y, nameWidth, UiTheme.S(26f)), worn.Name + foreign + cost, UiTheme.Body, UiTheme.Text);
                UiTheme.Label(new Rect(nameX, y + UiTheme.S(26f), nameWidth, UiTheme.S(40f)),
                    "+ " + worn.AbilitySummary + "    – " + worn.TradeOffSummary, Wrap(UiTheme.Small), UiTheme.Muted);
                y += rowHeight;
            }

            float buttonHeight = UiTheme.S(50f);
            float by = panel.yMax - pad - buttonHeight;
            if (UiWidgets.Button(nav, new Rect(x, by, UiTheme.S(240f), buttonHeight), "Reset to Default"))
                director.SetLoadout(System.Array.Empty<string>());
            if (UiWidgets.Button(nav, new Rect(panel.xMax - pad - UiTheme.S(220f), by, UiTheme.S(220f), buttonHeight), "Done", true, true))
                editingBuild = false;
        }

        /// <summary>Swaps the part in <paramref name="slot"/> for the next one (in <paramref name="direction"/>) that keeps the build legal.</summary>
        private void Step(ArenaPlayerView me, PartSlot slot, int direction)
        {
            PartCatalog.CopyFitting(me.Species, slot, fitting);
            if (fitting.Count == 0) return;
            string wornId = (int)slot < me.Build.Length ? me.Build[(int)slot] : "";
            int current = 0;
            for (int i = 0; i < fitting.Count; i++)
                if (fitting[i].Id == wornId) current = i;
            for (int k = 1; k < fitting.Count; k++)
            {
                int index = ((current + direction * k) % fitting.Count + fitting.Count) % fitting.Count;
                requested.Clear();
                for (int i = 0; i < me.Build.Length; i++)
                    if (i != (int)slot) requested.Add(me.Build[i]);
                requested.Add(fitting[index].Id);
                if (!ArenaMatch.NormalizedBuild(me.Species, requested).IsValid) continue;
                director.SetLoadout(requested);
                return;
            }
        }

        // ---------- Pick ----------

        private void DrawPick()
        {
            UiTheme.Dim(0.55f);
            ArenaPlayerView me = director.Me;
            if (me == null) return;
            string[] offer = me.Offer;
            float cardWidth = UiTheme.S(300f);
            float gap = UiTheme.S(18f);
            int count = Mathf.Max(1, offer.Length);
            float rowWidth = count * cardWidth + (count - 1) * gap;
            float cardHeight = UiTheme.S(330f);
            float x = (Screen.width - rowWidth) * 0.5f;
            float y = Mathf.Max(UiTheme.S(150f), (Screen.height - cardHeight) * 0.5f);

            GUI.Label(new Rect(x, y - UiTheme.S(104f), rowWidth, UiTheme.S(20f)),
                me.LostLastRound ? "CATCH-UP PICK  ·  ONE EXTRA CHOICE" : "PICK A PART", UiTheme.Eyebrow);
            GUI.Label(new Rect(x, y - UiTheme.S(80f), rowWidth, UiTheme.S(40f)), "Round " + (View.Round + 1) + " build", UiTheme.Heading);
            UiTheme.Label(new Rect(x, y - UiTheme.S(76f), rowWidth, UiTheme.S(40f)), Mathf.CeilToInt(View.PhaseRemaining) + "s",
                Right(UiTheme.Heading), View.PhaseRemaining <= 5f ? UiTheme.Danger : UiTheme.Accent);
            GUI.Label(new Rect(x, y - UiTheme.S(34f), rowWidth, UiTheme.S(24f)),
                me.HasPicked ? "Locked in. Waiting for the others." : "One part per slot: a new part replaces the one you wear. Keys 1 to " + offer.Length + " pick too.",
                UiTheme.Muted16);

            for (int i = 0; i < offer.Length; i++)
            {
                var card = new Rect(x + i * (cardWidth + gap), y, cardWidth, cardHeight);
                if (PartCard(card, offer[i], me, i) && !me.HasPicked) director.Pick(offer[i]);
            }

            GUI.Label(new Rect(x, y + cardHeight + UiTheme.S(18f), rowWidth, UiTheme.S(24f)),
                "If the timer runs out, a part is picked for you.", UiTheme.Muted16);
        }

        private bool PartCard(Rect card, string partId, ArenaPlayerView me, int index)
        {
            CatalogPart part = PartCatalog.Get(partId);
            if (part == null) return false;
            int id = nav.Item(card);
            bool focused = nav.IsFocused(id) && !me.HasPicked;
            UiTheme.Fill(card, focused ? UiTheme.Hover : UiTheme.PanelSolid, UiTheme.S(12f), focused ? UiTheme.Accent : UiTheme.Line);

            float pad = UiTheme.S(22f);
            float x = card.x + pad;
            float width = card.width - pad * 2f;
            float y = card.y + pad;
            PartLookStyle look = PartLookStyles.For(part.LookId);
            float swatch = UiTheme.S(44f);
            var swatchRect = new Rect(x, y, swatch, swatch);
            UiTheme.Fill(swatchRect, look.Color, swatch * 0.5f, UiTheme.LineStrong);
            UiTheme.Fill(new Rect(swatchRect.center.x - swatch * 0.18f, swatchRect.center.y - swatch * 0.18f, swatch * 0.36f, swatch * 0.36f),
                look.Accent, swatch * 0.18f);
            UiTheme.Label(new Rect(x, y, width, UiTheme.S(20f)), (index + 1).ToString(), UiTheme.SmallRight, UiTheme.Faint);
            GUI.Label(new Rect(x + swatch + UiTheme.S(14f), y + UiTheme.S(2f), width, UiTheme.S(20f)),
                SlotNames[(int)part.Slot].ToUpperInvariant(), UiTheme.Eyebrow);
            GUI.Label(new Rect(x + swatch + UiTheme.S(14f), y + UiTheme.S(18f), width - swatch, UiTheme.S(30f)), part.Name, UiTheme.Subheading);
            y += swatch + UiTheme.S(16f);

            UiTheme.Label(new Rect(x, y, width, UiTheme.S(40f)), part.Look, Wrap(UiTheme.Small), UiTheme.Muted);
            y += UiTheme.S(44f);
            float abilityHeight = UiTheme.Height(Wrap(UiTheme.Small), "+ " + part.AbilitySummary, width);
            UiTheme.Label(new Rect(x, y, width, abilityHeight), "+ " + part.AbilitySummary, Wrap(UiTheme.Small), UiTheme.Text);
            y += abilityHeight + UiTheme.S(6f);
            float tradeHeight = UiTheme.Height(Wrap(UiTheme.Small), "– " + part.TradeOffSummary, width);
            UiTheme.Label(new Rect(x, y, width, tradeHeight), "– " + part.TradeOffSummary, Wrap(UiTheme.Small), UiTheme.Danger);

            string replaces = ReplacedName(me, part.Slot);
            UiTheme.Divider(x, card.yMax - UiTheme.S(52f), width);
            UiTheme.Label(new Rect(x, card.yMax - UiTheme.S(42f), width, UiTheme.S(24f)), "Replaces: " + replaces, UiTheme.Small, UiTheme.Muted);

            bool clicked = nav.Submitted(id);
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && card.Contains(e.mousePosition))
            {
                nav.SetFocus(id);
                e.Use();
                clicked = true;
            }
            return clicked;
        }

        private static string ReplacedName(ArenaPlayerView me, PartSlot slot)
        {
            CatalogPart worn = (int)slot < me.Build.Length ? PartCatalog.Get(me.Build[(int)slot]) : null;
            if (worn == null) worn = PartCatalog.GetDefault(me.Species, slot);
            return worn != null ? worn.Name : "nothing";
        }

        private void PickByNumber()
        {
            ArenaPlayerView me = director.Me;
            Keyboard keyboard = Keyboard.current;
            if (me == null || me.HasPicked || keyboard == null) return;
            int index = keyboard.digit1Key.wasPressedThisFrame ? 0
                : keyboard.digit2Key.wasPressedThisFrame ? 1
                : keyboard.digit3Key.wasPressedThisFrame ? 2
                : keyboard.digit4Key.wasPressedThisFrame ? 3 : -1;
            if (index >= 0 && index < me.Offer.Length) director.Pick(me.Offer[index]);
        }

        // ---------- Feed ----------

        private void DrawFeed()
        {
            var lines = director.Feed;
            float width = UiTheme.S(380f);
            float x = Screen.width - width - UiTheme.S(24f);
            float y = UiTheme.S(24f);
            for (int i = 0; i < lines.Count; i++)
            {
                float age = Time.unscaledTime - lines[i].Time;
                float alpha = Mathf.Clamp01(6f - age);
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                var row = new Rect(x, y, width, UiTheme.S(30f));
                UiTheme.Fill(row, UiTheme.Panel, UiTheme.S(6f));
                UiTheme.Label(new Rect(row.x + UiTheme.S(12f), row.y, row.width - UiTheme.S(24f), row.height), lines[i].Text,
                    MiddleRight(UiTheme.Small), UiTheme.Text);
                GUI.color = old;
                y += UiTheme.S(34f);
            }
        }

        // ---------- Helpers ----------

        private static float LeftMargin => Mathf.Max(UiTheme.S(48f), Screen.width * 0.075f);

        private static Rect CentrePanel(float width, float height)
        {
            width = Mathf.Min(width, Screen.width - UiTheme.S(40f));
            height = Mathf.Min(height, Screen.height - UiTheme.S(40f));
            var rect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            UiWidgets.Panel(rect);
            return rect;
        }

        private static string Clock(float seconds)
        {
            int total = Mathf.CeilToInt(seconds);
            return (total / 60) + ":" + (total % 60).ToString("00");
        }

        private static string SpeciesName(SpeciesId species)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            return definition != null ? definition.Name : species.ToString();
        }

        private enum Variant { Centered, MiddleLeft, MiddleRight, Right, Wrap }

        private static readonly System.Collections.Generic.Dictionary<(GUIStyle, Variant), GUIStyle> styles =
            new System.Collections.Generic.Dictionary<(GUIStyle, Variant), GUIStyle>();

        // Made once per source style and variant, so OnGUI does not allocate a style each frame.
        private static GUIStyle Derived(GUIStyle source, Variant variant)
        {
            if (styles.TryGetValue((source, variant), out GUIStyle style)) return style;
            TextAnchor anchor = variant == Variant.Centered ? TextAnchor.MiddleCenter
                : variant == Variant.MiddleLeft ? TextAnchor.MiddleLeft
                : variant == Variant.MiddleRight ? TextAnchor.MiddleRight
                : variant == Variant.Right ? TextAnchor.UpperRight
                : TextAnchor.UpperLeft;
            style = new GUIStyle(source) { alignment = anchor, wordWrap = variant == Variant.Wrap };
            styles[(source, variant)] = style;
            return style;
        }

        private static GUIStyle Centered(GUIStyle s) => Derived(s, Variant.Centered);
        private static GUIStyle MiddleLeft(GUIStyle s) => Derived(s, Variant.MiddleLeft);
        private static GUIStyle MiddleRight(GUIStyle s) => Derived(s, Variant.MiddleRight);
        private static GUIStyle Right(GUIStyle s) => Derived(s, Variant.Right);
        private static GUIStyle Wrap(GUIStyle s) => Derived(s, Variant.Wrap);
    }
}
