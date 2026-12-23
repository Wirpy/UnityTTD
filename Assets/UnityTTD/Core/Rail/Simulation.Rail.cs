using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Track, stations and trains. There are no signals yet, so each connected line of track can
    /// hold only one train, like a single signal block in OpenTTD.
    /// </summary>
    public partial class Simulation
    {
        private readonly List<RailStation> railStations = new List<RailStation>();
        private readonly List<Train> trains = new List<Train>();

        public IReadOnlyList<RailStation> RailStations => railStations;
        public IReadOnlyList<Train> Trains => trains;

        public RailStation RailStationAt(TileCoord tile) => railStations.Find(s => s.Covers(tile));

        /// <summary>Lays one piece of track.</summary>
        public CommandResult BuildRail(TileCoord tile, TrackPieces piece)
        {
            if (Track.Count(piece) != 1) return CommandResult.Fail("Lay one piece of track at a time.");
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            var existing = Map.TrackAt(tile);
            int cost = Settings.railCost;

            if (type == TileType.Road)
            {
                if (existing != TrackPieces.None || StopAt(tile) != null || !CanCross(tile, piece))
                {
                    return CommandResult.Fail("Track can only cross a straight road at a right angle.");
                }
            }
            else if (type == TileType.Rail)
            {
                if ((existing & piece) != 0) return CommandResult.Fail("There is already track there.");
                if (RailStationAt(tile) != null) return CommandResult.Fail("A station is in the way.");
            }
            else if (type == TileType.Trees) cost += Settings.clearTreesCost;
            else if (type != TileType.Grass) return CommandResult.Fail("You can only lay track on open ground.");

            var result = Pay(cost);
            if (!result.Ok) return result;
            Map.SetTrack(tile, existing | piece);
            if (type != TileType.Road) Map[tile] = TileType.Rail;
            return result;
        }

        /// <summary>
        /// Lays track along a run of neighbouring tiles, as dragging the mouse does, joining it to
        /// track already at either end. Stops at the first tile it cannot build on.
        /// </summary>
        public CommandResult BuildRailLine(IReadOnlyList<TileCoord> tiles)
        {
            var path = new List<TileCoord>();
            foreach (var tile in tiles)
            {
                if (path.Count > 0 && path[path.Count - 1].Equals(tile)) continue;
                if (path.Count > 1 && path[path.Count - 2].Equals(tile)) path.RemoveAt(path.Count - 1);
                else if (path.Count > 0 && path[path.Count - 1].ManhattanDistance(tile) != 1) return CommandResult.Fail("Drag from tile to tile.");
                else path.Add(tile);
            }
            if (path.Count == 0) return CommandResult.Fail("Nothing to build.");
            if (path.Count == 1) return BuildRail(path[0], AxisAt(path[0]));

            for (int i = 0; i < path.Count; i++)
            {
                if (!Map.Contains(path[i])) return CommandResult.Fail("That is outside the map.");
                TrackPieces piece;
                if (i > 0 && i < path.Count - 1)
                {
                    piece = Track.Joining(Track.Toward(path[i], path[i - 1]), Track.Toward(path[i], path[i + 1]));
                }
                else
                {
                    var inward = Track.Toward(path[i], path[i == 0 ? 1 : i - 1]);
                    if (Track.Touches(Map.TrackAt(path[i]), inward)) continue;
                    piece = EndPiece(path[i], inward);
                }

                if ((Map.TrackAt(path[i]) & piece) != 0) continue;
                var result = BuildRail(path[i], piece);
                if (!result.Ok) return result;
            }
            return CommandResult.Success;
        }

        /// <summary>Removes all track on a tile, or a whole station together with its track.</summary>
        public CommandResult RemoveRail(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map.TrackAt(tile) == TrackPieces.None) return CommandResult.Fail("There is no track there.");
            var station = RailStationAt(tile);
            var tiles = station == null ? new List<TileCoord> { tile } : new List<TileCoord>(station.Tiles);
            if (trains.Exists(t => tiles.Exists(t.Uses))) return CommandResult.Fail("A train uses that track.");

            // Lifting track gives some of its cost back, as in OpenTTD.
            int cost = 0;
            foreach (var t in tiles) cost -= Track.Count(Map.TrackAt(t)) * Settings.railRefund;
            if (station != null) cost += tiles.Count * Settings.removeStationCost;
            if (cost > 0 && Company.Money < cost) return CommandResult.Fail($"You need {cost} money for that.");
            Company.Spend(cost);

            foreach (var t in tiles)
            {
                Map.SetTrack(t, TrackPieces.None);
                if (Map[t] == TileType.Rail) Map[t] = TileType.Grass;
            }
            if (station != null)
            {
                railStations.Remove(station);
                UpdateHousesInReach();
            }
            return CommandResult.Success;
        }

        /// <summary>
        /// Builds a platform from one tile to another in a straight line, on open ground or over
        /// straight track running the same way.
        /// </summary>
        public CommandResult BuildRailStation(TileCoord from, TileCoord to)
        {
            if (from.X != to.X && from.Y != to.Y) return CommandResult.Fail("A platform has to be straight.");
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");

            var first = new TileCoord(Math.Min(from.X, to.X), Math.Min(from.Y, to.Y));
            var last = new TileCoord(Math.Max(from.X, to.X), Math.Max(from.Y, to.Y));
            var axis = first.Equals(last) ? AxisAt(first) : first.Y == last.Y ? TrackPieces.WestEast : TrackPieces.SouthNorth;
            var station = new RailStation(NearestTown(first), first, last);
            if (station.Length > Settings.maxPlatformLength) return CommandResult.Fail($"A platform can be {Settings.maxPlatformLength} tiles long at most.");

            int cost = Settings.platformCost;
            foreach (var tile in station.Tiles)
            {
                var type = Map[tile];
                cost += Settings.stationCost;
                if (type == TileType.Rail && Map.TrackAt(tile) == axis && RailStationAt(tile) == null) continue;
                if (type != TileType.Grass && type != TileType.Trees) return CommandResult.Fail("A station needs open ground, or straight track running the same way.");
                cost += Settings.railCost + (type == TileType.Trees ? Settings.clearTreesCost : 0);
            }

            var result = Pay(cost);
            if (!result.Ok) return result;
            foreach (var tile in station.Tiles)
            {
                Map.SetTrack(tile, axis);
                Map[tile] = TileType.Rail;
            }
            railStations.Add(station);
            UpdateHousesInReach();
            return result;
        }

        public CommandResult BuyTrain(RailStation from, RailStation to)
        {
            if (from == null || to == null || from == to) return CommandResult.Fail("Pick two different stations.");
            var route = RailPathFinder.Find(Map, from, to);
            if (route == null) return CommandResult.Fail("No track connects those stations. Trains cannot turn sharply.");
            var network = RailPathFinder.Network(Map, route);
            if (trains.Exists(t => t.UsesAny(network))) return CommandResult.Fail("That line already has a train. Signals are not built yet.");
            var result = Pay(Settings.trainCost);
            if (result.Ok) trains.Add(new Train(route, from, to));
            return result;
        }

        /// <summary>Sells the most recently bought train. It is worth 15% less for each year of age.</summary>
        public CommandResult SellTrain()
        {
            if (trains.Count == 0) return CommandResult.Fail("You have no trains.");
            var train = trains[trains.Count - 1];
            trains.RemoveAt(trains.Count - 1);
            Company.Earn(Settings.trainCost * Math.Pow(0.85, train.AgeYears(Settings)));
            return CommandResult.Success;
        }

        /// <summary>A road can take a crossing if it runs straight across the track.</summary>
        private bool CanCross(TileCoord road, TrackPieces piece)
        {
            if (piece != TrackPieces.WestEast && piece != TrackPieces.SouthNorth) return false;
            Track.Ends(piece, out var a, out var b);
            foreach (var side in new[] { a, b })
            {
                var next = Track.Next(road, side);
                if (Map.Contains(next) && Map[next] == TileType.Road) return false;
            }
            return true;
        }

        /// <summary>Whether a new road tile would run along the track of a level crossing beside it.</summary>
        private bool JoinsCrossingAlongTrack(TileCoord road)
        {
            foreach (var next in Map.Neighbours(road))
            {
                if (Map[next] == TileType.Road && Track.Touches(Map.TrackAt(next), Track.Toward(next, road))) return true;
            }
            return false;
        }

        /// <summary>The straight piece that suits a single click: along whatever track leads here.</summary>
        private TrackPieces AxisAt(TileCoord tile)
        {
            if (Map.Contains(tile))
            {
                var here = Map.TrackAt(tile);
                if (here == TrackPieces.WestEast || here == TrackPieces.SouthNorth) return here;
                if (LeadsInto(tile, Side.North) || LeadsInto(tile, Side.South)) return TrackPieces.SouthNorth;
            }
            return TrackPieces.WestEast;
        }

        private bool LeadsInto(TileCoord tile, Side side)
        {
            var next = Track.Next(tile, side);
            return Map.Contains(next) && Track.Touches(Map.TrackAt(next), Track.Opposite(side));
        }

        private TrackPieces EndPiece(TileCoord tile, Side inward)
        {
            var straight = Track.Opposite(inward);
            if (!LeadsInto(tile, straight))
            {
                foreach (var side in Track.Sides)
                {
                    if (side != inward && LeadsInto(tile, side)) return Track.Joining(side, inward);
                }
            }
            return Track.Joining(straight, inward);
        }

        private void StepRail()
        {
            foreach (var station in railStations) station.Tick(StepSeconds, Settings);

            foreach (var train in trains)
            {
                Company.Spend(Settings.trainRunningCostPerSecond * StepSeconds);
                Company.Earn(train.Tick(StepSeconds, Settings));
            }
        }
    }
}
