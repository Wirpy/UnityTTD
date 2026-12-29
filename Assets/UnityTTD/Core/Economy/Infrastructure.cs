using System.Linq;
using System;

namespace UnityTTD.Core
{
    /// <summary>What keeping up what a company has built costs it each month.</summary>
    public readonly struct UpkeepBill
    {
        public readonly double Rail, Signals, Road, Water, Stations, Airports;

        public UpkeepBill(double rail, double signals, double road, double water, double stations, double airports)
        {
            Rail = rail;
            Signals = signals;
            Road = road;
            Water = water;
            Stations = stations;
            Airports = airports;
        }

        public double Total => Rail + Signals + Road + Water + Stations + Airports;
    }

    /// <summary>How much track, road and the rest a company owns.</summary>
    public sealed class Holdings
    {
        /// <summary>Pieces of each kind of rail, in the order of <see cref="RailType"/>.</summary>
        public readonly int[] Rail = new int[Enum.GetValues(typeof(RailType)).Length];
        public int Signals, Road, Tram, Water, StationTiles, Airports;
        /// <summary>How big its airports are together, which is what their upkeep goes by.</summary>
        public int AirportUnits;
    }

    public partial class Simulation
    {
        // Monthly prices before inflation, at OpenTTD's low setting.
        private const double RailUpkeep = 7.5, RoadUpkeep = 7.5, WaterUpkeep = 6, StationUpkeep = 75, AirportUpkeep = 3750;

        /// <summary>
        /// As in OpenTTD, each piece costs more the more of its sort the company has: the cost
        /// grows with the number of pieces times its square root.
        /// </summary>
        public UpkeepBill InfrastructureUpkeep(Company company)
        {
            var owned = HoldingsOf(company);
            var rail = owned.Rail;
            int road = owned.Road, tram = owned.Tram, water = owned.Water, signalCount = owned.Signals,
                stationTiles = owned.StationTiles, airportUnits = owned.AirportUnits;
            double factor = RunningFactor;
            int allRail = 0;
            foreach (int pieces in rail) allRail += pieces;
            double railBill = 0;
            for (int type = 0; type < rail.Length; type++)
            {
                int multiplier = type == (int)RailType.Rail ? 8 : type == (int)RailType.Electric ? 12 : type == (int)RailType.Monorail ? 16 : 24;
                railBill += Math.Floor(RailUpkeep * factor * multiplier * rail[type] * (1 + Root(allRail)) / 2048);
            }

            return new UpkeepBill(
                railBill,
                Math.Floor(RailUpkeep * factor * 15 * signalCount * (1 + Root(signalCount)) / 256),
                Math.Floor(RoadUpkeep * factor * 16 * road * (1 + Root(road)) / 4096)
                    + Math.Floor(RoadUpkeep * factor * 24 * tram * (1 + Root(tram)) / 4096),
                Math.Floor(WaterUpkeep * factor * water * (1 + Root(water)) / 64),
                Math.Floor(StationUpkeep * factor * stationTiles * (1 + Root(stationTiles)) / 128),
                Math.Floor(AirportUpkeep * factor * airportUnits / 8));
        }

        public Holdings HoldingsOf(Company company)
        {
            int id = company.Id;
            // Pieces of each kind of rail, and of road and tramway.
            var rail = new int[Enum.GetValues(typeof(RailType)).Length];
            int road = 0, tram = 0, water = 0, signalCount = 0, stationTiles = 0, airportUnits = 0, airportCount = 0;

            for (int y = 0; y < Map.Height; y++)
            {
                for (int x = 0; x < Map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (Map.IsCanal(tile) && Map.OwnerAt(tile) == id) water++;
                    if (Map.SpanAt(tile) != null) continue;
                    var track = Map.TrackAt(tile);
                    if (track != TrackPieces.None && Map.OwnerAt(tile) == id)
                    {
                        // A level crossing counts as two pieces.
                        rail[(int)Map.RailTypeAt(tile)] += Map[tile] == TileType.Road ? 2 : Track.Count(track);
                    }
                    if (Map[tile] == TileType.Road && Map.RoadOwnerAt(tile) == id)
                    {
                        int links = 0;
                        foreach (var _ in Map.RoadLinks(tile)) links++;
                        road += Math.Max(2, links);
                    }
                    if (Map.HasTram(tile) && Map.TramOwnerAt(tile) == id) tram += 2;
                }
            }

            // Raised and sunken track is dearer to keep up, as bridges and tunnels are.
            foreach (var free in Map.FreeTracks)
            {
                if (free.Owner == id) rail[(int)free.RailType] += 4;
            }

            foreach (var free in Map.FreeRoads)
            {
                if (free.Owner == id) road += 8;
                if (free.Tram && free.TramOwner == id) tram += 8;
            }

            foreach (var span in Map.Spans)
            {
                int length = 2;
                foreach (var _ in span.Between()) length++;
                if (Map.TrackAt(span.A) != TrackPieces.None && Map.OwnerAt(span.A) == id) rail[(int)Map.RailTypeAt(span.A)] += length * 4;
                if (span.Road && Map.RoadOwnerAt(span.A) == id) road += length * 8;
                if (Map.HasTram(span.A) && Map.TramOwnerAt(span.A) == id) tram += length * 8;
            }

            foreach (var pair in depots)
            {
                if (Map.TrackAt(pair.Key) == TrackPieces.None && Map.OwnerAt(pair.Key) == id) rail[(int)Map.RailTypeAt(pair.Key)]++;
            }
            foreach (var tile in roadDepots) road += Map.OwnerAt(tile) == id ? 2 : 0;
            foreach (var tile in tramDepots) tram += Map.OwnerAt(tile) == id ? 2 : 0;
            foreach (var tile in shipDepots) water += Map.OwnerAt(tile) == id ? 2 : 0;

            // A two-way signal counts as two.
            foreach (var pair in Signals.Concat(SecondSignals)) signalCount += Map.OwnerAt(pair.Key) != id ? 0 : pair.Value.OneWay ? 1 : 2;
            foreach (var free in Map.FreeTracks)
            {
                if (free.Owner == id && free.Signal is Signal there) signalCount += there.OneWay ? 1 : 2;
            }
            foreach (var end in signalledSpans) signalCount += Map.OwnerAt(end) == id ? 4 : 0;

            foreach (var stop in stops) stationTiles += stop.Owner == id ? 1 : 0;
            foreach (var stop in truckStops) stationTiles += stop.Owner == id ? 1 : 0;
            foreach (var station in railStations)
            {
                if (station.Owner != id) continue;
                foreach (var _ in station.Tiles) stationTiles++;
            }
            foreach (var dock in docks) stationTiles += dock.Owner == id ? 2 : 0;
            foreach (var airport in airports)
            {
                if (airport.Owner != id) continue;
                airportUnits += AirportUpkeepUnits(airport.Type.Id);
                airportCount++;
            }

            var held = new Holdings
            {
                Signals = signalCount, Road = road, Tram = tram, Water = water, StationTiles = stationTiles,
                Airports = airportCount, AirportUnits = airportUnits,
            };
            rail.CopyTo(held.Rail, 0);
            return held;
        }

        private static int Root(int number) => (int)Math.Sqrt(number);

        /// <summary>OpenTTD's upkeep figure for each size of airport.</summary>
        private static int AirportUpkeepUnits(string type) => type == "small" ? 7 : type == "city" ? 24 : type == "heliport" ? 4
            : type == "metropolitan" ? 28 : type == "commuter" ? 20 : 42;
    }
}
