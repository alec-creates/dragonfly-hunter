namespace DragonflyHunter.Networking
{
    /// <summary>A bug a moth's Dust Burst can slow and blind, told where the world is decided (offline, or on the host).</summary>
    public interface IDustable
    {
        /// <summary>Inside a dust cloud this frame: full strength, fading over <paramref name="lingerSeconds"/> after leaving.</summary>
        void Dust(float lingerSeconds);
    }
}
