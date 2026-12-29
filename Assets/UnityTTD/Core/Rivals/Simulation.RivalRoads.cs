using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>The road routes of computer companies.</summary>
    public partial class Simulation
    {
        /// <summary>A stop to be: a tile for straight road, running east to west or south to north.</summary>
        private readonly struct StopSite
        {
            public readonly TileCoord Tile;
            public readonly Side Along;

            public StopSite(TileCoord tile, Side along)
            {
                Tile = tile;
                Along = along;
            }
        }

        /// <summary>
        /// Lays road from a stop near one place to a stop near another, with a depot beside it,
        /// and then has <paramref name="open"/> put the stops and vehicles on it.
        /// </summary>
        private bool BuildRoute(Predicate<TileCoord> atStart, Predicate<TileCoord> atEnd,
            List<SearchArea> startAreas, List<SearchArea> endAreas,
            Func<TileCoord, TileCoord, bool> open, int stopCost, int vehicleCost) =>
            LayRoute(atStart, atEnd, startAreas, endAreas, stopCost * 2 + Settings.roadDepotCost + vehicleCost * 2, path => true,
                path => BuildDepotBeside(path, BuildRoadDepotAt) && open(path[1], path[path.Count - 2]));

        /// <summary>
        /// Plans and lays the road between two places, if it <paramref name="suits"/> and can be paid
        /// for with <paramref name="extras"/> besides, and hands its tiles to <paramref name="finish"/>.
        /// </summary>
        private bool LayRoute(Predicate<TileCoord> atStart, Predicate<TileCoord> atEnd,
            List<SearchArea> startAreas, List<SearchArea> endAreas, int extras,
            Predicate<List<TileCoord>> suits, Predicate<List<TileCoord>> finish)
        {
            var way = PlanRoad(atStart, atEnd, startAreas, endAreas);
            if (way == null) return false;

            int missing = 0;
            foreach (var stretch in way)
            {
                if (stretch.Span == null && Map[stretch.Tile] != TileType.Road) missing++;
            }
            int cost = missing * (Settings.roadCost + Settings.clearGrassCost) + SpanCosts(way, true, RailType.Rail) + extras;
            if (!Afford(Price(cost) * 1.1)) return false;

            var path = new List<TileCoord>();
            foreach (var stretch in way)
            {
                path.Add(stretch.Tile);
                if (stretch.Span != null) path.Add(stretch.Span.Other(stretch.Tile));
            }
            if (!RoomForDepot(path) || !suits(path)) return false;

            foreach (var stretch in way)
            {
                if (stretch.Span != null)
                {
                    if (Map.SpanAt(stretch.Tile) == null && !BuildPlannedSpan(stretch, true, RailType.Rail).Ok) return false;
                }
                else if (Map[stretch.Tile] != TileType.Road && !BuildRoad(stretch.Tile).Ok) return false;
            }
            return finish(path);
        }

        private bool BuildRoadDepotAt(TileCoord beside, TileCoord on) =>
            RoadDepotEntrance(beside, out var entrance) && entrance.Equals(on) && BuildRoadDepot(beside).Ok;

        private bool BuildTramDepotAt(TileCoord beside, TileCoord on) =>
            TramDepotEntrance(beside, out var entrance) && entrance.Equals(on) && BuildTramDepot(beside).Ok;

        /// <summary>A line of trams between two neighbouring towns: a road, with rails in it.</summary>
        private bool BuildTramRoute()
        {
            // One tram line for each company.
            if (Towns.Count < 2 || trams.Exists(t => t.Owner == acting.Id) || !RoomFor(VehicleKind.Tram).Ok) return false;
            var (first, second) = NeighbouringTowns();
            int length = first.Centre.ManhattanDistance(second.Centre) + 2;
            int extras = Settings.stopCost * 2 + Settings.tramDepotCost + Settings.tramVehicleCost * 2 + length * Settings.tramCost * 2;

            // Rails cannot be laid in another company's road, nor over its or our own railway here.
            bool TakesRails(List<TileCoord> path) => path.TrueForAll(t =>
                !Map.Contains(t) || Map.TrackAt(t) == TrackPieces.None && !Map.IsBay(t) && MayChange(Map.RoadOwnerAt(t)).Ok);

            return LayRoute(t => NearCentre(first, t, 3), t => NearCentre(second, t, 3),
                Around(first.Centre, 3), Around(second.Centre, 3), extras, TakesRails, path =>
                {
                    foreach (var tile in path)
                    {
                        if (!Map.HasTram(tile) && !BuildTram(tile).Ok) return false;
                    }
                    var from = path[1];
                    var to = path[path.Count - 2];
                    if (!BuildDepotBeside(path, BuildTramDepotAt)) return false;
                    if (StopAt(from) == null && !BuildStop(from).Ok || StopAt(to) == null && !BuildStop(to).Ok) return false;
                    if (!BuyTram(StopAt(from), StopAt(to)).Ok) return false;
                    BuyTram(StopAt(from), StopAt(to));
                    return true;
                });
        }

        /// <summary>Whether there is ground beside a planned road for a depot, so as not to build one in vain.</summary>
        private bool RoomForDepot(List<TileCoord> path)
        {
            var used = new HashSet<TileCoord>(path);
            for (int i = 2; i < path.Count - 2; i++)
            {
                if (!Map.IsFlat(path[i]) || Map.SpanAt(path[i]) != null || Map.TrackAt(path[i]) != TrackPieces.None) continue;
                foreach (var beside in Map.Neighbours(path[i]))
                {
                    if (used.Contains(beside) || !Map.IsFlat(beside) || Map[beside] != TileType.Grass && Map[beside] != TileType.Trees) continue;
                    bool other = false;
                    foreach (var next in Map.Neighbours(beside)) other |= !next.Equals(path[i]) && (Map[next] == TileType.Road || used.Contains(next));
                    if (!other) return true;
                }
            }
            return false;
        }

        private bool BuildDepotBeside(List<TileCoord> path, Func<TileCoord, TileCoord, bool> build)
        {
            // Not beside the stops at either end, which must stay straight.
            for (int i = 2; i < path.Count - 2; i++)
            {
                foreach (var beside in Map.Neighbours(path[i]))
                {
                    if (path.Contains(beside) || Map[beside] != TileType.Grass && Map[beside] != TileType.Trees) continue;
                    if (build(beside, path[i])) return true;
                }
            }
            return false;
        }

        private bool CanCarryRoad(TileCoord t) =>
            Map.Contains(t) && Map.IsFlat(t) && Map.LayersAt(t).Count == 0 && Map.TrackAt(t) == TrackPieces.None
            && (Map[t] == TileType.Grass || Map[t] == TileType.Trees || Map[t] == TileType.Road && !Map.IsBay(t));

        private List<StopSite> Sites(Predicate<TileCoord> near, List<SearchArea> areas)
        {
            var sites = new List<StopSite>();
            foreach (var tile in SiteSearchTiles(near, areas))
            {
                if (tile.X < 1 || tile.Y < 1 || tile.X >= Map.Width - 1 || tile.Y >= Map.Height - 1) continue;
                if (!CanCarryRoad(tile) || !near(tile) || StopAt(tile) != null || TruckStopAt(tile) != null) continue;
                foreach (var along in new[] { Side.East, Side.North })
                {
                    var before = Track.Next(tile, Track.Opposite(along));
                    var after = Track.Next(tile, along);
                    // No road may join it from the side.
                    bool side = false;
                    foreach (var beside in Map.Neighbours(tile))
                    {
                        side |= !beside.Equals(before) && !beside.Equals(after) && Map[beside] == TileType.Road;
                    }
                    if (!side && CanCarryRoad(before) && CanCarryRoad(after)) sites.Add(new StopSite(tile, along));
                }
            }
            return sites;
        }

        /// <summary>
        /// The way from a stop site at one place to one at the other, with a tile beyond each stop
        /// so that both stand on straight road. Null if there is none.
        /// </summary>
        private List<Stretch> PlanRoad(Predicate<TileCoord> atStart, Predicate<TileCoord> atEnd,
            List<SearchArea> startAreas, List<SearchArea> endAreas)
        {
            var starts = new List<(TileCoord, Side)>();
            foreach (var site in Sites(atStart, startAreas))
            {
                foreach (var heading in new[] { site.Along, Track.Opposite(site.Along) })
                {
                    starts.Add((Track.Next(site.Tile, heading), heading));
                }
            }
            var ends = new HashSet<(TileCoord, Side)>();
            var targets = new List<TileCoord>();
            foreach (var site in Sites(atEnd, endAreas))
            {
                ends.Add((site.Tile, site.Along));
                ends.Add((site.Tile, Track.Opposite(site.Along)));
                targets.Add(site.Tile);
            }

            var way = PlanWay(true, RailType.Rail, RoadVehicleType.FirstTruck.tilesPerSecond, starts, (t, heading) => ends.Contains((t, heading)), targets);
            if (way == null || way.Count == 0) return null;

            // Add the two stops and the tiles beyond them, which the search left out.
            var first = way[0];
            var back = Track.Opposite(first.Heading);
            var startStop = Track.Next(first.Tile, back);
            var last = way[way.Count - 1];
            var endStop = Track.Next(last.Span == null ? last.Tile : last.Span.Other(last.Tile), last.Exit);
            Stretch Straight(TileCoord t, Side heading) => new Stretch { Tile = t, Heading = heading, Exit = heading };
            way.Insert(0, Straight(startStop, first.Heading));
            way.Insert(0, Straight(Track.Next(startStop, back), first.Heading));
            way.Add(Straight(endStop, last.Exit));
            way.Add(Straight(Track.Next(endStop, last.Exit), last.Exit));

            // The two ends must not run over each other or the way between.
            if (CrossesItself(way)) return null;
            var tiles = new List<TileCoord>();
            foreach (var stretch in way)
            {
                tiles.Add(stretch.Tile);
                if (stretch.Span != null) tiles.Add(stretch.Span.Other(stretch.Tile));
            }
            return StraightAtStops(tiles) ? way : null;
        }

        /// <summary>Whether no other part of the way passes beside either stop.</summary>
        private static bool StraightAtStops(List<TileCoord> path)
        {
            foreach (int stop in new[] { 1, path.Count - 2 })
            {
                for (int i = 0; i < path.Count; i++)
                {
                    if (Math.Abs(i - stop) > 1 && path[i].ManhattanDistance(path[stop]) == 1) return false;
                }
            }
            return true;
        }
    }
}
