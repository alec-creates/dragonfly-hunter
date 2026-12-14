using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The one live scene where a whole life happens: a new life starts as a juvenile in its species'
    /// <see cref="HabitatZone"/> (the dragonfly nymph underwater in the birth pond), and molting turns it into the
    /// adult in place, right above where the juvenile climbed out. Death and hatching start the next juvenile here
    /// too, so nothing loads a scene and an online session carries on.
    /// Owns which local body, camera and HUD are switched on for the current stage. Bodies are plain GameObjects
    /// with an <see cref="ILifeBody"/>, so this stays free of nymph and adult gameplay code. The networking layer
    /// listens to <see cref="StageStarted"/> to spawn or remove this player's shared adult, and sets
    /// <see cref="LocalAdultSuppressed"/> while a networked adult stands in for the local one.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public class LiveMarsh : MonoBehaviour
    {
        [Header("Local bodies")]
        [Tooltip("The juvenile this machine plays first: the dragonfly nymph.")]
        [SerializeField] private GameObject juvenileBody;
        [Tooltip("The adult this machine flies when no online session supplies one.")]
        [SerializeField] private GameObject adultBody;
        [Tooltip("Objects that belong to the local adult, such as its lead marker. On exactly when the adult is.")]
        [SerializeField] private GameObject[] adultExtras = new GameObject[0];

        [Header("Per stage")]
        [Tooltip("Cameras and HUDs for the juvenile stage, such as the top-down camera and nymph HUD.")]
        [SerializeField] private Behaviour[] juvenileOnly = new Behaviour[0];
        [Tooltip("Cameras and HUDs for the adult stage, such as the chase camera and flight HUD.")]
        [SerializeField] private Behaviour[] adultOnly = new Behaviour[0];

        [Header("Habitats")]
        [SerializeField] private HabitatZone[] habitats = new HabitatZone[0];
        [Tooltip("How high above the water (the top of the juvenile's zone) the adult appears after molting.")]
        [SerializeField] private float emergenceHeight = 3f;
        [Tooltip("Keeps a new juvenile this far from the zone's walls.")]
        [SerializeField] private float startMargin = 3f;

        private ILifeBody juvenileLife;
        private ILifeBody adultLife;
        private HabitatZone currentZone;
        private bool localAdultSuppressed;
        private Vector3 emergencePosition;
        private Quaternion emergenceRotation = Quaternion.identity;

        /// <summary>The local player's stage: <see cref="LifeStageId.Adult"/> after molting, otherwise its juvenile stage.</summary>
        public LifeStageId Stage { get; private set; } = LifeStageId.Nymph;
        public bool IsAdult => Stage == LifeStageId.Adult;

        /// <summary>Every habitat in the marsh, placeholders included. NPC spawns pick from these.</summary>
        public HabitatZone[] Habitats => habitats;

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
        public Vector3 AdultPosition => IsAdult && adultBody != null && adultBody.activeInHierarchy ? adultBody.transform.position : emergencePosition;
        public Quaternion AdultRotation => IsAdult && adultBody != null && adultBody.activeInHierarchy ? adultBody.transform.rotation : emergenceRotation;

        private void Awake()
        {
            if (juvenileBody != null) juvenileLife = juvenileBody.GetComponent<ILifeBody>();
            if (adultBody != null)
            {
                adultLife = adultBody.GetComponent<ILifeBody>();
                emergencePosition = adultBody.transform.position;
                emergenceRotation = adultBody.transform.rotation;
            }
            GameSession.Instance.AttachLiveMarsh(this);
        }

        private void Start()
        {
            // Molting in a scene without a live marsh (the nymph sandbox) arrives here as an adult.
            if (GameSession.Instance.TakeArriveAsAdult()) BeginAdult(emergencePosition, emergenceRotation);
            else BeginJuvenile();
        }

        private void OnDestroy()
        {
            if (GameSession.Exists) GameSession.Instance.DetachLiveMarsh(this);
        }

        /// <summary>A new life: the lineage's species starts as a juvenile somewhere in its habitat.</summary>
        public void BeginJuvenile()
        {
            SpeciesId species = GameSession.Exists ? GameSession.Instance.Lineage.SpeciesId : SpeciesId.Dragonfly;
            if (!SpeciesCatalog.TryGetFirstStage(species, out LifeStageId first) || first == LifeStageId.Adult) first = LifeStageId.Nymph;

            currentZone = FindHabitat(species, first) ?? FindHabitat(SpeciesId.Dragonfly, LifeStageId.Nymph);
            Vector3 start = currentZone != null ? currentZone.RandomStartPoint(startMargin) : transform.position;
            Quaternion facing = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);

            Stage = first;
            ApplyStage();
            juvenileLife?.BeginLife(start, facing);

            // The nymph needs the pointer for its cards and menus; flight locks it again.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            StageStarted?.Invoke(Stage);
        }

        /// <summary>Molt: the adult appears above the spot where the juvenile climbed out.</summary>
        public void BeginAdult()
        {
            Vector3 from = juvenileBody != null ? juvenileBody.transform.position : transform.position;
            float surface = currentZone != null ? currentZone.TopY : from.y;
            Vector3 position = new Vector3(from.x, surface + emergenceHeight, from.z);
            Vector3 forward = juvenileBody != null ? juvenileBody.transform.forward : Vector3.forward;
            forward.y = 0f;
            Quaternion facing = forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized, Vector3.up) : Quaternion.identity;
            BeginAdult(position, facing);
        }

        /// <summary>The first non-placeholder habitat for this species and stage, or null.</summary>
        public HabitatZone FindHabitat(SpeciesId species, LifeStageId stage)
        {
            for (int i = 0; i < habitats.Length; i++)
            {
                HabitatZone zone = habitats[i];
                if (zone != null && !zone.IsPlaceholder && zone.Matches(species, stage)) return zone;
            }
            return null;
        }

        private void BeginAdult(Vector3 position, Quaternion facing)
        {
            emergencePosition = position;
            emergenceRotation = facing;
            Stage = LifeStageId.Adult;
            ApplyStage();
            // The local adult is reset even while an online adult stands in, so it is ready when the session ends.
            adultLife?.BeginLife(position, facing);
            StageStarted?.Invoke(Stage);
        }

        private void ApplyStage()
        {
            bool adult = IsAdult;
            bool localAdult = adult && !localAdultSuppressed;
            if (juvenileBody != null) juvenileBody.SetActive(!adult);
            if (adultBody != null) adultBody.SetActive(localAdult);
            for (int i = 0; i < adultExtras.Length; i++)
            {
                if (adultExtras[i] != null) adultExtras[i].SetActive(localAdult);
            }
            for (int i = 0; i < juvenileOnly.Length; i++)
            {
                if (juvenileOnly[i] != null) juvenileOnly[i].enabled = !adult;
            }
            for (int i = 0; i < adultOnly.Length; i++)
            {
                if (adultOnly[i] != null) adultOnly[i].enabled = adult;
            }
        }
    }
}
