using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The one live scene where a whole life happens: a new life starts as a juvenile in its species'
    /// <see cref="HabitatZone"/> (the dragonfly nymph underwater in the birth pond), and molting turns it into the
    /// adult in place, right above where the juvenile climbed out. Death and hatching start the next juvenile here
    /// too, so nothing loads a scene and an online session carries on.
    /// Owns which local body, camera and HUD are switched on for the current stage. Each playable species has its
    /// own pair of bodies (<see cref="SpeciesBodies"/>): only the lineage's species is ever switched on. Bodies are
    /// plain GameObjects with an <see cref="ILifeBody"/>, so this stays free of nymph and adult gameplay code. The networking layer
    /// listens to <see cref="StageStarted"/> to spawn or remove this player's shared adult, and sets
    /// <see cref="LocalAdultSuppressed"/> while a networked adult stands in for the local one.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public class LiveMarsh : MonoBehaviour
    {
        /// <summary>One playable species' local bodies and the cameras and HUDs each of its stages uses.</summary>
        [Serializable]
        public class SpeciesBodies
        {
            public SpeciesId species = SpeciesId.Dragonfly;
            [Tooltip("The juvenile this machine plays first, such as the dragonfly nymph or the moth larva.")]
            public GameObject juvenileBody;
            [Tooltip("The adult this machine flies when no online session supplies one.")]
            public GameObject adultBody;
            [Tooltip("Objects that belong to the local adult, such as its lead marker. On exactly when the adult is.")]
            public GameObject[] adultExtras = new GameObject[0];
            [Tooltip("Cameras and HUDs for the juvenile stage, such as the top-down camera and nymph HUD.")]
            public Behaviour[] juvenileOnly = new Behaviour[0];
            [Tooltip("Cameras and HUDs for the adult stage, such as the chase camera and flight HUD.")]
            public Behaviour[] adultOnly = new Behaviour[0];
            [Tooltip("HUDs and helpers for the whole life of this species, such as the moth HUD.")]
            public Behaviour[] bothStages = new Behaviour[0];
            [Tooltip("How high above the top of the juvenile's zone the adult appears after molting.")]
            public float emergenceHeight = 3f;

            [NonSerialized] public ILifeBody juvenileLife;
            [NonSerialized] public ILifeBody adultLife;
        }

        [Tooltip("Every playable species' bodies. The first entry is the fallback for a species with none.")]
        [SerializeField] private SpeciesBodies[] species = new SpeciesBodies[0];

        [Header("Habitats")]
        [SerializeField] private HabitatZone[] habitats = new HabitatZone[0];
        [Tooltip("Keeps a new juvenile this far from the zone's walls.")]
        [SerializeField] private float startMargin = 3f;

        private SpeciesBodies current;
        private HabitatZone currentZone;
        private bool localAdultSuppressed;
        private Vector3 emergencePosition;
        private Quaternion emergenceRotation = Quaternion.identity;
        private bool started;

        /// <summary>The local player's stage: <see cref="LifeStageId.Adult"/> after molting, otherwise its juvenile stage.</summary>
        public LifeStageId Stage { get; private set; } = LifeStageId.Nymph;
        public bool IsAdult => Stage == LifeStageId.Adult;

        /// <summary>The species whose bodies are in play.</summary>
        public SpeciesId CurrentSpecies => current != null ? current.species : SpeciesId.Dragonfly;

        /// <summary>The local juvenile and adult bodies of the species in play.</summary>
        public GameObject ActiveJuvenileBody => current != null ? current.juvenileBody : null;
        public GameObject ActiveAdultBody => current != null ? current.adultBody : null;

        /// <summary>Every habitat in the marsh, placeholders included. NPC spawns pick from these.</summary>
        public HabitatZone[] Habitats => habitats;

        /// <summary>
        /// Moves the point a new adult appears at somewhere safe, or null to keep it. Takes where the juvenile was and
        /// where the adult would appear. A generated marsh sets this so an adult coming up from the nymph pond under the
        /// ground starts on a player start instead of wherever happens to be above.
        /// </summary>
        public Func<Vector3, Vector3, Vector3> AdjustAdultStart { get; set; }

        /// <summary>Raised after a stage starts: a new juvenile (any new life) or the adult (molt).</summary>
        public event Action<LifeStageId> StageStarted;

        /// <summary>
        /// True while an online session's networked adult stands in for the local one. The local adult then stays
        /// off even in the adult stage; it comes back when the session ends.
        /// </summary>
        public bool LocalAdultSuppressed
        {
            get => localAdultSuppressed;
            set
            {
                if (localAdultSuppressed == value) return;
                localAdultSuppressed = value;
                ApplyStage();
            }
        }

        /// <summary>Where this player's adult is, or appears when it molts: the local adult's spot, or the emergence point.</summary>
        public Vector3 AdultPosition
        {
            get
            {
                GameObject adult = ActiveAdultBody;
                return IsAdult && adult != null && adult.activeInHierarchy ? adult.transform.position : emergencePosition;
            }
        }

        public Quaternion AdultRotation
        {
            get
            {
                GameObject adult = ActiveAdultBody;
                return IsAdult && adult != null && adult.activeInHierarchy ? adult.transform.rotation : emergenceRotation;
            }
        }

        /// <summary>True when this marsh has bodies for the species, so a lineage of it can be played here.</summary>
        public bool HasBodiesFor(SpeciesId id)
        {
            for (int i = 0; i < species.Length; i++)
            {
                if (species[i] != null && species[i].species == id && species[i].juvenileBody != null && species[i].adultBody != null) return true;
            }
            return false;
        }

        /// <summary>
        /// This machine's local juvenile body for a species, switched on or not, or null when the marsh has none. The
        /// network copy of another player's juvenile is drawn from it, since every machine builds the same bodies.
        /// </summary>
        public GameObject JuvenileBodyFor(SpeciesId id)
        {
            for (int i = 0; i < species.Length; i++)
            {
                if (species[i] != null && species[i].species == id && species[i].juvenileBody != null) return species[i].juvenileBody;
            }
            return null;
        }

        /// <summary>True when a lineage of this species can start here: it has a juvenile body.</summary>
        public bool HasJuvenileFor(SpeciesId id)
        {
            for (int i = 0; i < species.Length; i++)
            {
                if (species[i] != null && species[i].species == id && species[i].juvenileBody != null) return true;
            }
            return false;
        }

        /// <summary>
        /// Adds a species' bodies after the scene was built, for bodies made at run time (the mantis nymph). Returns false
        /// when the species already has a juvenile here. A lineage of that species already waiting moves into it next frame.
        /// The adult may be null for a species whose adult only exists as a networked bug.
        /// </summary>
        public bool AddSpecies(SpeciesBodies bodies)
        {
            if (bodies == null || bodies.juvenileBody == null || HasJuvenileFor(bodies.species)) return false;
            Link(bodies);
            Array.Resize(ref species, species.Length + 1);
            species[species.Length - 1] = bodies;
            // Once a life is under way, put every body back in step; before that, Start does it.
            if (started) ApplyStage();
            return true;
        }

        private static void Link(SpeciesBodies set)
        {
            if (set.juvenileBody != null) set.juvenileLife = set.juvenileBody.GetComponent<ILifeBody>();
            if (set.adultBody != null) set.adultLife = set.adultBody.GetComponent<ILifeBody>();
        }

        private void Awake()
        {
            for (int i = 0; i < species.Length; i++)
            {
                if (species[i] != null) Link(species[i]);
            }
            current = species.Length > 0 ? species[0] : null;
            GameObject adult = ActiveAdultBody;
            if (adult != null)
            {
                emergencePosition = adult.transform.position;
                emergenceRotation = adult.transform.rotation;
            }
            GameSession.Instance.AttachLiveMarsh(this);
        }

        private void Start()
        {
            started = true;
            // Molting in a scene without a live marsh (the nymph sandbox) arrives here as an adult.
            if (GameSession.Instance.TakeArriveAsAdult())
            {
                current = BodiesFor(LineageSpecies);
                BeginAdult(emergencePosition, emergenceRotation, emergencePosition);
            }
            else
            {
                BeginJuvenile();
            }
        }

        private void Update()
        {
            // Species Select opens over a fresh juvenile. Picking another species moves the new life into that
            // species' body and habitat before it has done anything.
            if (IsAdult || !GameSession.Exists) return;
            if (BodiesFor(LineageSpecies) != current) BeginJuvenile();
        }

        private void OnDestroy()
        {
            if (GameSession.Exists) GameSession.Instance.DetachLiveMarsh(this);
        }

        private static SpeciesId LineageSpecies => GameSession.Exists ? GameSession.Instance.Lineage.SpeciesId : SpeciesId.Dragonfly;

        private SpeciesBodies BodiesFor(SpeciesId id)
        {
            for (int i = 0; i < species.Length; i++)
            {
                if (species[i] != null && species[i].species == id) return species[i];
            }
            return species.Length > 0 ? species[0] : null;
        }

        /// <summary>
        /// A new life: the lineage's species starts as a juvenile somewhere in its habitat. Also called when a new
        /// lineage picks another species, so the juvenile moves to that species' habitat and body.
        /// </summary>
        public void BeginJuvenile()
        {
            current = BodiesFor(LineageSpecies);
            SpeciesId id = CurrentSpecies;
            if (!SpeciesCatalog.TryGetFirstStage(id, out LifeStageId first) || first == LifeStageId.Adult) first = LifeStageId.Nymph;

            currentZone = FindHabitat(id, first) ?? FindHabitat(SpeciesId.Dragonfly, LifeStageId.Nymph);
            Vector3 start = currentZone != null ? currentZone.RandomStartPoint(startMargin) : transform.position;
            Quaternion facing = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);

            Stage = first;
            if (GameSession.Exists) GameSession.Instance.BeginHatchedLife();
            ApplyStage();
            current?.juvenileLife?.BeginLife(start, facing);

            // The juvenile needs the pointer for its cards and menus; flight locks it again.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            StageStarted?.Invoke(Stage);
        }

        /// <summary>Molt: the adult appears above the spot where the juvenile climbed out.</summary>
        public void BeginAdult()
        {
            GameObject juvenile = ActiveJuvenileBody;
            Vector3 from = juvenile != null ? juvenile.transform.position : transform.position;
            float surface = currentZone != null ? currentZone.TopY : from.y;
            float height = current != null ? current.emergenceHeight : 3f;
            Vector3 position = new Vector3(from.x, surface + height, from.z);
            Vector3 forward = juvenile != null ? juvenile.transform.forward : Vector3.forward;
            forward.y = 0f;
            Quaternion facing = forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized, Vector3.up) : Quaternion.identity;
            BeginAdult(position, facing, from);
        }

        /// <summary>The first non-placeholder habitat for this species and stage, or null.</summary>
        public HabitatZone FindHabitat(SpeciesId id, LifeStageId stage)
        {
            for (int i = 0; i < habitats.Length; i++)
            {
                HabitatZone zone = habitats[i];
                if (zone != null && !zone.IsPlaceholder && zone.Matches(id, stage)) return zone;
            }
            return null;
        }

        private void BeginAdult(Vector3 position, Quaternion facing, Vector3 juvenileAt)
        {
            if (AdjustAdultStart != null) position = AdjustAdultStart(juvenileAt, position);
            emergencePosition = position;
            emergenceRotation = facing;
            Stage = LifeStageId.Adult;
            if (GameSession.Exists) GameSession.Instance.Life.BecomeAdult();
            ApplyStage();
            // The local adult is reset even while an online adult stands in, so it is ready when the session ends.
            current?.adultLife?.BeginLife(position, facing);
            StageStarted?.Invoke(Stage);
        }

        private void ApplyStage()
        {
            bool adult = IsAdult;
            bool localAdult = adult && !localAdultSuppressed;
            // Switch every other species off first, so shared cameras and HUDs end up set by the one in play.
            for (int i = 0; i < species.Length; i++)
            {
                if (species[i] != null && species[i] != current) Apply(species[i], false, false, false);
            }
            if (current != null) Apply(current, !adult, localAdult, adult);
        }

        private static void Apply(SpeciesBodies set, bool juvenileOn, bool adultOn, bool adultStage)
        {
            bool inPlay = juvenileOn || adultStage;
            if (set.juvenileBody != null) set.juvenileBody.SetActive(juvenileOn);
            if (set.adultBody != null) set.adultBody.SetActive(adultOn);
            for (int i = 0; i < set.adultExtras.Length; i++)
            {
                if (set.adultExtras[i] != null) set.adultExtras[i].SetActive(adultOn);
            }
            for (int i = 0; i < set.juvenileOnly.Length; i++)
            {
                if (set.juvenileOnly[i] != null) set.juvenileOnly[i].enabled = inPlay && juvenileOn;
            }
            for (int i = 0; i < set.adultOnly.Length; i++)
            {
                if (set.adultOnly[i] != null) set.adultOnly[i].enabled = inPlay && adultStage;
            }
            for (int i = 0; i < set.bothStages.Length; i++)
            {
                if (set.bothStages[i] != null) set.bothStages[i].enabled = inPlay;
            }
        }
    }
}
