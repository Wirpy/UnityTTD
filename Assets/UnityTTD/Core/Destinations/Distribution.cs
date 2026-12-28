namespace UnityTTD.Core
{
    /// <summary>
    /// Manual: cargo goes wherever the orders take it. Asymmetric: it picks a destination among
    /// those that take it. Symmetric: about as much goes each way.
    /// </summary>
    public enum Distribution { Manual, Asymmetric, Symmetric }

    public partial class Simulation
    {
        /// <summary>
        /// After sharing is switched off for a cargo, what waits there with a destination would
        /// never board again, so it forgets where it was going.
        /// </summary>
        private void ForgetDestinations()
        {
            if (!HasDestinations(Delivery.Passengers))
            {
                foreach (var station in Stations) station.Unbind();
            }
            foreach (var station in Cargo.Stations)
            {
                foreach (var type in Cargo.Content.cargo)
                {
                    if (!HasDestinations(type.id)) station.Unbind(type.id);
                }
            }
        }
    }
}
