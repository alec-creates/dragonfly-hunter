using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Lives across scene loads and owns the run as a whole: the lineage (generation, banked EP,
    /// body part tiers, mutations, history), rare genes discovered across lineages, the moves
    /// between phases (molt, lay eggs, death), evolution between generations, and saving.
    /// In a scene with a <see cref="LiveMarsh"/> every move happens in place (no scene load); the
    /// nymph and flight sandboxes without one still load the next scene.
    /// Each scene's <see cref="RunState"/> handles moment-to-moment counters. Created automatically
    /// before the first scene loads, so any scene can be played directly. <see cref="Screens"/> decides which
    /// full-screen menu or card is up; UI.RunScreens draws the recap card.
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        public const string NymphScene = "NymphTest";
        public const string AdultScene = "MarshRun";
        public const string MenuScene = "MainMenu";
        public const string ArenaScene = "Arena";

        /// <summary>Genetic memory earned per generation completed when a lineage ends.</summary>
        public const int MemoryPerGeneration = 5;
        /// <summary>The most bonus EP a new lineage can start with.</summary>
        public const int MaxStartingBonus = 50;
        public const int MutationChoices = 3;
        /// <summary>EP cost of a mutation reroll once free clutch rerolls are spent.</summary>
        public const int RerollEpCost = 8;

        private const float FadeSeconds = 0.6f;
        /// <summary>4 skips the snap, so a flyer with the mouse locked to steering never has to free it.</summary>
        private const int FastMoltSkipKeyIndex = 3;

        private static GameSession instance;

        public static GameSession Instance
        {
            get
            {
                if (instance == null) new GameObject("GameSession").AddComponent<GameSession>();
                return instance;
            }
        }

        /// <summary>True once the session exists. Checking this never creates one.</summary>
        public static bool Exists => instance != null;

        private SaveData save;
        private AccountProgressionService account;
        private PartsEvolutionService parts;
        private PartBuild localBuild;
        private LiveMarsh liveMarsh;
        private bool arriveAsAdult;

        /// <summary>Which screen is up (Main Menu, recap, Species Select, Pause, or none). One owner, so screens never overlap.</summary>
        public ScreenFlow Screens { get; } = new ScreenFlow();
        /// <summary>How the save file loaded at launch, for the session log.</summary>
        public SaveLoadResult LastLoad { get; private set; }
        /// <summary>The life that just ended, shown on the recap card until the player continues.</summary>
        public LifeRecap PendingRecap => save.Recap;

        /// <summary>The permanent ecosystem account: Eco-Points and unlocked species. Saved with <see cref="SaveAccount"/>.</summary>
        public AccountProgressionService Account => account ??= new AccountProgressionService(save.Account);
        /// <summary>Eco-Points from the most recent completed life, for the evolution screen.</summary>
        public LifeReward LastLifeReward { get; private set; }

        /// <summary>Writes the save after an account or lineage change, such as unlocking or picking a species.</summary>
        public void SaveAccount() => Persist();

        // ---------- Parts evolution ----------

        /// <summary>Per-species evolution XP and levels, unlocked parts and build checks, over the same saved account.</summary>
        public PartsEvolutionService Parts => parts ??= new PartsEvolutionService(save.Account);

        /// <summary>
        /// The parts the local player's lineage wears on its species: the parts of the Creature Editor build picked as the
        /// run loadout for that species, or else the last slot build chosen for it (the species defaults when none was),
        /// either way checked exactly as the host checks a spawn request (<see cref="BlueprintRunLoadout.Resolve"/>), so the
        /// owner's stats and the build the host replicates match. Gameplay reads stats and abilities from it.
        /// </summary>
        public PartBuild LocalBuild
        {
            get
            {
                if (InArena) return arenaBuild ??= PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly);
                if (localBuild == null || localBuild.Species != Lineage.SpeciesId)
                    localBuild = ResolveLocalBuild(Lineage.SpeciesId);
                return localBuild;
            }
        }

        /// <summary>
        /// The run loadout changed outside the slot screen (a build picked before hatching, or worn from the Creature
        /// Editor): <see cref="LocalBuild"/> reads it again on its next use.
        /// </summary>
        public void RefreshLocalBuild() => localBuild = null;

        private PartBuild ResolveLocalBuild(SpeciesId species)
        {
            var slotIds = new List<string>(PartCatalog.SlotCount);
            Parts.LoadLoadout(Lineage, species).Build.CopyPartIds(slotIds);
            return BlueprintRunLoadout.ResolveWorn(CreatureBuildStore.AtPersistentData(), species, slotIds, UnlockClaim.From(Parts));
        }

        /// <summary>
        /// Situations that hold for the local player right now (dusk, darting, ...), set by gameplay every frame and read by
        /// <see cref="Traits.Get"/> for the build's situational modifiers.
        /// </summary>
        public PartCondition BuildConditions { get; set; }

        /// <summary>
        /// Where lives are played now. Lives scored while this is <see cref="EvolutionXpSource.Arena"/> earn no evolution XP;
        /// an Arena match sets it for its duration. Builds are allowed in both.
        /// </summary>
        public EvolutionXpSource LifeSource { get; set; } = EvolutionXpSource.Marsh;

        // ---------- Arena ----------

        private PartBuild arenaBuild;

        /// <summary>
        /// True while this machine plays an Arena match. The Arena is its own world: the bug wears the match's build (not the
        /// saved loadout), counts as an adult, ignores the marsh lineage's evolution, perks and pending evolution screen,
        /// and nothing it does is saved or scored. Set by the Arena scene for as long as it is loaded.
        /// </summary>
        public bool InArena { get; private set; }

        /// <summary>The Arena scene opened: lives played now earn no evolution XP and the lineage is left alone.</summary>
        public void EnterArena()
        {
            InArena = true;
            arenaBuild = null;
            LifeSource = EvolutionXpSource.Arena;
            CloseMidRunChoice();
            // The arena draws its own lobby and cards: no marsh recap or Species Select holds play here.
            Screens.ShowMainMenu();
            Screens.Play(false, false);
        }

        /// <summary>The build the local bug wears in the current Arena round, as the host replicated it.</summary>
        public void SetArenaBuild(PartBuild build)
        {
            if (InArena) arenaBuild = build;
        }

        /// <summary>The Arena scene is closing: back to the marsh lineage.</summary>
        public void LeaveArena()
        {
            if (!InArena) return;
            InArena = false;
            arenaBuild = null;
            LifeSource = EvolutionXpSource.Marsh;
        }

        /// <summary>What the last scored life added to its species' evolution, for the recap card.</summary>
        public PartsEvolutionReward LastEvolution { get; private set; }

        /// <summary>
        /// The slot screen's Spawn: <paramref name="partIds"/> becomes the lineage's build for its species, checked by
        /// <see cref="PartsEvolutionService.Resolve"/>, and is remembered for that species. Returns what was kept.
        /// </summary>
        public PartBuildResult ChooseBuild(IReadOnlyList<string> partIds)
        {
            PartBuildResult result = Parts.Resolve(Lineage.SpeciesId, partIds);
            PartsEvolutionService.SaveLoadout(Lineage, result.Build);
            localBuild = null;
            Persist();
            return result;
        }

        /// <summary>The scored recap of the most recent life that ended (death or clutch), for the run screens.</summary>
        public LifeScoreBreakdown LastLifeScore { get; private set; }
        /// <summary>The record behind <see cref="LastLifeScore"/>, or null before any life has been scored.</summary>
        public LifeRecord LastLifeRecord { get; private set; }

        /// <summary>
        /// Adds Eco-Points to the permanent account now, such as a kill reward the moment the bite lands, and saves.
        /// </summary>
        public void BankEcoPoints(int points)
        {
            if (points <= 0) return;
            long next = (long)save.Account.EcoPoints + points;
            save.Account.EcoPoints = next > int.MaxValue ? int.MaxValue : (int)next;
            Persist();
        }

        /// <summary>
        /// A life ended and was scored by <see cref="LifeScoreRules"/>: keep it for the recap and bank only
        /// <see cref="LifeScoreBreakdown.BankAtDeath"/> (its kill lines were banked when the bites landed).
        /// </summary>
        public void RecordLifeScore(LifeRecord record, in LifeScoreBreakdown score) =>
            RecordLifeScore(record, score, null);

        /// <summary>
        /// Same, and banks the life's Eco-Points (plus first-time <paramref name="milestonesMet"/>) as evolution XP for the
        /// species it was played as, unless <see cref="LifeSource"/> is the Arena. The recap card gets one progress line.
        /// </summary>
        public void RecordLifeScore(LifeRecord record, in LifeScoreBreakdown score, IReadOnlyList<string> milestonesMet)
        {
            LastLifeRecord = record;
            LastLifeScore = score;
            if (record != null) RecordEvolution(record.Species, score.RecapTotal, milestonesMet);
            if (recapAwaitsScore) FillRecap(record, score);
            if (score.BankAtDeath > 0) BankEcoPoints(score.BankAtDeath);
            else Persist();
        }

        private readonly List<string> newlyUnlocked = new List<string>();

        private void RecordEvolution(SpeciesId species, int ecoPoints, IReadOnlyList<string> milestonesMet)
        {
            LastEvolution = Parts.RecordFinishedLife(species, ecoPoints, LifeSource, newlyUnlocked, milestonesMet);
            evolutionLine = EvolutionLine(LastEvolution, LifeSource, newlyUnlocked);
            // A level-up can unlock parts the saved build asked for: look again next time.
            if (LastEvolution.PartsUnlocked > 0) localBuild = null;
        }

        private string evolutionLine = "";

        /// <summary>"Moth Lv 2: Night Vision Eyes unlocked", or progress toward the next level.</summary>
        private static string EvolutionLine(in PartsEvolutionReward reward, EvolutionXpSource source, List<string> unlocked)
        {
            SpeciesDefinition species = SpeciesCatalog.Get(reward.Species);
            string name = species != null ? species.Name : reward.Species.ToString();
            if (source != EvolutionXpSource.Marsh) return "Arena: no evolution XP";
            string head = name + " Lv " + reward.Level;
            var names = new List<string>();
            for (int i = 0; i < unlocked.Count; i++)
            {
                CatalogPart part = PartCatalog.Get(unlocked[i]);
                // Defaults unlock on a species' first life too; the line names the parts that are new to choose.
                if (part != null && !part.IsDefault) names.Add(part.Name);
            }
            if (names.Count > 0) return head + ": " + string.Join(", ", names) + " unlocked";
            string gain = "+" + reward.XpGained + " XP" + (reward.MilestoneXp > 0 ? " (" + reward.MilestoneXp + " from first milestones)" : "");
            if (reward.Level >= PartsEvolutionRules.MaxLevel) return head + " (max): " + gain;
            return head + ": " + gain + ", " + reward.XpTotal + "/" + PartsEvolutionRules.XpToReach(reward.Level + 1) + " to Lv " + (reward.Level + 1);
        }

        public LineageData Lineage => save.Lineage;
        public int Generation => Lineage.Generation;
        public int EvolutionPoints => Lineage.EvolutionPoints;
        public bool GenerationComplete => Lineage.AwaitingEvolution;
        public bool IsTransitioning { get; private set; }
        public int GeneticMemory => save.GeneticMemory;
        public int BestGeneration => save.BestGeneration;
        public int StartingBonus => Mathf.Min(save.GeneticMemory, MaxStartingBonus);

        /// <summary>The lineage that just died, kept for the summary screen.</summary>
        public LineageData FallenLineage { get; private set; }
        public int MemoryEarned { get; private set; }

        /// <summary>The next generation can hatch once the mutation is picked.</summary>
        public bool CanHatch => GenerationComplete && Lineage.PendingOffer.Count == 0;

        public int MutationRerolls => Lineage.MutationRerolls;
        public bool ChoosingInstar { get; private set; }
        public bool ChoosingEmergence { get; private set; }
        /// <summary>True while an instar or emergence card is up. Gameplay treats this like the evolution screen.</summary>
        public bool MidRunChoiceOpen => ChoosingInstar || ChoosingEmergence;
        public IReadOnlyList<string> MidRunOffer => midRunOffer;
        /// <summary>
        /// The open Mutation Snap after a molt in the live marsh, or null. Unlike <see cref="MidRunChoiceOpen"/> it never
        /// pauses gameplay: the adult keeps flying while the player picks, skips, or lets it time out.
        /// </summary>
        public FastMoltOffer FastMolt => fastMolt != null && fastMolt.IsOpen ? fastMolt : null;
        /// <summary>
        /// True while the local player is an adult: after molting in the live marsh, or anywhere in an
        /// adult-only scene. Emergence perks and the flight HUD key off this.
        /// </summary>
        public bool InAdultStage => InArena || (liveMarsh != null ? liveMarsh.IsAdult : inAdultScene);

        /// <summary>Species of the lineage that died last, so Species Select can offer to keep it. Null before any death.</summary>
        public SpeciesId? PreviousLineageSpecies { get; private set; }

        /// <summary>True while Species Select is open for a new lineage. Holds the pond still like the other menus.</summary>
        public bool ChoosingSpecies => Screens.Current == MenuScreen.SpeciesSelect;

        /// <summary>True when a brand-new lineage in its juvenile stage still has to pick its species.</summary>
        public bool NeedsSpecies => !InAdultStage && !Lineage.SpeciesChosen && Lineage.Generation <= 1;

        /// <summary>Set by the networking layer while this machine is in a shared marsh session.</summary>
        public bool InSharedWorld { get; set; }

        /// <summary>
        /// Death, a recap or Species Select or Main Menu screen, a fade, or a mid-run perk card. Actors should hold
        /// still. The pause menu is not part of this: it stops time or input itself and must stay openable.
        /// </summary>
        public static bool GameplayPaused
        {
            get
            {
                if (RunState.Instance != null && RunState.Instance.IsDead) return true;
                if (!Exists) return false;
                // The marsh lineage's pending evolution and perk cards wait outside the Arena.
                if (Instance.InArena) return Instance.IsTransitioning || Instance.Screens.HoldsGameplay;
                return Instance.GenerationComplete || Instance.IsTransitioning || Instance.MidRunChoiceOpen || Instance.Screens.HoldsGameplay;
            }
        }

        private readonly List<string> midRunOffer = new List<string>(3);
        private FastMoltOffer fastMolt;
        private System.Random fastMoltRandom;
        private bool inAdultScene;
        private bool sceneHooked;
        private bool firstSceneSeen;
        private bool recapAwaitsScore;
        private bool loadoutPickOwed;

        private float fade;
        private string fadeText;
        private GUIStyle big;

        // BeforeSceneLoad so the loaded lineage is ready when the first scene's RunState wakes up.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap() => _ = Instance;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
            LastLoad = SaveSystem.LoadWithReport();
            save = LastLoad.Data;
            if (Lineage.InstarPerkId == null) Lineage.InstarPerkId = "";
            if (Lineage.EmergencePerkId == null) Lineage.EmergencePerkId = "";
            ScrubOwnedFromOffer();
            if (!sceneHooked)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                sceneHooked = true;
            }
        }

        private void Start()
        {
            RefreshAdultScene();
            if (!firstSceneSeen) EnterScene(SceneManager.GetActiveScene().name);
            TryOfferEmergence();
        }

        private void OnDestroy()
        {
            if (instance == this && sceneHooked)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                sceneHooked = false;
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            inAdultScene = scene.name == AdultScene;
            EnterScene(scene.name);
        }

        /// <summary>
        /// The Main Menu scene always shows the Main Menu. Any other scene that is the first one loaded (the Editor playing
        /// the marsh or a sandbox directly) acts as if Play was pressed, so it still runs the recap and Species Select.
        /// </summary>
        private void EnterScene(string sceneName)
        {
            bool first = !firstSceneSeen;
            firstSceneSeen = true;
            if (sceneName == MenuScene)
            {
                Screens.ShowMainMenu();
                return;
            }
            if (!first) return;
            Screens.ShowMainMenu();
            // The Arena has its own lobby: no recap or Species Select from the marsh lineage.
            if (sceneName == ArenaScene) Screens.Play(false, false);
            else Screens.Play(save.Recap.Pending || GenerationComplete, NeedsSpecies);
        }

        private void RefreshAdultScene() => inAdultScene = SceneManager.GetActiveScene().name == AdultScene;

        // ---------- Live marsh ----------

        /// <summary>Called by the scene's <see cref="LiveMarsh"/> as it wakes. Phase changes then happen in place.</summary>
        public void AttachLiveMarsh(LiveMarsh marsh) => liveMarsh = marsh;

        public void DetachLiveMarsh(LiveMarsh marsh)
        {
            if (liveMarsh != marsh) return;
            liveMarsh = null;
            // A quirk belongs to one life in the marsh; the sandbox and the Arena play without one.
            HatchQuirk = null;
            moltBeat = null;
        }

        // ---------- Hatch quirk ----------

        private System.Random quirkRandom;

        /// <summary>This life's rolled <see cref="Core.HatchQuirk"/>, or null outside the live marsh. Read through <see cref="Traits"/>.</summary>
        public HatchQuirk HatchQuirk { get; private set; }

        /// <summary>Counts rolls, so the HUD badge flashes once for each new hatch.</summary>
        public int HatchQuirkRolls { get; private set; }

        private void RollHatchQuirk()
        {
            quirkRandom ??= new System.Random(UnityEngine.Random.Range(int.MinValue, int.MaxValue));
            HatchQuirk = HatchQuirk.Roll(quirkRandom);
            HatchQuirkRolls++;
        }

        /// <summary>True once, after a sandbox molt loaded the marsh: the live marsh then starts with the adult.</summary>
        public bool TakeArriveAsAdult()
        {
            bool arrive = arriveAsAdult;
            arriveAsAdult = false;
            return arrive;
        }

        // ---------- Life progress ----------

        /// <summary>The local player's growth and hunting highlights in the life being played. Not saved: a quit life starts over.</summary>
        public LifeProgress Life { get; } = new LifeProgress();

        /// <summary>A new juvenile hatched in the live marsh: it starts as a Nymph, with its own rolled quirk.</summary>
        public void BeginHatchedLife()
        {
            Life.Reset();
            RollHatchQuirk();
        }

        // ---------- Bloodline ----------

        private BloodlineStore bloodlineStore;
        private BloodlineProgress bloodline;

        /// <summary>Morphs, instinct and bloodline count, kept in their own file so they outlive every lineage. Read on first use.</summary>
        public BloodlineProgress Bloodline
        {
            get
            {
                if (bloodline != null) return bloodline;
                bloodlineStore = BloodlineStore.AtPersistentData();
                return bloodline = bloodlineStore.Load();
            }
        }

        /// <summary>The instinct in play. None in the Arena, where everyone fights on equal terms.</summary>
        public InstinctId ActiveInstinct => InArena ? InstinctId.None : Bloodline.ActiveInstinct;

        public void SaveBloodline()
        {
            BloodlineProgress current = Bloodline; // Opens the store on first use.
            bloodlineStore.Save(current);
        }

        /// <summary>
        /// The life in play finished something worth remembering: its eggs, an extraction, or the apex territory's defense.
        /// Counts once per life and only as an Apex Elder. A death never calls this. <paramref name="unlocked"/> is the new
        /// morph, or null when there was none left to unlock.
        /// </summary>
        public bool TryEarnBloodline(out MorphDefinition unlocked)
        {
            unlocked = null;
            if (InArena || Life.BloodlineEarned) return false;
            if (!Bloodline.CompleteLife(Lineage.SpeciesId, Life.Growth.Stage, out unlocked)) return false;
            Life.MarkBloodlineEarned();
            SaveBloodline();
            return true;
        }

        // ---------- Phase changes ----------

        private MoltTransition moltBeat;

        /// <summary>
        /// The live marsh's metamorphosis beat while it plays, or null. It never pauses or fades: the camera, the chrysalis
        /// and the adult's pop read it, and the stage swaps at its burst.
        /// </summary>
        public MoltTransition MoltBeat => moltBeat;

        /// <summary>Raised the moment the metamorphosis beat bursts, right after the adult stage started (before any camera moves).</summary>
        public event Action MoltBurst;

        /// <summary>Nymph is grown and in the reeds: climb out and become an adult.</summary>
        public void Molt()
        {
            if (IsTransitioning || MidRunChoiceOpen || moltBeat != null) return;
            BankEvolutionPoints();
            Persist();
            if (liveMarsh != null)
            {
                // Online the world keeps moving, so the molt is a short beat in place instead of a fade.
                moltBeat = new MoltTransition();
                return;
            }
            arriveAsAdult = true;
            StartCoroutine(LoadWithFade(AdultScene, "Molting..."));
        }

        /// <summary>
        /// Plays the metamorphosis beat on game time (the offline pause menu holds it). A juvenile that dies or a life that
        /// ends before the burst never molts; after the burst the adult is in play and the beat just finishes.
        /// </summary>
        private void TickMolt()
        {
            if (moltBeat == null) return;
            bool lifeOver = liveMarsh == null || GenerationComplete || RunState.Instance == null || RunState.Instance.IsDead;
            if (!moltBeat.HasBurst && lifeOver)
            {
                moltBeat = null;
                return;
            }
            if (moltBeat.Tick(Time.deltaTime))
            {
                StartAdultStage();
                MoltBurst?.Invoke();
            }
            if (moltBeat.IsDone) moltBeat = null;
        }

        private void StartAdultStage()
        {
            // Stage first: shields and perks per stage are read from it.
            if (liveMarsh != null) liveMarsh.BeginAdult();
            if (RunState.Instance != null) RunState.Instance.BeginStage();
        }

        /// <summary>A new life in the live marsh: fresh run counters, and a juvenile in the lineage's habitat.</summary>
        private void StartJuvenileStage()
        {
            if (liveMarsh != null) liveMarsh.BeginJuvenile();
            if (RunState.Instance != null) RunState.Instance.BeginNewLife();
            if (TakeLoadoutPick()) Screens.ShowSpeciesSelect();
        }

        /// <summary>
        /// Play on the main menu. A pending recap comes first; then Species Select and its loadout page open every time,
        /// with the species and build played last focused, so a run never starts locked into the last pick but keeping
        /// it is still two clicks. After a recap the pick opens with the life that follows it.
        /// </summary>
        public void PlayFromMenu()
        {
            bool recap = save.Recap.Pending || GenerationComplete;
            loadoutPickOwed = recap;
            Screens.Play(recap, true);
        }

        // A new juvenile opens Species Select when its lineage has no species yet, or when Play promised the pick.
        private bool TakeLoadoutPick()
        {
            bool owed = loadoutPickOwed;
            loadoutPickOwed = false;
            return NeedsSpecies || owed;
        }

        /// <summary>
        /// Eggs laid in the better pond: bank EP (plus any clutch bonus), roll the mutation offer, open the evolution screen.
        /// </summary>
        public void CompleteGeneration(int clutchBonusEp = 0, int clutchRerolls = 0) =>
            CompleteGeneration(new LifeCompletion(Lineage.SpeciesId, true, 1, 0), clutchBonusEp, clutchRerolls);

        /// <summary>
        /// Eggs laid, with the species' own account of the life (a moth's milestones and clutch, from its
        /// <see cref="MothLifeTracker"/>), which the account banks instead of the plain "goal met" record.
        /// </summary>
        public void CompleteGeneration(in LifeCompletion completion, int clutchBonusEp = 0, int clutchRerolls = 0)
        {
            if (GenerationComplete) return;
            TryEarnBloodline(out _);
            BeginRecap(false, "");
            if (clutchBonusEp > 0 && RunState.Instance != null) RunState.Instance.AddEvolutionPoints(clutchBonusEp);
            BankEvolutionPoints();
            if (clutchRerolls > 0) Lineage.MutationRerolls += clutchRerolls;
            Lineage.AwaitingEvolution = true;
            Lineage.PartsBoughtThisGeneration = "";
            Lineage.PendingOffer = RollMutationOffer();
            if (Generation > save.BestGeneration) save.BestGeneration = Generation;
            // Laying eggs completes this life's goal, credited to the lineage's species. Abdomen parts add eggs to the clutch.
            LastLifeReward = Account.RecordLifeCompleted(PartsEvolutionRules.WithExtraEggs(completion, LocalBuild), null);
            Persist();
        }

        public void NextGeneration()
        {
            if (IsTransitioning || !CanHatch) return;
            LastLifeRecord = null;
            Life.Reset();
            RecordGeneration();
            Lineage.AwaitingEvolution = false;
            Lineage.Generation++;
            ClearMidRunPerks();
            Persist();
            string text = $"Generation {Generation} hatches";
            if (liveMarsh != null) StartCoroutine(FadeInPlace(text, StartJuvenileStage));
            else StartCoroutine(LoadWithFade(NymphScene, text));
        }

        /// <summary>Called by RunState when the player dies. Ends the lineage and banks genetic memory.</summary>
        public void OnPlayerDied()
        {
            // Before the lineage is replaced, so the card names the generation that ended.
            BeginRecap(true, RunState.Instance != null ? RunState.Instance.DeathCause : "");
            BankEvolutionPoints();
            FallenLineage = Lineage;
            PreviousLineageSpecies = Lineage.SpeciesId;
            LineageEnd.Apply(save, MemoryPerGeneration, MaxStartingBonus, out int memoryEarned);
            MemoryEarned = memoryEarned;
            localBuild = null;
            CloseMidRunChoice();
            Persist();
        }

        /// <summary>Start over at generation 1 after a death.</summary>
        public void NewLineage()
        {
            if (IsTransitioning) return;
            FallenLineage = null;
            LastLifeRecord = null;
            Life.Reset();
            if (liveMarsh != null) StartCoroutine(FadeInPlace("A new lineage begins", StartJuvenileStage));
            else StartCoroutine(LoadWithFade(NymphScene, "A new lineage begins"));
        }

        // ---------- Recap ----------

        /// <summary>A life ended: remember its summary (also saved, so quitting keeps it) and put the recap card up.</summary>
        private void BeginRecap(bool lineageEnded, string cause)
        {
            save.Recap = new LifeRecap { Pending = true, LineageEnded = lineageEnded, Generation = Generation, Cause = cause ?? "" };
            Life.WriteTo(save.Recap, Lineage.SpeciesId);
            recapAwaitsScore = LastLifeRecord == null;
            if (!recapAwaitsScore) FillRecap(LastLifeRecord, LastLifeScore);
            Screens.ShowRecap();
        }

        // The life is scored a moment after it ends, from LocalCombat, so the recap is filled by whichever comes second.
        // A recap loaded from the save is already complete and is never overwritten by a later, unrelated score.
        private void FillRecap(LifeRecord record, in LifeScoreBreakdown score)
        {
            recapAwaitsScore = false;
            LifeRecap recap = save.Recap;
            recap.EcoPoints = score.RecapTotal;
            recap.SecondsAlive = Mathf.FloorToInt(record.SecondsAlive);
            recap.Hunts = record.NpcPreyEaten + record.PlayerPreyEaten + record.PvpKills;
            recap.Progress = evolutionLine;
        }

        /// <summary>
        /// Continue on the recap card: a dead lineage starts over, and a finished generation hatches the next one.
        /// Species Select follows when the new juvenile's lineage still needs a species.
        /// </summary>
        public void ContinueFromRecap()
        {
            if (IsTransitioning || !Screens.ContinueRecap()) return;
            bool lineageEnded = save.Recap.LineageEnded;
            save.Recap.Pending = false;
            Persist();
            if (lineageEnded || !GenerationComplete)
            {
                NewLineage();
                return;
            }
            // The recap card offers no mutation pick, so the unused offer is dropped to let the next generation hatch.
            Lineage.PendingOffer.Clear();
            NextGeneration();
        }

        // ---------- Evolution ----------

        public int NextTierCost(BodyPart part)
        {
            int tier = Lineage.TierOf(part);
            return tier >= EvolutionCatalog.MaxTier ? -1 : EvolutionCatalog.GetPart(part).TierCosts[tier];
        }

        public bool TryBuyPart(BodyPart part)
        {
            if (!GenerationComplete) return false;
            int cost = NextTierCost(part);
            if (cost < 0 || Lineage.EvolutionPoints < cost) return false;

            Lineage.EvolutionPoints -= cost;
            Lineage.PartTiers[(int)part]++;
            string bought = $"{EvolutionCatalog.GetPart(part).Name} {Roman(Lineage.TierOf(part))}";
            Lineage.PartsBoughtThisGeneration = string.IsNullOrEmpty(Lineage.PartsBoughtThisGeneration)
                ? bought
                : Lineage.PartsBoughtThisGeneration + ", " + bought;
            Persist();
            return true;
        }

        public void PickMutation(string id)
        {
            if (!GenerationComplete || !Lineage.PendingOffer.Contains(id)) return;
            if (!IsInMutationPool(id)) return;
            Lineage.Mutations.Add(id);
            Lineage.PendingOffer.Clear();
            Persist();
        }

        public bool CanRerollMutations =>
            GenerationComplete && Lineage.PendingOffer.Count > 0 && RerollWouldChange
            && (Lineage.MutationRerolls > 0 || Lineage.EvolutionPoints >= RerollEpCost);

        /// <summary>Spend a clutch reroll, or EP, to replace the current 1-of-3. Owned and still-locked rare mutations stay out of the pool.</summary>
        public bool TryRerollMutations()
        {
            if (!CanRerollMutations) return false;
            if (Lineage.MutationRerolls > 0) Lineage.MutationRerolls--;
            else Lineage.EvolutionPoints -= RerollEpCost;
            Lineage.PendingOffer = RollMutationOffer();
            Persist();
            return true;
        }

        // ---------- Rare genes ----------

        /// <summary>
        /// Raised when a rare prey is caught. Repeats set <see cref="GeneDiscovery.IsFirstDiscovery"/> false
        /// so the toast can shrink. The gene is already saved when the flag is true.
        /// </summary>
        public event Action<GeneDiscovery> OnGeneDiscovered;

        public int TotalUnlockableGenes => EvolutionCatalog.UnlockableCount;

        public int UnlockedGeneCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < EvolutionCatalog.Mutations.Length; i++)
                {
                    MutationDefinition mutation = EvolutionCatalog.Mutations[i];
                    if (mutation.RequiresUnlock && IsGeneUnlocked(mutation.Id)) count++;
                }
                return count;
            }
        }

        public bool IsGeneUnlocked(string mutationId)
        {
            if (string.IsNullOrEmpty(mutationId) || save.UnlockedGenes == null) return false;
            for (int i = 0; i < save.UnlockedGenes.Count; i++)
                if (save.UnlockedGenes[i] == mutationId) return true;
            return false;
        }

        /// <summary>
        /// Records a rare gene for every future lineage. Returns true only the first time this id is discovered.
        /// Unknown ids and ordinary mutations are ignored.
        /// </summary>
        public bool UnlockGene(string mutationId)
        {
            if (string.IsNullOrEmpty(mutationId)) return false;
            MutationDefinition mutation = EvolutionCatalog.GetMutation(mutationId);
            if (mutation == null || !mutation.RequiresUnlock) return false;
            if (IsGeneUnlocked(mutationId)) return false;

            if (save.UnlockedGenes == null) save.UnlockedGenes = new List<string>();
            save.UnlockedGenes.Add(mutationId);
            Persist();
            return true;
        }

        // ---------- Extraction ----------

        /// <summary>
        /// Set by the marsh's extraction glue while this run has extraction zones: rare prey then fill the abdomen with
        /// Gene Samples instead of unlocking genes on the spot.
        /// </summary>
        public bool CarriesGeneSamples { get; set; }

        /// <summary>
        /// The player held an extraction zone to the end: bank <paramref name="samples"/> into the Gene Vault (their EP
        /// with them), end the run as a finished generation, and fill the recap with the extraction. Returns null when a
        /// run end is already under way.
        /// </summary>
        public GeneBankResult Extract(ExtractionZoneKind zone, IReadOnlyList<GeneSample> samples)
        {
            if (GenerationComplete || IsTransitioning) return null;
            GeneBankResult bank = GeneVault.Bank(save, samples);
            CompleteGeneration(bank.BonusEp);
            LifeRecap recap = save.Recap;
            recap.Extracted = true;
            recap.ExtractedVia = ExtractionZoneRules.Name(zone);
            recap.SamplesBanked = bank.Banked;
            recap.NewGenes = string.Join(", ", bank.NewGeneNames);
            Persist();
            for (int i = 0; i < bank.Discoveries.Count; i++) RaiseGeneDiscovered(bank.Discoveries[i]);
            return bank;
        }

        /// <summary>RarePreyGene calls this after a catch. Listeners draw the discovery toast.</summary>
        public void RaiseGeneDiscovered(GeneDiscovery discovery) => OnGeneDiscovered?.Invoke(discovery);

        // ---------- Mid-run perks ----------

        /// <summary>
        /// Halfway nymph growth. Pauses like the evolution screen until one temporary perk is picked. Not in the live marsh,
        /// where the feeding frenzy runs straight through (<see cref="JuvenilePacing.PausesForInstar"/>).
        /// </summary>
        public void OfferInstar()
        {
            if (!JuvenilePacing.PausesForInstar(liveMarsh != null)) return;
            if (Lineage.InstarChosen || ChoosingInstar || ChoosingEmergence) return;
            if (IsTransitioning || GenerationComplete || InAdultStage) return;
            if (RunState.Instance != null && RunState.Instance.IsDead) return;
            MidRunPerks.FillOffer(MidRunPerks.Slot.Instar, midRunOffer);
            if (midRunOffer.Count == 0) return;
            ChoosingInstar = true;
            UnlockCursor();
        }

        public void PickMidRunPerk(string id)
        {
            if (string.IsNullOrEmpty(id) || !midRunOffer.Contains(id)) return;
            if (ChoosingInstar)
            {
                Lineage.InstarPerkId = id;
                Lineage.InstarChosen = true;
                ChoosingInstar = false;
            }
            else if (ChoosingEmergence)
            {
                Lineage.EmergencePerkId = id;
                Lineage.EmergenceChosen = true;
                ChoosingEmergence = false;
            }
            else
            {
                return;
            }
            Persist();
        }

        /// <summary>Takes card <paramref name="index"/> of the open Mutation Snap. Its perk applies at once.</summary>
        public void PickFastMolt(int index)
        {
            if (fastMolt != null && fastMolt.Pick(index)) ResolveFastMolt();
        }

        /// <summary>Closes the open Mutation Snap with no perk.</summary>
        public void SkipFastMolt()
        {
            if (fastMolt != null && fastMolt.Skip()) ResolveFastMolt();
        }

        private void ResolveFastMolt()
        {
            fastMolt.ApplyTo(Lineage);
            fastMolt = null;
            Persist();
        }

        /// <summary>
        /// Counts the open Mutation Snap down (game time, so the offline pause menu holds it) and closes it if the life
        /// moved on under it. Timing out resolves with no perk, so an online player is never left waiting on it.
        /// </summary>
        private void TickFastMolt()
        {
            if (fastMolt == null) return;
            bool lifeMovedOn = GenerationComplete || !InAdultStage || RunState.Instance == null || RunState.Instance.IsDead;
            if (lifeMovedOn) fastMolt.Skip();
            else fastMolt.Tick(Time.deltaTime);
            if (!fastMolt.IsOpen) ResolveFastMolt();
        }

        /// <summary>Writes this generation into the history. Called when hatching so late part purchases count.</summary>
        private void RecordGeneration()
        {
            string mutation = Lineage.Mutations.Count > 0 ? Lineage.Mutations[Lineage.Mutations.Count - 1] : null;
            Lineage.History.Add(new GenerationRecord
            {
                Generation = Lineage.Generation,
                MutationId = mutation,
                PartsBought = Lineage.PartsBoughtThisGeneration,
            });
        }

        private bool RerollWouldChange => CountUnownedMutations() > Lineage.PendingOffer.Count;

        private int CountUnownedMutations()
        {
            int count = 0;
            for (int i = 0; i < EvolutionCatalog.Mutations.Length; i++)
                if (IsInMutationPool(EvolutionCatalog.Mutations[i].Id)) count++;
            return count;
        }

        private void ScrubOwnedFromOffer()
        {
            List<string> offer = Lineage.PendingOffer;
            if (offer == null) return;
            for (int i = offer.Count - 1; i >= 0; i--)
            {
                // Drop owned cards, unknown ids, and rare genes this save has not discovered yet.
                if (!IsInMutationPool(offer[i])) offer.RemoveAt(i);
            }
        }

        private bool IsInMutationPool(string id)
        {
            if (string.IsNullOrEmpty(id) || OwnsMutation(id)) return false;
            MutationDefinition mutation = EvolutionCatalog.GetMutation(id);
            if (mutation == null) return false;
            return !mutation.RequiresUnlock || IsGeneUnlocked(id);
        }

        private bool OwnsMutation(string id)
        {
            for (int i = 0; i < Lineage.Mutations.Count; i++)
                if (Lineage.Mutations[i] == id) return true;
            return false;
        }

        private List<string> RollMutationOffer()
        {
            var pool = new List<string>();
            for (int i = 0; i < EvolutionCatalog.Mutations.Length; i++)
            {
                string id = EvolutionCatalog.Mutations[i].Id;
                if (IsInMutationPool(id)) pool.Add(id);
            }

            var offer = new List<string>();
            for (int i = 0; i < MutationChoices && pool.Count > 0; i++)
            {
                int pick = UnityEngine.Random.Range(0, pool.Count);
                offer.Add(pool[pick]);
                pool.RemoveAt(pick);
            }
            return offer;
        }

        private void ClearMidRunPerks()
        {
            Lineage.InstarChosen = false;
            Lineage.InstarPerkId = "";
            Lineage.EmergenceChosen = false;
            Lineage.EmergencePerkId = "";
            CloseMidRunChoice();
        }

        private void CloseMidRunChoice()
        {
            ChoosingInstar = false;
            ChoosingEmergence = false;
            midRunOffer.Clear();
            fastMolt = null;
        }

        private void TryOfferEmergence()
        {
            if (InArena || Lineage.EmergenceChosen || ChoosingEmergence || ChoosingInstar || fastMolt != null || moltBeat != null) return;
            if (IsTransitioning || GenerationComplete || !InAdultStage) return;
            if (RunState.Instance == null || RunState.Instance.IsDead) return;
            if (liveMarsh != null)
            {
                // The live marsh may be online: the snap runs beside play instead of holding everyone on a card.
                fastMoltRandom ??= new System.Random(UnityEngine.Random.Range(int.MinValue, int.MaxValue));
                fastMolt = FastMoltOffer.Roll(fastMoltRandom);
                if (!fastMolt.IsOpen) ResolveFastMolt();
                return;
            }
            MidRunPerks.FillOffer(MidRunPerks.Slot.Emergence, midRunOffer);
            if (midRunOffer.Count == 0)
            {
                Lineage.EmergenceChosen = true;
                return;
            }
            ChoosingEmergence = true;
            UnlockCursor();
        }

        private void PickMidRunByKey()
        {
            bool snapOpen = FastMolt != null;
            if ((!MidRunChoiceOpen && !snapOpen) || IsTransitioning || Keyboard.current == null) return;
            // The snap sits behind any full-screen menu (pause included) and takes no keys there.
            if (snapOpen && !MidRunChoiceOpen && Screens.Current != MenuScreen.None) return;
            int index = -1;
            if (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame) index = 0;
            else if (Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame) index = 1;
            else if (Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame) index = 2;
            else if (snapOpen && (Keyboard.current.digit4Key.wasPressedThisFrame || Keyboard.current.numpad4Key.wasPressedThisFrame)) index = FastMoltSkipKeyIndex;
            if (index < 0) return;
            if (MidRunChoiceOpen)
            {
                if (index < midRunOffer.Count) PickMidRunPerk(midRunOffer[index]);
            }
            else if (index == FastMoltSkipKeyIndex)
            {
                SkipFastMolt();
            }
            else
            {
                PickFastMolt(index);
            }
        }

        private static void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public static string Roman(int n) => n switch { 1 => "I", 2 => "II", 3 => "III", _ => n.ToString() };

        // ---------- Saving ----------

        private void BankEvolutionPoints()
        {
            if (RunState.Instance != null) Lineage.EvolutionPoints = RunState.Instance.EvolutionPoints;
        }

        private void Persist() => SaveSystem.Save(save);

        /// <summary>Wipes the whole lineage save, including genetic memory and discovered genes. The bloodline has its own file and stays. Used by the editor menu.</summary>
        public void ResetAllProgress()
        {
            save = new SaveData();
            account = null;
            parts = null;
            localBuild = null;
            FallenLineage = null;
            LastLifeRecord = null;
            Life.Reset();
            CloseMidRunChoice();
            Persist();
            // The cleared save has no recap to show, and its new lineage needs a species.
            Screens.ContinueRecap();
            if (NeedsSpecies) Screens.ShowSpeciesSelect();
        }

        private void Update()
        {
            TickMolt();
            TryOfferEmergence();
            PickMidRunByKey();
            TickFastMolt();

            if (IsTransitioning || MidRunChoiceOpen || !CommonInput.RestartPressed) return;
            if (Screens.Current == MenuScreen.Recap) ContinueFromRecap();
        }

        // ---------- Fades ----------

        /// <summary>Fades out, loads the scene, and fades back in. Only for scenes without a live marsh.</summary>
        private IEnumerator LoadWithFade(string scene, string text)
        {
            yield return FadeOut(text);
            AsyncOperation load = SceneManager.LoadSceneAsync(scene);
            while (load != null && !load.isDone) yield return null;
            inAdultScene = scene == AdultScene;
            if (TakeLoadoutPick()) Screens.ShowSpeciesSelect();
            yield return FadeIn();
        }

        /// <summary>Fades out, changes the stage in the live marsh (no load, so an online session carries on), fades in.</summary>
        private IEnumerator FadeInPlace(string text, Action change) => FadeInPlace(text, change, FadeSeconds, 0.5f);

        private IEnumerator FadeInPlace(string text, Action change, float seconds, float hold)
        {
            yield return FadeOut(text, seconds);
            change();
            yield return FadeIn(seconds, hold);
        }

        private IEnumerator FadeOut(string text, float seconds = FadeSeconds)
        {
            IsTransitioning = true;
            fadeText = text;
            Time.timeScale = 1f;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                fade = t / seconds;
                yield return null;
            }
            fade = 1f;
        }

        private IEnumerator FadeIn(float seconds = FadeSeconds, float hold = 0.5f)
        {
            if (hold > 0f) yield return new WaitForSecondsRealtime(hold);
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                fade = 1f - t / seconds;
                yield return null;
            }
            fade = 0f;
            fadeText = null;
            IsTransitioning = false;
        }

        private void OnGUI()
        {
            if (fade <= 0f) return;

            // Lowest depth draws on top of every other OnGUI.
            GUI.depth = -100;
            big ??= new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            if (!string.IsNullOrEmpty(fadeText))
            {
                GUI.color = new Color(1f, 1f, 1f, fade);
                GUI.Label(new Rect(0, Screen.height * 0.4f, Screen.width, 60), fadeText, big);
            }
            GUI.color = old;
        }
    }
}
