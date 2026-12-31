using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Turning trains and engines round, lifting one piece of track, and demolishing.</summary>
    public partial class Simulation
    {
        /// <summary>
        /// Turns a train round where it is out on the line, as OpenTTD's reverse button does. What
        /// was its back leads, and it finds its way again from there.
        /// </summary>
        public CommandResult TurnTrain(Train train)
        {
            if (train.State == TrainState.Crashed) return CommandResult.Fail("It has crashed.");
            if (train.BrokenDown) return CommandResult.Fail("It has broken down.");
            if (train.State == TrainState.InDepot) return CommandResult.Fail("It is in a depot.");
            if (train.Head < train.Length) return CommandResult.Fail("Let it get right out of the depot first.");

            bool loading = train.State == TrainState.Loading;
            train.Reverse();
            train.Pace = 0f;
            train.Forced = false;
            if (!loading) return CommandResult.Success;

            // It leaves the station as it is, and is done with the order to call there.
            var order = train.Orders.Current;
            var station = train.CalledAt.HasValue ? RailStationAt(train.CalledAt.Value) : null;
            if (order != null && order.Kind == OrderKind.Station && station != null && station.Covers(order.Tile))
            {
                train.Orders.Leaving(Settings.daySeconds);
                train.Orders.Advance();
            }
            train.OnTheWayCall = false;
            train.State = TrainState.Running;
            return CommandResult.Success;
        }

        /// <summary>Turns one vehicle of a train in a depot to face the other way. It only changes how it looks.</summary>
        public CommandResult FlipVehicle(Train train, int index)
        {
            if (!CanRearrange(train)) return Running();
            if (index < 0 || index >= train.Cars) return CommandResult.Fail("There is no such place in the train.");
            var vehicles = train.Vehicles();
            if (vehicles[index].IsEngine && vehicles[index].Engine.dualHeaded) return CommandResult.Fail("An engine with two ends cannot be turned.");
            vehicles[index].Flipped = !vehicles[index].Flipped;
            train.Arrange(vehicles);
            return CommandResult.Success;
        }

        /// <summary>
        /// Lifts one piece of track and leaves the others on the tile. The last piece goes the same
        /// way as <see cref="RemoveRail"/> takes a tile.
        /// </summary>
        public CommandResult RemoveRailPiece(TileCoord tile, TrackPieces piece)
        {
            if (!Map.Contains(tile) || Track.Count(piece) != 1 || (Map.TrackAt(tile) & piece) == 0 && !IsDepot(tile))
            {
                return CommandResult.Fail("There is no track there.");
            }
            if (IsDepot(tile) || Track.Count(Map.TrackAt(tile)) == 1) return RemoveRail(tile);
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            if (trains.Exists(t => t.Path.Exists(leg => leg.OnGround && leg.Tile.Equals(tile) && leg.Piece == piece)))
            {
                return CommandResult.Fail("A train uses that track.");
            }
            // A wide curve comes up as a whole, the newest first.
            var curve = curves.FindLast(c => Uses(c, tile, piece));
            if (curve != null) return RemoveCurve(curve);

            int cost = Price(-Settings.railRefund);
            if (cost > 0 && Company.Money < cost) return CommandResult.Fail($"You need {cost} money for that.");
            Company.Spend(cost);
            Map.SetTrack(tile, Map.TrackAt(tile) & ~piece);
            return CommandResult.Success;
        }

        /// <summary>
        /// Clears the thing on top of a tile: what the Remove tool does with one click. Track comes
        /// up before the road or tramway it crosses.
        /// </summary>
        public CommandResult ClearTile(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (StopAt(tile) != null || TruckStopAt(tile) != null) return RemoveStop(tile);
            var platform = RailStationAt(tile);
            // A station in a tunnel is under whatever stands here, which goes first.
            if (platform != null && (platform.LevelAt(tile) == null || platform.LevelAt(tile) >= Map.TileHeight(tile))) return RemoveStationTile(tile);
            if (DockAt(tile) != null || buoys.Contains(tile)) return RemoveWaterWork(tile);
            // A bridge built piece by piece over open ground is all there is to take.
            var overhead = TopFreeTrack(tile);
            if (overhead != null && (type == TileType.Grass || type == TileType.OwnedLand) && Map.IsRaised(overhead))
            {
                return RemoveFreeTrack(tile, overhead.Piece, overhead.HeightA, overhead.HeightB);
            }
            var road = TopFreeRoad(tile);
            if (road != null && (type == TileType.Grass || type == TileType.OwnedLand) && Map.IsRaised(road))
            {
                return RemoveFreeRoad(tile, road.Piece, road.HeightA, road.HeightB);
            }
            if (type == TileType.RoadRamp && Structure(tile).Exists(free => free.Tram)) return RemoveTram(tile);
            if (type == TileType.RoadRamp && road != null) return RemoveFreeRoad(tile, road.Piece, road.HeightA, road.HeightB);
            switch (type)
            {
                case TileType.Airport: return RemoveAirport(tile);
                case TileType.ShipDepot:
                case TileType.Aqueduct:
                case TileType.Lock: return RemoveWaterWork(tile);
                case TileType.Water: return Editing ? EditWater(tile, false) : RemoveWaterWork(tile);
                case TileType.TramDepot:
                case TileType.Tramway: return RemoveTram(tile);
            }
            if (Map.HasTram(tile)) return RemoveTram(tile);
            switch (type)
            {
                case TileType.Industry when Editing || Settings.magicBulldozer: return RemoveIndustry(tile);
                case TileType.House: return DemolishHouse(tile);
                case TileType.OwnedLand: return SellLand(tile);
                case TileType.Headquarters: return CommandResult.Fail("A headquarters can only be moved.");
                case TileType.Trees: return ClearTrees(tile);
                case TileType.Road:
                case TileType.RoadDepot: return RemoveRoad(tile);
                default: return RemoveRail(tile);
            }
        }

        private CommandResult ClearTrees(TileCoord tile)
        {
            var result = Pay(Settings.clearTreesCost);
            if (!result.Ok) return result;
            TreesCleared(tile);
            Map[tile] = TileType.Grass;
            return result;
        }

        /// <summary>
        /// Clears everything in a rectangle that may be cleared, stops first so that the road a bay
        /// opens onto can go too. It succeeds if anything went.
        /// </summary>
        public CommandResult DemolishArea(TileCoord from, TileCoord to, bool diagonal = false)
        {
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");
            var problem = CommandResult.Fail("There is nothing to clear there.");
            bool cleared = false;
            foreach (var tile in Area(from, to, diagonal))
            {
                if (!Map.Contains(tile)) continue;
                if (StopAt(tile) == null && TruckStopAt(tile) == null) continue;
                var result = RemoveStop(tile);
                if (result.Ok) cleared = true;
                else problem = result;
            }
            foreach (var tile in Area(from, to, diagonal))
            {
                if (!Map.Contains(tile)) continue;
                var type = Map[tile];
                // Open ground and the sea have nothing to clear. Rivers and canals can be filled in.
                if (type == TileType.Grass || type == TileType.Water && !Map.IsCanal(tile) && IsSea(tile) && DockAt(tile) == null && !buoys.Contains(tile)) continue;
                // A few things lie on one another, such as a signal or waypoint on its track.
                for (int layer = 0; layer < 3 && Map[tile] != TileType.Grass; layer++)
                {
                    var before = Map[tile];
                    var result = ClearTile(tile);
                    if (!result.Ok)
                    {
                        if (layer == 0) problem = result;
                        break;
                    }
                    cleared = true;
                    // Only track takes more than one go: the road under a level crossing stays.
                    if (before != TileType.Rail) break;
                }
            }
            return cleared ? CommandResult.Success : problem;
        }
    }
}
