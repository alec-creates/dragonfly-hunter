namespace DragonflyHunter.Core
{
    /// <summary>Which meshes <see cref="CreatureMeasure"/> counts.</summary>
    public enum CreatureMeasureMode
    {
        /// <summary>What is on screen: skips meshes switched off with <c>Renderer.forceRenderingOff</c> (a species model under a worn blueprint).</summary>
        Visible,
        /// <summary>The species model only, even while hidden: skips everything under a worn blueprint's root.</summary>
        Default,
    }
}
