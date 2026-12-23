using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Ties the modules together and advances them in fixed steps.</summary>
    public partial class Simulation
    {
        public const float StepSeconds = 0.05f;

        public GameSettings Settings { get; }
        public GameMap Map { get; }
        public Company Company { get; }
        public IReadOnlyList<Town> Towns { get; }
        public IReadOnlyList<BusStop> Stops => stops;
        public IReadOnlyList<Bus> Buses => buses;

        private readonly List<BusStop> stops = new List<BusStop>();
        private readonly List<Bus> buses = new List<Bus>();
        /// <summary>For each house, the stops within reach of it.</summary>
        private readonly List<List<BusStop>> houseStops = new List<List<BusStop>>();

        public Simulation(GameSettings settings, Content content = null)
        {
            Settings = settings;
            breakdownRandom = new Random(unchecked(settings.seed * 101 + 11));
            var random = new Random(settings.seed);
            Map = new GameMap(Math.Max(32, settings.mapSize));
            Company = new Company(settings.startMoney);

            MapGenerator.AddLake(Map, random);
            var west = MapGenerator.AddTown(Map, random, "Westby", new TileCoord(Map.Size / 5, Map.Size / 3), settings.housesPerTown);
            var east = MapGenerator.AddTown(Map, random, "Eastholm", new TileCoord(Map.Size * 4 / 5, Map.Size / 2), settings.housesPerTown);
            Towns = new[] { west, east };

            var road = PathFinder.Find(Map, west.Centre, east.Centre,
                t => Map[t] != TileType.Water && Map[t] != TileType.House);
            if (road == null) throw new InvalidOperationException("No road can be built between the towns.");
            foreach (var tile in road) Map[tile] = TileType.Road;
            CreateIndustries(content);
            AddStartingDepot(road);
            MapGenerator.AddTrees(Map, random);

            var westStop = AddStop(road.Find(IsStraightRoad));
            var eastStop = AddStop(road.FindLast(IsStraightRoad));
            var route = PathFinder.Find(Map, westStop.Tile, eastStop.Tile, t => Map[t] == TileType.Road);
            buses.Add(new Bus(route, westStop, eastStop));
        }

        public void Step()
        {
            GeneratePassengers(StepSeconds);
            foreach (var stop in stops) stop.Tick(StepSeconds, Settings);

            for (int i = 0; i < buses.Count; i++)
            {
                var bus = buses[i];
                Company.Spend(Settings.busRunningCostPerSecond * StepSeconds);
                Company.Earn(bus.Tick(StepSeconds, Settings, RoadVehicles, breakdownRandom));
                if (bus.WantsService(Settings)) SendForService(bus);
                if (!bus.InDepot) continue;
                buses.RemoveAt(i--);
                Company.Earn(Settings.busSaleValue);
            }

            StepCargo();
        }

        public BusStop StopAt(TileCoord tile) => stops.Find(s => s.Tile.Equals(tile));

        public CommandResult BuildRoad(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (type != TileType.Grass && type != TileType.Trees) return CommandResult.Fail("You can only build road on open ground.");
            foreach (var next in Map.Neighbours(tile))
            {
                if ((StopAt(next) != null || TruckStopAt(next) != null) && !IsStraight(next, tile)) return CommandResult.Fail("A drive-through stop needs straight road.");
            }
            var result = Pay(Settings.roadCost + (type == TileType.Trees ? Settings.clearTreesCost : 0));
            if (result.Ok) Map[tile] = TileType.Road;
            return result;
        }

        public CommandResult RemoveRoad(TileCoord tile)
        {
            if (Map.Contains(tile) && Map[tile] == TileType.Depot) return RemoveDepot(tile);
            if (!Map.Contains(tile) || Map[tile] != TileType.Road) return CommandResult.Fail("There is no road there.");
            if (StopAt(tile) != null || TruckStopAt(tile) != null) return CommandResult.Fail("A stop is in the way.");
            if (buses.Exists(b => b.Uses(tile))) return CommandResult.Fail("A bus uses that road.");
            if (trucks.Exists(t => t.Uses(tile))) return CommandResult.Fail("A truck uses that road.");
            var result = Pay(Settings.removeRoadCost);
            if (result.Ok) Map[tile] = TileType.Grass;
            return result;
        }

        public CommandResult BuildStop(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.Road) return CommandResult.Fail("A bus stop has to be on a road.");
            if (StopAt(tile) != null || TruckStopAt(tile) != null) return CommandResult.Fail("There is already a stop there.");
            if (!IsStraightRoad(tile)) return CommandResult.Fail("A stop cannot go on a corner or junction.");
            var result = Pay(Settings.stopCost);
            if (result.Ok) AddStop(tile);
            return result;
        }

        public CommandResult BuyBus(BusStop from, BusStop to)
        {
            if (from == null || to == null || from == to) return CommandResult.Fail("Pick two different stops.");
            var route = PathFinder.Find(Map, from.Tile, to.Tile, t => Map[t] == TileType.Road);
            if (route == null) return CommandResult.Fail("No road connects those stops.");
            var lead = PathFromDepot(from.Tile);
            if (lead == null) return CommandResult.Fail("No road depot is connected to the first stop.");
            var result = Pay(Settings.busCost);
            if (result.Ok)
            {
                var bus = new Bus(route, from, to);
                bus.StartFrom(lead);
                buses.Add(bus);
            }
            return result;
        }

        /// <summary>Sends the newest bus to a depot to be sold. Its passengers are lost.</summary>
        public CommandResult SellBus() => SendNewestHome(buses, "bus");

        private CommandResult Pay(int cost)
        {
            if (Company.Money < cost) return CommandResult.Fail($"You need {cost} money for that.");
            Company.Spend(cost);
            return CommandResult.Success;
        }

        private BusStop AddStop(TileCoord tile)
        {
            var town = Towns[0];
            foreach (var other in Towns)
            {
                if (other.Centre.ManhattanDistance(tile) < town.Centre.ManhattanDistance(tile)) town = other;
            }

            var stop = new BusStop(town, tile);
            stops.Add(stop);
            UpdateHousesInReach();
            return stop;
        }

        /// <summary>Road that does not turn or branch here, so a drive-through stop fits.</summary>
        private bool IsStraightRoad(TileCoord tile) => IsStraight(tile, null);

        /// <summary>Whether the road at a tile would be straight, counting one extra road tile if given.</summary>
        private bool IsStraight(TileCoord tile, TileCoord? extra)
        {
            bool alongX = false, alongY = false;
            foreach (var next in Map.Neighbours(tile))
            {
                if (Map[next] != TileType.Road && !next.Equals(extra)) continue;
                if (next.Y == tile.Y) alongX = true;
                else alongY = true;
            }
            return !(alongX && alongY);
        }

        private void UpdateHousesInReach()
        {
            houseStops.Clear();
            for (int y = 0; y < Map.Size; y++)
            {
                for (int x = 0; x < Map.Size; x++)
                {
                    if (Map[new TileCoord(x, y)] != TileType.House) continue;

                    var inReach = stops.FindAll(s =>
                        Math.Abs(s.Tile.X - x) <= Settings.stopCatchmentTiles && Math.Abs(s.Tile.Y - y) <= Settings.stopCatchmentTiles);
                    if (inReach.Count > 0) houseStops.Add(inReach);
                }
            }
        }

        /// <summary>
        /// As in OpenTTD, the best rated stop in reach decides how many of a house's people travel,
        /// and the stops share them by rating.
        /// </summary>
        private void GeneratePassengers(float seconds)
        {
            foreach (var inReach in houseStops)
            {
                int best = 0, total = 0;
                foreach (var stop in inReach)
                {
                    if (!stop.Served) continue;
                    best = Math.Max(best, stop.Rating);
                    total += stop.Rating;
                }
                if (total == 0) continue;

                float travelling = Settings.passengersPerHousePerSecond * seconds * best / StationRating.Maximum;
                foreach (var stop in inReach)
                {
                    if (stop.Served) stop.Generate(travelling * stop.Rating / total, Settings.maxWaitingPassengers);
                }
            }
        }
    }
}
