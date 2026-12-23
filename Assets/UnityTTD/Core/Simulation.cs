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

        public Simulation(GameSettings settings)
        {
            Settings = settings;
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
            MapGenerator.AddTrees(Map, random);

            var westStop = AddStop(west.Centre);
            var eastStop = AddStop(east.Centre);
            foreach (var stop in stops) stop.Generate(settings.busCapacity, settings.maxWaitingPassengers);
            buses.Add(new Bus(road, westStop, eastStop, settings.busCapacity));
        }

        public void Step()
        {
            foreach (var stop in stops)
            {
                stop.Generate(stop.Demand * StepSeconds, Settings.maxWaitingPassengers);
            }

            foreach (var bus in buses)
            {
                Company.Spend(Settings.busRunningCostPerSecond * StepSeconds);
                Company.Earn(bus.Tick(StepSeconds, Settings));
            }

            StepRail();
        }

        public BusStop StopAt(TileCoord tile) => stops.Find(s => s.Tile.Equals(tile));

        public CommandResult BuildRoad(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (type != TileType.Grass && type != TileType.Trees) return CommandResult.Fail("You can only build road on open ground.");
            var result = Pay(Settings.roadCost + (type == TileType.Trees ? Settings.clearTreesCost : 0));
            if (result.Ok) Map[tile] = TileType.Road;
            return result;
        }

        public CommandResult RemoveRoad(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.Road) return CommandResult.Fail("There is no road there.");
            if (StopAt(tile) != null) return CommandResult.Fail("A bus stop is in the way.");
            if (buses.Exists(b => b.Uses(tile))) return CommandResult.Fail("A bus uses that road.");
            var result = Pay(Settings.removeRoadCost);
            if (result.Ok) Map[tile] = TileType.Grass;
            return result;
        }

        public CommandResult BuildStop(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.Road) return CommandResult.Fail("A bus stop has to be on a road.");
            if (StopAt(tile) != null) return CommandResult.Fail("There is already a stop there.");
            var result = Pay(Settings.stopCost);
            if (result.Ok) AddStop(tile);
            return result;
        }

        public CommandResult BuyBus(BusStop from, BusStop to)
        {
            if (from == null || to == null || from == to) return CommandResult.Fail("Pick two different stops.");
            var route = PathFinder.Find(Map, from.Tile, to.Tile, t => Map[t] == TileType.Road);
            if (route == null) return CommandResult.Fail("No road connects those stops.");
            var result = Pay(Settings.busCost);
            if (result.Ok) buses.Add(new Bus(route, from, to, Settings.busCapacity));
            return result;
        }

        /// <summary>Sells the most recently bought bus. Its passengers are lost.</summary>
        public CommandResult SellBus()
        {
            if (buses.Count == 0) return CommandResult.Fail("You have no buses.");
            buses.RemoveAt(buses.Count - 1);
            Company.Earn(Settings.busSaleValue);
            return CommandResult.Success;
        }

        private CommandResult Pay(int cost)
        {
            if (Company.Money < cost) return CommandResult.Fail($"You need {cost} money for that.");
            Company.Spend(cost);
            return CommandResult.Success;
        }

        private BusStop AddStop(TileCoord tile)
        {
            var stop = new BusStop(NearestTown(tile), tile);
            stops.Add(stop);
            UpdateDemand();
            return stop;
        }

        private Town NearestTown(TileCoord tile)
        {
            var town = Towns[0];
            foreach (var other in Towns)
            {
                if (other.Centre.ManhattanDistance(tile) < town.Centre.ManhattanDistance(tile)) town = other;
            }

            return town;
        }

        /// <summary>Each house sends its passengers to the stops and stations in reach, shared equally.</summary>
        private void UpdateDemand()
        {
            var all = new List<(Station Station, int Reach)>();
            foreach (var stop in stops) all.Add((stop, Settings.stopCatchmentTiles));
            foreach (var station in railStations) all.Add((station, Settings.stationCatchmentTiles));
            foreach (var (station, _) in all) station.Demand = 0f;

            var inReach = new List<Station>();
            for (int y = 0; y < Map.Size; y++)
            {
                for (int x = 0; x < Map.Size; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (Map[tile] != TileType.House) continue;

                    inReach.Clear();
                    foreach (var (station, reach) in all)
                    {
                        if (Math.Abs(station.Tile.X - x) <= reach && Math.Abs(station.Tile.Y - y) <= reach)
                        {
                            inReach.Add(station);
                        }
                    }

                    foreach (var station in inReach) station.Demand += Settings.passengersPerHousePerSecond / inReach.Count;
                }
            }
        }
    }
}
