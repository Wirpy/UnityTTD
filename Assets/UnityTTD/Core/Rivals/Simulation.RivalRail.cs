using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityTTD.Core
{
    /// <summary>
    /// The railways of computer companies: a single line between two stations, with one train and
    /// a depot at the loading end.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>Shorter hauls are left to trucks.</summary>
        private const int ShortestRailHaul = 14;
        private const int RivalPlatformLength = 4;
        /// <summary>With the engine, as long as the platform.</summary>
        private const int RivalWagons = 5;
        private const float FairTrainSpeed = 2f;

        /// <summary>A platform to be, from the tile farthest from the line towards it.</summary>
        private readonly struct PlatformSite
        {
            public readonly TileCoord Tile;
            public readonly Side Along;

            public PlatformSite(TileCoord tile, Side along)
            {
                Tile = tile;
                Along = along;
            }

            public TileCoord At(int i)
            {
                Track.Offset(Along, out int x, out int y);
                return Tile.Offset(x * i, y * i);
            }
        }

        private bool BuildRailRoute(Industry source, string cargo)
        {
            // A railway costs too much to share a source with anyone.
            if (truckStops.Exists(s => source.Within(s.Tile, Settings.stopCatchmentTiles))
                || railStations.Exists(s => s.Tiles.Any(t => source.Within(t, Settings.stationCatchmentTiles)))) return false;
            var wagon = Cargo.Content.Cargo(cargo);
            var engine = RivalEngine();
            if (wagon == null || wagon.wagonCapacity <= 0 || engine == null) return false;
            var type = engine.railType;
            // Do not plan what could not be paid for.
            int train = engine.price + RivalWagons * wagon.wagonCost;
            if (Company.Money + MaxLoan - Company.Loan < Price(train + 40 * Settings.railCost)) return false;

            int reach = Settings.stationCatchmentTiles;
            var home = source.Cells[0];
            var from = PlatformSites(true, t => source.Within(t, reach));
            if (from.Count == 0) return false;
            var to = PlatformSites(false, t => home.ManhattanDistance(t) >= ShortestRailHaul && !source.Within(t, reach * 2) && Cargo.Accepts(t, reach, cargo));

            // The search begins past the near end of a platform and ends where one can begin,
            // so that a platform to unload at is entered from the end farthest from the line's own.
            var starts = new List<(TileCoord, Side)>();
            var startSite = new Dictionary<(TileCoord, Side), PlatformSite>();
            foreach (var site in from)
            {
                var entry = (site.At(RivalPlatformLength), site.Along);
                if (startSite.ContainsKey(entry)) continue;
                startSite.Add(entry, site);
                starts.Add(entry);
            }
            var ends = new HashSet<(TileCoord, Side)>();
            var targets = new List<TileCoord>();
            foreach (var site in to)
            {
                ends.Add((site.Tile, site.Along));
                targets.Add(site.Tile);
            }
            var way = PlanWay(false, type, engine.tilesPerSecond, starts, (t, heading) => ends.Contains((t, heading)), targets);
            if (way == null || way.Count == 0) return false;

            var start = startSite[(way[0].Tile, way[0].Heading)];
            var last = way[way.Count - 1];
            var lineEnd = last.Span == null ? last.Tile : last.Span.Other(last.Tile);
            var end = new PlatformSite(Track.Next(lineEnd, last.Exit), last.Exit);
            var depot = start.At(-1);
            if (Overlapping(way, start, end)) return false;

            int cost = SpanCosts(way, false, type) + train + Settings.depotCost
                + 2 * (Settings.platformCost + RivalPlatformLength * (Settings.stationCost + RailCost(type) + Settings.clearGrassCost));
            foreach (var stretch in way)
            {
                if (stretch.Span == null) cost += RailCost(type) + Settings.clearGrassCost;
            }
            if (!Afford(Price(cost) * 1.1)) return false;

            var built = new List<TileCoord>();
            bool Keep(CommandResult result, TileCoord tile)
            {
                if (result.Ok) built.Add(tile);
                return result.Ok;
            }

            bool done = Keep(BuildRailStation(start.Tile, start.At(RivalPlatformLength - 1), type), start.Tile)
                && Keep(BuildRailStation(end.Tile, end.At(RivalPlatformLength - 1), type), end.Tile)
                && Keep(BuildDepot(depot, type), depot);
            foreach (var stretch in way)
            {
                if (!done) break;
                var piece = Track.Joining(Track.Opposite(stretch.Heading), stretch.Exit);
                done = Keep(stretch.Span != null ? BuildPlannedSpan(stretch, false, type) : BuildRail(stretch.Tile, piece, type), stretch.Tile);
            }

            var wagons = new List<string>();
            for (int i = 0; i < RivalWagons; i++) wagons.Add(cargo);
            done = done && BuyTrain(depot, engine, wagons).Ok;
            if (!done)
            {
                // A line that cannot be finished is taken up again.
                foreach (var tile in built) RemoveRail(tile);
                return false;
            }
            var bought = trains[trains.Count - 1];
            AddOrder(bought, start.Tile);
            AddOrder(bought, end.Tile);
            SetFullLoad(bought, 0, true);
            StartStopTrain(bought);
            return true;
        }

        /// <summary>
        /// The engine that costs least to run among those on sale for plain or electric rail that
        /// keep up a fair speed, or else the fastest there is.
        /// </summary>
        private EngineType RivalEngine()
        {
            EngineType choice = null;
            foreach (var engine in Settings.engines)
            {
                if (!CanBuy(engine) || engine.railType != RailType.Rail && engine.railType != RailType.Electric) continue;
                bool fair = engine.tilesPerSecond >= FairTrainSpeed;
                if (choice == null || (choice.tilesPerSecond >= FairTrainSpeed
                    ? fair && engine.runningCostPerYear < choice.runningCostPerYear
                    : engine.tilesPerSecond > choice.tilesPerSecond)) choice = engine;
            }
            return choice;
        }

        /// <summary>
        /// Where a platform could go with one of its tiles near enough, with room before it for a
        /// depot if asked.
        /// </summary>
        private List<PlatformSite> PlatformSites(bool withDepot, Predicate<TileCoord> near)
        {
            var sites = new List<PlatformSite>();
            // Each tile is looked at many times over, so remember the answers.
            var room = new bool?[Map.Size * Map.Size];
            var nearby = new bool?[Map.Size * Map.Size];
            bool Room(TileCoord t) => room[t.Y * Map.Size + t.X] ?? (room[t.Y * Map.Size + t.X] = RoomForStation(t)).Value;
            bool Near(TileCoord t) => nearby[t.Y * Map.Size + t.X] ?? (nearby[t.Y * Map.Size + t.X] = near(t)).Value;
            for (int y = 0; y < Map.Size; y++)
            {
                for (int x = 0; x < Map.Size; x++)
                {
                    foreach (var along in Track.Sides)
                    {
                        var site = new PlatformSite(new TileCoord(x, y), along);
                        bool fits = true;
                        for (int i = withDepot ? -1 : 0; fits && i < RivalPlatformLength; i++)
                        {
                            var tile = site.At(i);
                            fits = Map.Contains(tile) && Room(tile) && Map.TileHeight(tile) == Map.TileHeight(site.Tile);
                        }
                        if (!fits) continue;
                        bool reaches = false;
                        for (int i = 0; !reaches && i < RivalPlatformLength; i++) reaches = Near(site.At(i));
                        if (reaches && AllowsNewStation(site.Tile).Ok) sites.Add(site);
                    }
                }
            }
            return sites;
        }

        /// <summary>Flat open ground with no station or stop beside it, which would be joined to the new one.</summary>
        private bool RoomForStation(TileCoord tile)
        {
            if (Map[tile] != TileType.Grass && Map[tile] != TileType.Trees) return false;
            if (!Map.IsFlat(tile) || Map.LayersAt(tile).Count > 0 || Map.SpanAt(tile) != null || Map.TrackAt(tile) != TrackPieces.None) return false;
            foreach (var next in Map.Neighbours(tile))
            {
                if (RailStationAt(next) != null || StopAt(next) != null || TruckStopAt(next) != null) return false;
            }
            return true;
        }

        /// <summary>Whether the line, its two platforms and its depot would get in each other's way.</summary>
        private static bool Overlapping(List<Stretch> way, PlatformSite start, PlatformSite end)
        {
            var used = new HashSet<TileCoord>();
            foreach (var stretch in way)
            {
                used.Add(stretch.Tile);
                if (stretch.Span == null) continue;
                used.Add(stretch.Span.Other(stretch.Tile));
                if (stretch.Span.Tunnel) continue;
                foreach (var tile in stretch.Span.Between()) used.Add(tile);
            }
            for (int i = -1; i < RivalPlatformLength; i++)
            {
                if (!used.Add(start.At(i))) return true;
            }
            for (int i = 0; i < RivalPlatformLength; i++)
            {
                if (!used.Add(end.At(i))) return true;
            }
            // Side by side the two would become one station.
            for (int i = 0; i < RivalPlatformLength; i++)
            {
                for (int j = 0; j < RivalPlatformLength; j++)
                {
                    if (start.At(i).ManhattanDistance(end.At(j)) <= 1) return true;
                }
            }
            return false;
        }
    }
}
