using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class StationNameTests
    {
        [Test]
        public void NamingThemAllAtOnceGivesTheSameNames()
        {
            var simulation = TransportTests.Rich();
            var map = simulation.Map;
            int built = 0;
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (map[tile] != TileType.Road) continue;
                    var result = built % 3 == 0 ? simulation.BuildTruckStop(tile) : simulation.BuildStop(tile);
                    if (result.Ok) built++;
                }
            }
            Assert.Greater(built, 20);
            Assert.IsTrue(simulation.RenameStation(simulation.Stations.First().Tile, "Old Cross").Ok);

            var names = simulation.NameStations();
            foreach (var station in simulation.Stations) Assert.AreEqual(simulation.StationName(station), names.Of(station));
            foreach (var stop in simulation.TruckStops) Assert.AreEqual(simulation.TruckStopName(stop), names.Of(stop));
        }
    }
}
