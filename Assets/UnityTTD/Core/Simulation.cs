using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Ties the modules together and advances them in fixed steps.</summary>
    public class Simulation
    {
        public const float StepSeconds = 0.05f;

        public GameSettings Settings { get; }
        public GameMap Map { get; }
        public Company Company { get; }
        public IReadOnlyList<Town> Towns { get; }
        public IReadOnlyList<BusStop> Stops { get; }
        public Bus Bus { get; }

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

            var westStop = new BusStop(west, west.Centre);
            var eastStop = new BusStop(east, east.Centre);
            Stops = new[] { westStop, eastStop };
            foreach (var stop in Stops) stop.Generate(settings.busCapacity, settings.maxWaitingPassengers);
            Bus = new Bus(road, westStop, eastStop, settings.busCapacity);
        }

        public void Step()
        {
            foreach (var stop in Stops)
            {
                stop.Generate(stop.Town.Houses * Settings.passengersPerHousePerSecond * StepSeconds, Settings.maxWaitingPassengers);
            }

            Company.Spend(Settings.busRunningCostPerSecond * StepSeconds);
            Company.Earn(Bus.Tick(StepSeconds, Settings));
        }
    }
}
