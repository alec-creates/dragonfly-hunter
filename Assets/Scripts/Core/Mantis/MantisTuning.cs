namespace DragonflyHunter.Core
{
    /// <summary>
    /// Every mantis number in one immutable value. The host reads it from <see cref="MantisSettings"/>; tests build it
    /// by hand. The rule classes take the part they need, never the asset.
    /// </summary>
    public sealed class MantisTuning
    {
        public static readonly MantisTuning Default = new MantisTuning(
            MantisMoveTuning.Default, MantisGrabTuning.Default, MantisCamouflageTuning.Default, MantisArenaTuning.Default);

        public MantisTuning(
            MantisMoveTuning move, MantisGrabTuning grab, MantisCamouflageTuning camouflage, MantisArenaTuning arena)
        {
            Move = move;
            Grab = grab;
            Camouflage = camouflage;
            Arena = arena;
        }

        public MantisMoveTuning Move { get; }
        public MantisGrabTuning Grab { get; }
        public MantisCamouflageTuning Camouflage { get; }
        public MantisArenaTuning Arena { get; }

        public MantisTuning WithGrab(MantisGrabTuning grab) => new MantisTuning(Move, grab, Camouflage, Arena);
        public MantisTuning WithCamouflage(MantisCamouflageTuning camouflage) => new MantisTuning(Move, Grab, camouflage, Arena);
        public MantisTuning WithArena(MantisArenaTuning arena) => new MantisTuning(Move, Grab, Camouflage, arena);
    }
}
