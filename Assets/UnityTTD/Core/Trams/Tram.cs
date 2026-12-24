using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A bus on rails: it carries passengers between two stops in the same way, but only where
    /// there is tramway, and it is bigger, faster and dearer.
    /// </summary>
    public class Tram : Bus
    {
        public Tram(List<TileCoord> way, Func<TileCoord, BusStop> stopAt, double value = 0) : base(way, stopAt, value)
        {
            // Trams have their own figures, in the settings.
            Type = null;
        }

        protected override float TilesPerSecond(GameSettings settings) => settings.tramTilesPerSecond;

        internal override int Capacity(GameSettings settings) => settings.tramCapacity;

        public override VehicleKind Kind => VehicleKind.Tram;
    }
}
