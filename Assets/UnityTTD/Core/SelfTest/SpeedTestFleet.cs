using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A game with a chosen number of vehicles out on their rounds, for timing the simulation
    /// (docs/SELFTEST.md). Four in five are buses, eight to a road; the rest are trains, one to a
    /// line. The map is the same size for every number, so that only the vehicles differ.
    /// </summary>
    public static class SpeedTestFleet
    {
        public static readonly int[] Sizes = { 1000, 5000, 10000 };

        private const int MapSize = 1024, Length = 32, BusesPerRoad = 8;

        public static Simulation Build(int vehicles, out TileCoord focus)
        {
            var game = new Simulation(new GameSettings
            {
                mapSize = MapSize, hillHeight = 0, startMoney = 2000000000, startYear = 1950, vehicleBreakdowns = 0, seed = 7,
                emptyStart = true, maxRoadVehicles = vehicles, maxTrains = vehicles,
            });
            // Scattered trees would leave no stretch long enough.
            var map = game.Map;
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (map[tile] == TileType.Trees) map[tile] = TileType.Grass;
                }
            }
            int trains = vehicles / 5, buses = vehicles - trains;
            var cursor = new TileCoord(2, 2);

            for (int built = 0; built < trains; built++)
            {
                var corner = NextBlock(game, ref cursor, 2);
                var line = Row(corner.Offset(1, 0), Length - 1);
                Check(game.BuildRailLine(line));
                Check(game.BuildDepot(corner));
                Check(game.BuildRailStation(line[0], line[1]));
                Check(game.BuildRailStation(line[line.Count - 2], line[line.Count - 1]));
                Check(game.BuyTrain(corner, game.Settings.engines[0], 2));
                var train = game.Trains[game.Trains.Count - 1];
                Check(game.AddOrder(train, line[0]));
                Check(game.AddOrder(train, line[line.Count - 1]));
                Check(game.StartStopTrain(train));
            }

            focus = cursor;
            for (int bought = 0; bought < buses;)
            {
                var corner = NextBlock(game, ref cursor, 3);
                var road = Row(corner, Length);
                var depot = corner.Offset(Length / 2, 1);
                Check(game.Execute(new BuildRoadLineCommand(road)));
                Check(game.BuildStop(road[1]));
                Check(game.BuildStop(road[Length - 2]));
                Check(game.BuildRoadDepot(depot));
                if (bought == 0) focus = depot;
                for (int i = 0; i < BusesPerRoad && bought < buses; i++, bought++)
                {
                    Check(game.BuyRoadVehicle(depot, VehicleKind.Bus));
                    var bus = game.Buses[game.Buses.Count - 1];
                    // Half set off each way.
                    Check(game.AddOrder(bus, road[i % 2 == 0 ? 1 : Length - 2]));
                    Check(game.AddOrder(bus, road[i % 2 == 0 ? Length - 2 : 1]));
                    Check(game.StartVehicle(bus));
                }
            }
            return game;
        }

        private static void Check(CommandResult done)
        {
            if (!done.Ok) throw new InvalidOperationException("The speed test could not be built: " + done.Error);
        }

        private static List<TileCoord> Row(TileCoord start, int length)
        {
            var row = new List<TileCoord>(length);
            for (int i = 0; i < length; i++) row.Add(start.Offset(i, 0));
            return row;
        }

        /// <summary>The next stretch of open, level ground this many rows deep. The last row is left empty.</summary>
        private static TileCoord NextBlock(Simulation game, ref TileCoord cursor, int rows)
        {
            var map = game.Map;
            for (int x = cursor.X; x + Length + 2 < map.Width; x += Length + 2)
            {
                for (int y = x == cursor.X ? cursor.Y : 2; y + rows + 2 < map.Height; y++)
                {
                    if (!Open(map, x, y, rows)) continue;
                    cursor = new TileCoord(x, y + rows);
                    return new TileCoord(x, y);
                }
            }
            throw new InvalidOperationException("The speed test's map is full.");
        }

        private static bool Open(GameMap map, int x, int y, int rows)
        {
            for (int dy = 0; dy < rows; dy++)
            {
                for (int dx = 0; dx < Length; dx++)
                {
                    var tile = new TileCoord(x + dx, y + dy);
                    if (map[tile] != TileType.Grass || !map.IsFlat(tile)) return false;
                }
            }
            return true;
        }
    }
}
