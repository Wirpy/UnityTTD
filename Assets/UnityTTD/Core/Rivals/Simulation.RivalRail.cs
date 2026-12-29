using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityTTD.Core
{
    /// <summary>
    /// The railways of computer companies. Most are a loop: one track out and one back, with a
    /// station at each end, one-way signals and as many trains as the traffic needs. Where that
    /// will not fit, a single line with one train.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>Shorter hauls are left to trucks.</summary>
        private const int ShortestRailHaul = 14;
        private const int RivalPlatformLength = 4;
        /// <summary>With the engine, as long as the platform.</summary>
        private const int RivalWagons = 5;
        private const float FairTrainSpeed = 2f;
        private const int SignalSpacing = 5;
        private const int MostTrainsPerLine = 2;
        /// <summary>A line with two platforms at a station has room for one train more.</summary>
        private const int MostTrainsWithTwoPlatforms = 3;
        /// <summary>A second track costs too much on a haul longer than this.</summary>
        private const int LongestLoop = 30;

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
            if (wagon == null || wagon.wagonCapacity <= 0) return false;

            int reach = Settings.stationCatchmentTiles;
            var home = source.Cells[0];
            var to = Destinations(source, cargo, reach, ShortestRailHaul);
            return BuildRailway(t => source.Within(t, reach),
                t => home.ManhattanDistance(t) >= ShortestRailHaul && !source.Within(t, reach * 2) && Cargo.Accepts(t, reach, cargo),
                new List<SearchArea> { SearchArea.Around(source, reach) }, to, cargo, wagon.wagonCost);
        }

        /// <summary>
        /// Lays a railway between two places and runs a train on it, carrying a cargo, or people
        /// if it is null. Where there is room and money for it, the way back is a second track,
        /// so that signals let more trains follow each other round.
        /// </summary>
        private bool BuildRailway(Predicate<TileCoord> atStart, Predicate<TileCoord> atEnd,
            List<SearchArea> startAreas, List<SearchArea> endAreas, string cargo, int wagonCost)
        {
            var engine = RivalEngine(cargo);
            if (engine == null) return false;
            var type = engine.railType;
            // Do not plan what could not be paid for.
            int train = engine.price + RivalWagons * wagonCost;
            if (Company.Money + MaxLoan - Company.Loan < Price(train + 40 * Settings.railCost)) return false;

            var from = PlatformSites(true, atStart, startAreas);
            if (from.Count == 0) return false;
            var to = PlatformSites(false, atEnd, endAreas);

            // The search begins past the near end of a platform and ends before where one can begin,
            // so that a platform to unload at is entered from the end farthest from the line's own.
            // A straight tile is kept at each, where trains can be switched to a second platform.
            var starts = new List<(TileCoord, Side)>();
            var startSite = new Dictionary<(TileCoord, Side), PlatformSite>();
            foreach (var site in from)
            {
                var entry = (site.At(RivalPlatformLength + 1), site.Along);
                if (startSite.ContainsKey(entry) || !Map.Contains(entry.Item1) || !CanRunStraight(site.At(RivalPlatformLength), site.Along)) continue;
                startSite.Add(entry, site);
                starts.Add(entry);
            }
            var ends = new HashSet<(TileCoord, Side)>();
            var targets = new List<TileCoord>();
            foreach (var site in to)
            {
                if (!Map.Contains(site.At(-1)) || !CanRunStraight(site.At(-1), site.Along)) continue;
                ends.Add((site.At(-1), site.Along));
                targets.Add(site.At(-1));
            }
            // Nor a line too long to pay for, even if it ran straight.
            int shortest = int.MaxValue;
            foreach (var (tile, _) in starts)
            {
                foreach (var target in targets) shortest = Math.Min(shortest, tile.ManhattanDistance(target));
            }
            if (targets.Count == 0 || Company.Money + MaxLoan - Company.Loan < Price(train + shortest * RailCost(type))) return false;

            var way = PlanWay(false, type, engine.tilesPerSecond, starts, (t, heading) => ends.Contains((t, heading)), targets);
            if (way == null || way.Count == 0) return false;

            var start = startSite[(way[0].Tile, way[0].Heading)];
            var reached = way[way.Count - 1];
            var lineEnd = reached.Span == null ? reached.Tile : reached.Span.Other(reached.Tile);
            var end = new PlatformSite(Track.Next(Track.Next(lineEnd, reached.Exit), reached.Exit), reached.Exit);
            way.Insert(0, StraightOn(start.At(RivalPlatformLength), start.Along));
            var last = StraightOn(end.At(-1), end.Along);
            way.Add(last);
            if (CrossesItself(way) || Overlapping(way, start, end)) return false;

            int Cost(List<Stretch> line)
            {
                int sum = SpanCosts(line, false, type);
                foreach (var stretch in line)
                {
                    if (stretch.Span == null) sum += stretch.Free ? stretch.FreeCost : RailCost(type) + Settings.clearGrassCost;
                }
                return sum;
            }
            int basics = train + Settings.depotCost
                + 2 * (Settings.platformCost + RivalPlatformLength * (Settings.stationCost + RailCost(type) + Settings.clearGrassCost));

            // A second platform at each end, where there is room to lead trains off to it and back.
            var taken = new HashSet<TileCoord>();
            // Trains cannot turn 90 degrees, so a bend beside a switch rules out one side.
            var startSide = way.Count > LongestLoop ? null : SecondPlatform(way, start, taken, side => BendsAway(way[1].Exit, start.Along, side));
            var endSide = way.Count > LongestLoop ? null
                : SecondPlatform(way, end, taken, side => BendsAway(Track.Opposite(way[way.Count - 2].Heading), end.Along, side));
            var back = way.Count > LongestLoop ? null : PlanReturn(way, start, end, type, engine.tilesPerSecond, taken);
            if (back == null && taken.Count > 0)
            {
                // The way round matters more than the platforms.
                taken.Clear();
                startSide = endSide = null;
                back = way.Count > LongestLoop ? null : PlanReturn(way, start, end, type, engine.tilesPerSecond, taken);
            }
            if (back != null)
            {
                if (startSide.HasValue && !BendsAway(Track.Opposite(back[back.Count - 2].Heading), start.Along, startSide.Value)) startSide = null;
                if (endSide.HasValue && !BendsAway(back[1].Exit, end.Along, endSide.Value)) endSide = null;
            }
            var junction = back == null ? default : FindJunction(way, back, start, end, taken);
            if (back != null && (junction.Stretch == null
                || !Afford(Price(basics + Cost(way) + Cost(back) + (way.Count + back.Count) / SignalSpacing * Settings.signalCost) * 1.1)))
            {
                back = null;
            }
            if (back == null && !Afford(Price(basics + Cost(way)) * 1.1)) return false;
            // A single line has its depot behind the loading platform.
            var depot = back == null ? start.At(-1) : junction.Depot;

            // The second platforms only for a loop, and only if they can be paid for.
            int second = Settings.platformCost + RivalPlatformLength * (Settings.stationCost + RailCost(type) + Settings.clearGrassCost)
                + 4 * RailCost(type);
            if (back == null) startSide = endSide = null;
            else
            {
                double spare = Company.Money + MaxLoan - Company.Loan
                    - Price(basics + Cost(way) + Cost(back) + (way.Count + back.Count) / SignalSpacing * Settings.signalCost) * 1.1;
                if (startSide != null && (spare < Price(second) || !Afford(Price(basics + Cost(way) + Cost(back) + second)))) startSide = null;
                if (startSide != null) spare -= Price(second);
                int both = startSide == null ? second : 2 * second;
                if (endSide != null && (spare < Price(second) || !Afford(Price(basics + Cost(way) + Cost(back) + both)))) endSide = null;
            }

            var built = new List<TileCoord>();
            var shaped = new List<Stretch>();
            bool Keep(CommandResult result, TileCoord tile)
            {
                if (result.Ok) built.Add(tile);
                return result.Ok;
            }
            bool Lay(List<Stretch> line)
            {
                foreach (var stretch in line)
                {
                    var piece = Track.Joining(Track.Opposite(stretch.Heading), stretch.Exit);
                    if (stretch.Free)
                    {
                        if (!BuildPieceAt(stretch.Tile, piece, stretch.HeightA, stretch.HeightB, type).Ok) return false;
                        shaped.Add(stretch);
                    }
                    else if (!Keep(stretch.Span != null ? BuildPlannedSpan(stretch, false, type) : BuildRail(stretch.Tile, piece, type), stretch.Tile)) return false;
                }
                return true;
            }

            bool Platforms(PlatformSite site, Side? side)
            {
                var last = site.At(RivalPlatformLength - 1);
                if (side.HasValue) last = Track.Next(last, side.Value);
                if (!Keep(BuildRailStation(site.Tile, last, type), site.Tile)) return false;
                for (int i = 1; i < RivalPlatformLength; i++) built.Add(site.At(i));
                if (side.HasValue)
                {
                    for (int i = 0; i < RivalPlatformLength; i++) built.Add(Track.Next(site.At(i), side.Value));
                }
                return true;
            }
            // The track that leaves the line before a platform and joins it again after.
            bool Switches(PlatformSite site, Side? side)
            {
                if (!side.HasValue) return true;
                var along = site.Along;
                var before = site.At(-1);
                var after = site.At(RivalPlatformLength);
                return Keep(BuildRail(before, Track.Joining(Track.Opposite(along), side.Value), type), before)
                    && Keep(BuildRail(Track.Next(before, side.Value), Track.Joining(Track.Opposite(side.Value), along), type), Track.Next(before, side.Value))
                    && Keep(BuildRail(after, Track.Joining(side.Value, along), type), after)
                    && Keep(BuildRail(Track.Next(after, side.Value), Track.Joining(Track.Opposite(along), Track.Opposite(side.Value)), type), Track.Next(after, side.Value));
            }

            bool done = Platforms(start, startSide) && Platforms(end, endSide)
                && Lay(way) && (back == null || Lay(back))
                && Switches(start, startSide) && Switches(end, endSide);
            if (done && back != null)
            {
                var stretch = junction.Stretch;
                done = BuildRail(stretch.Tile, Track.Joining(junction.Side, stretch.Exit), type).Ok
                    && BuildRail(stretch.Tile, Track.Joining(Track.Opposite(stretch.Heading), junction.Side), type).Ok;
            }
            done = done && Keep(BuildDepot(depot, type), depot);
            if (done && back != null) done = SignalLine(way, junction.Stretch) && SignalLine(back, junction.Stretch);

            done = done && BuyRivalTrain(depot, engine, cargo, start.Tile, end.Tile);
            if (!done)
            {
                // A line that cannot be finished is taken up again, the newest first.
                for (int i = shaped.Count - 1; i >= 0; i--)
                {
                    var stretch = shaped[i];
                    RemoveFreeTrack(stretch.Tile, Track.Joining(Track.Opposite(stretch.Heading), stretch.Exit), stretch.HeightA, stretch.HeightB);
                }
                for (int i = built.Count - 1; i >= 0; i--)
                {
                    while (RemoveRail(built[i]).Ok && Map.TrackAt(built[i]) != TrackPieces.None)
                    {
                    }
                }
                return false;
            }
            return true;
        }

        private bool BuyRivalTrain(TileCoord depot, EngineType engine, string cargo, TileCoord from, TileCoord to)
        {
            var wagons = new List<string>();
            for (int i = 0; i < RivalWagons; i++) wagons.Add(cargo ?? "");
            if (!BuyTrain(depot, engine, wagons).Ok) return false;
            var train = trains[trains.Count - 1];
            AddOrder(train, from);
            AddOrder(train, to);
            if (cargo != null) SetFullLoad(train, 0, true);
            StartStopTrain(train);
            return true;
        }

        /// <summary>A second track from the far station round to the back of the first, or null.</summary>
        private List<Stretch> PlanReturn(List<Stretch> way, PlatformSite start, PlatformSite end, RailType type, float speed,
            HashSet<TileCoord> beside)
        {
            var taken = new HashSet<TileCoord>(beside);
            Occupy(way, taken);
            for (int i = 0; i < RivalPlatformLength; i++)
            {
                taken.Add(start.At(i));
                taken.Add(end.At(i));
            }
            var first = end.At(RivalPlatformLength);
            var final = start.At(-1);
            var starts = new List<(TileCoord, Side)> { (end.At(RivalPlatformLength + 1), end.Along) };
            if (!Map.Contains(starts[0].Item1) || !Map.Contains(final) || !CanRunStraight(first, end.Along) || !CanRunStraight(final, start.Along)
                || taken.Contains(first) || taken.Contains(final)) return null;
            // Neither switch tile may be run over on the way.
            taken.Add(first);
            // Nor may anything pass over the first track's shaped pieces or through its tunnels.
            var closed = new HashSet<TileCoord>();
            foreach (var stretch in way)
            {
                if (stretch.Free) closed.Add(stretch.Tile);
                else if (stretch.Span != null && stretch.Span.Tunnel) closed.UnionWith(stretch.Span.Between());
            }
            var back = PlanWay(false, type, speed, starts, (t, heading) => t.Equals(final) && heading == start.Along,
                new List<TileCoord> { final }, taken, closed);
            taken.Remove(first);
            if (back == null || back.Count == 0) return null;
            back.Insert(0, StraightOn(first, end.Along));
            back.Add(StraightOn(final, start.Along));
            if (CrossesItself(back)) return null;
            var used = new HashSet<TileCoord>();
            Occupy(back, used);
            for (int i = 1; i < back.Count - 1; i++)
            {
                var stretch = back[i];
                if (taken.Contains(stretch.Tile) || stretch.Span != null && taken.Contains(stretch.Span.Other(stretch.Tile))) return null;
            }
            return back;
        }

        private static void Occupy(List<Stretch> way, HashSet<TileCoord> used)
        {
            foreach (var stretch in way)
            {
                used.Add(stretch.Tile);
                if (stretch.Span == null) continue;
                used.Add(stretch.Span.Other(stretch.Tile));
                if (stretch.Span.Tunnel) continue;
                foreach (var tile in stretch.Span.Between()) used.Add(tile);
            }
        }

        private static Stretch StraightOn(TileCoord tile, Side heading) => new Stretch { Tile = tile, Heading = heading, Exit = heading };

        private bool CanRunStraight(TileCoord tile, Side heading) => Map.Contains(tile) && GroundWeight(false, tile, heading, heading) >= 0;

        /// <summary>
        /// Whether a second platform to this side can be reached past the line's next tile out from
        /// the switch, which leads off <paramref name="towards"/>.
        /// </summary>
        private static bool BendsAway(Side towards, Side along, Side side) =>
            towards == along || towards == Track.Opposite(along) || towards != side;

        /// <summary>
        /// Which side of a platform another could go, with a tile at each end to switch trains over,
        /// or null. The tiles to that side are added to <paramref name="taken"/>; the two on the line
        /// itself belong to one track or the other already.
        /// </summary>
        private Side? SecondPlatform(List<Stretch> way, PlatformSite site, HashSet<TileCoord> taken, Predicate<Side> suits)
        {
            var used = new HashSet<TileCoord>(taken);
            Occupy(way, used);
            for (int i = 0; i < RivalPlatformLength; i++) used.Add(site.At(i));
            var before = site.At(-1);
            var after = site.At(RivalPlatformLength);
            int height = Map.TileHeight(site.Tile);
            bool Level(TileCoord t) => Map.Contains(t) && Map.IsFlat(t) && Map.TileHeight(t) == height;
            if (!Level(before) || !Level(after)) return null;
            foreach (var side in Track.Sides)
            {
                if (side == site.Along || side == Track.Opposite(site.Along) || !suits(side)) continue;
                var tiles = new List<TileCoord>();
                for (int i = -1; i <= RivalPlatformLength; i++) tiles.Add(Track.Next(site.At(i), side));
                if (!tiles.TrueForAll(t => Level(t) && !used.Contains(t) && RoomForStation(t))) continue;
                taken.UnionWith(tiles);
                return side;
            }
            return null;
        }

        /// <summary>Where a depot can branch off a two-track line.</summary>
        private (Stretch Stretch, Side Side, TileCoord Depot) FindJunction(List<Stretch> way, List<Stretch> back, PlatformSite start, PlatformSite end,
            HashSet<TileCoord> beside)
        {
            var used = new HashSet<TileCoord>(beside);
            Occupy(way, used);
            Occupy(back, used);
            for (int i = 0; i < RivalPlatformLength; i++)
            {
                used.Add(start.At(i));
                used.Add(end.At(i));
            }
            bool Plain(Stretch s) => s.Span == null && !s.Free && s.Heading == s.Exit;
            // The way back ends beside the loading platform, which is the best place for it.
            foreach (var line in new[] { back, way })
            {
                for (int i = line.Count - 2; i >= 1; i--)
                {
                    var stretch = line[i];
                    if (!Plain(stretch) || !Plain(line[i - 1]) || !Plain(line[i + 1]) || beside.Contains(stretch.Tile)) continue;
                    if (Map[stretch.Tile] != TileType.Grass && Map[stretch.Tile] != TileType.Trees || !Map.IsFlat(stretch.Tile)) continue;
                    foreach (var side in Track.Sides)
                    {
                        if (side == stretch.Exit || side == Track.Opposite(stretch.Exit)) continue;
                        var depot = Track.Next(stretch.Tile, side);
                        if (!Map.Contains(depot) || used.Contains(depot) || !Map.IsFlat(depot) || Map.LayersAt(depot).Count > 0) continue;
                        if (Map[depot] != TileType.Grass && Map[depot] != TileType.Trees || !Map.Joins(stretch.Tile, depot)) continue;
                        // Only the line it belongs to may run past its door.
                        bool alone = true;
                        foreach (var next in Map.Neighbours(depot))
                        {
                            alone &= next.Equals(stretch.Tile) || Map.TrackAt(next) == TrackPieces.None && !used.Contains(next);
                        }
                        if (alone) return (stretch, side, depot);
                    }
                }
            }
            return default;
        }

        /// <summary>Puts one-way path signals along a track, and one before it reaches the next station.</summary>
        private bool SignalLine(List<Stretch> line, Stretch junction)
        {
            var places = new List<Stretch>();
            foreach (var stretch in line)
            {
                if (stretch != junction && stretch.Span == null && !stretch.Free && Map[stretch.Tile] == TileType.Rail && !Map.HasTram(stretch.Tile)
                    && Track.Count(Map.TrackAt(stretch.Tile)) == 1) places.Add(stretch);
            }
            if (places.Count == 0) return false;
            for (int i = 0; i < places.Count; i++)
            {
                if (i % SignalSpacing != 0 && i != places.Count - 1) continue;
                if (!Pay(Settings.signalCost).Ok) return false;
                signals[places[i].Tile] = new Signal(places[i].Exit, true, SignalType.Path, BuildsSemaphores);
                Map.changedTiles.Add(places[i].Tile);
            }
            return true;
        }

        /// <summary>Buys another train for a two-track line where cargo or people are piling up.</summary>
        private bool AddTrainWhereNeeded()
        {
            foreach (var first in trains)
            {
                if (first.Owner != acting.Id || first.Orders.All.Count < 2 || first.Wagons.Count == 0) continue;
                if (!depots.TryGetValue(first.Depot, out var door)) continue;
                // Only a depot on a branch belongs to a line with room for more than one train.
                var junction = Track.Next(first.Depot, door);
                if (!Map.Contains(junction) || Track.Count(Map.TrackAt(junction)) < 3) continue;
                var station = RailStationAt(first.Orders.All[0].Tile);
                var engine = RivalEngine(first.Wagons[0].IsCarriage ? null : first.Wagons[0].CargoId);
                if (engine == null || station == null || !RailTypes.Runs(engine.railType, Map.RailTypeAt(first.Depot))) continue;
                int running = 0;
                foreach (var train in trains)
                {
                    if (train.Owner == acting.Id && train.Depot.Equals(first.Depot)) running++;
                }
                bool wide = station.Tiles.Count() > RivalPlatformLength || RailStationAt(first.Orders.All[1].Tile)?.Tiles.Count() > RivalPlatformLength;
                if (running >= (wide ? MostTrainsWithTwoPlatforms : MostTrainsPerLine) || trains.Exists(t => t.State == TrainState.InDepot && t.Depot.Equals(first.Depot))) continue;

                var wagon = first.Wagons[0];
                int waiting = wagon.IsCarriage ? station.Waiting : station.Cargo.Waiting(wagon.CargoId);
                // Only out of earnings, and only once the line has shown that it pays.
                // Plenty left behind while none is there to take it.
                if (waiting < RivalWagons * WagonCapacity(wagon) / 3 || first.ProfitLastYear <= 0) continue;
                if (trains.Exists(t => t.Depot.Equals(first.Depot) && t.State == TrainState.Loading && station.Covers(t.Path[t.Path.Count - 1].Tile))) continue;
                int price = engine.price + RivalWagons * (wagon.IsCarriage ? Settings.carriagePrice : Cargo.Content.Cargo(wagon.CargoId).wagonCost);
                return Company.Money >= Price(price)
                    && BuyRivalTrain(first.Depot, engine, wagon.IsCarriage ? null : wagon.CargoId, first.Orders.All[0].Tile, first.Orders.All[1].Tile);
            }
            return false;
        }

        /// <summary>
        /// The engine that costs least to run among those on sale for plain or electric rail that
        /// keep up a fair speed, or else the fastest there is. Multiple units, which have seats of
        /// their own, are left out for cargo.
        /// </summary>
        private EngineType RivalEngine(string cargo)
        {
            EngineType choice = null;
            foreach (var engine in Settings.engines)
            {
                if (!CanBuy(engine) || cargo != null && engine.passengers > 0 || engine.railType != RailType.Rail && engine.railType != RailType.Electric) continue;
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
        private List<PlatformSite> PlatformSites(bool withDepot, Predicate<TileCoord> near, List<SearchArea> areas)
        {
            var sites = new List<PlatformSite>();
            // Each tile is looked at many times over, so remember the answers.
            var room = new Dictionary<TileCoord, bool>();
            var nearby = new Dictionary<TileCoord, bool>();
            bool Room(TileCoord t) => room.TryGetValue(t, out var known) ? known : room[t] = RoomForStation(t);
            bool Near(TileCoord t) => nearby.TryGetValue(t, out var known) ? known : nearby[t] = near(t);
            foreach (var corner in SiteSearchTiles(near, areas))
            {
                foreach (var along in Track.Sides)
                {
                    var site = new PlatformSite(corner, along);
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
