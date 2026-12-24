using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A bus on rails: it carries passengers between two stops in the same way, but only where
    /// there is tramway, and it is bigger, faster and dearer.
    /// </summary>
    public class Tram : Bus
    {
        public Tram(List<TileCoord> route, BusStop first, BusStop last, double value = 0) : base(route, first, last, value)
        {
        }

        protected override float TilesPerSecond(GameSettings settings) => settings.tramTilesPerSecond;

        protected override int Capacity(GameSettings settings) => settings.tramCapacity;
    }
}
