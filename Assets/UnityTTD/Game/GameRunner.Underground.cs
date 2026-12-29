namespace UnityTTD.Game
{
    /// <summary>Turning the underground view on and off.</summary>
    public partial class GameRunner
    {
        /// <summary>What the player asked for. It is not kept between games.</summary>
        private bool underground;

        private void ToggleUnderground() => underground = !underground;

        /// <summary>
        /// Shows the view the player asked for, and goes underground by itself while the camera
        /// follows something through a tunnel, as Locomotion does.
        /// </summary>
        private void UpdateUnderground(OrbitCamera orbit) =>
            world.ShowUnderground(underground || (orbit != null && orbit.IsFollowing && world.BelowGround(orbit.Target)));
    }
}
