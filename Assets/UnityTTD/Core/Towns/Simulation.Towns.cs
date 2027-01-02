using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// How towns grow. Every so often a town walks out along its streets from the centre and
    /// either puts up one house or lays one more tile of road. Timings follow OpenTTD.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>A station counts as in use for this many rating periods after a visit.</summary>
        private const int ActivePeriods = 20;
        /// <summary>One OpenTTD day is 74 ticks, and a town counts its growth in units of 70 ticks.</summary>
        private const float TicksPerDay = 74f;
        private const float TicksPerTownTick = 70f;

        private readonly SortedDictionary<TileCoord, Town> townRoads = new SortedDictionary<TileCoord, Town>(TileOrder.ByRow);
        private readonly List<TileCoord> changedTiles = new List<TileCoord>();
        private GameRandom growth;

        /// <summary>Whether this road tile belongs to a town rather than to the company.</summary>
        public bool IsTownRoad(TileCoord tile) => townRoads.ContainsKey(tile);

        /// <summary>Tiles that have changed since this was last called, for the view to redraw.</summary>
        public List<TileCoord> TakeChangedTiles()
        {
            Map.changedTiles.UnionWith(changedTiles);
            var result = new List<TileCoord>(Map.changedTiles);
            Map.changedTiles.Clear();
            changedTiles.Clear();
            return result;
        }

        /// <summary>
        /// Tiles where trees grew, spread to plain grass or died of themselves since this was last
        /// called. Only the trees there look different, and these tiles are not in TakeChangedTiles.
        /// </summary>
        public List<TileCoord> TakeChangedWoods()
        {
            var result = new List<TileCoord>(Map.changedWoods);
            Map.changedWoods.Clear();
            return result;
        }

        private static GameRandom GrowthRandom(int seed) => new GameRandom(unchecked(seed * 71 + 13));

        private void StartTowns()
        {
            growth = GrowthRandom(Settings.seed);
            MarkTownStreets();
            LayOutTowns();
            UpdateHousesInReach();
            foreach (var town in Towns) DecideGrowth(town);
        }

        /// <summary>The streets each town starts with: the road running out from its centre.</summary>
        private void MarkTownStreets()
        {
            foreach (var town in Towns)
            {
                for (int i = -3; i <= 3; i++)
                {
                    foreach (var tile in new[] { town.Centre.Offset(i, 0), town.Centre.Offset(0, i) })
                    {
                        if (Map[tile] == TileType.Road) townRoads[tile] = town;
                    }
                }
            }
        }

        /// <summary>
        /// Seconds between one house or road and the next: shorter the more stations are in use,
        /// and the bigger the town already is.
        /// </summary>
        public float SecondsPerGrowth(Town town)
        {
            int active = 0;
            foreach (var used in StationsNear(town))
            {
                if (used) active++;
            }
            int[] waits = { 320, 420, 300, 220, 160, 100 };
            if (town.FundedMonths > 0) waits = new[] { 120, 120, 120, 100, 80, 60 };
            int wait = waits[Math.Min(active, waits.Length - 1)] >> Math.Max(0, Math.Min(4, Settings.townGrowthRate) - 1);
            if (town.City) wait /= 2;
            int townTicks = wait / (town.Houses / 50 + 1) + 1;
            return townTicks * TicksPerTownTick * (Settings.daySeconds / TicksPerDay);
        }

        /// <summary>A town with a station in use always grows. One without does so about one month in twelve.</summary>
        private void DecideGrowth(Town town)
        {
            bool served = false;
            foreach (var used in StationsNear(town)) served |= used;
            town.Growing = town.FundedMonths > 0 ||
                Settings.townGrowthRate > 0 && (served || growth.Next(12) == 0) && MeetsGrowthNeeds(town);
        }

        /// <summary>As in OpenTTD, a town in snow needs food to grow, and one in the desert food and water.</summary>
        private bool MeetsGrowthNeeds(Town town)
        {
            foreach (var need in GrowthNeeds(town))
            {
                if (!need.Delivered) return false;
            }
            return true;
        }

        /// <summary>The cargoes a town must be sent to grow, and whether each has come lately.</summary>
        public List<(string Cargo, bool Delivered)> GrowthNeeds(Town town)
        {
            var needs = new List<(string, bool)>();
            var zone = ZoneAt(town.Centre);
            if (zone == Zone.Normal) return needs;
            string name = zone == Zone.Snow ? "snow" : "desert";
            foreach (var cargo in Cargo.Content.cargo)
            {
                if (cargo.neededIn == null || Array.IndexOf(cargo.neededIn, name) < 0) continue;
                needs.Add((cargo.id, town.Supplied.TryGetValue(cargo.id, out var month) && MonthNumber - month <= MonthsSuppliesLast));
            }
            return needs;
        }

        /// <summary>
        /// While all the towns take their step, houses in reach are counted once at the end. Counting
        /// after every house stalls the game when many towns on a large map build at the same moment.
        /// </summary>
        private bool steppingTowns, housesChanged;

        private void HousesChanged()
        {
            if (steppingTowns) housesChanged = true;
            else CountChangedHouses();
        }

        private void StepTowns()
        {
            steppingTowns = true;
            StepBuildings();
            // Towns lay roads and houses here, never stations.
            stationsByTown = IndexStations();
            foreach (var town in Towns)
            {
                if (!town.Growing) continue;
                ConsiderRebuilding(town);
                town.Progress += StepSeconds / SecondsPerGrowth(town);
                if (town.Progress < 1f) continue;
                // After a failed try the town has another go soon rather than waiting a whole turn.
                town.Progress = Grow(town) ? 0f : 1f - Math.Min(1f, TicksPerTownTick * (Settings.daySeconds / TicksPerDay) / SecondsPerGrowth(town));
            }
            steppingTowns = false;
            stationsByTown = null;
            if (!housesChanged) return;
            housesChanged = false;
            CountChangedHouses();
        }

        /// <summary>Adds one building or one road tile to the town. False if the walk found no room.</summary>
        internal bool Grow(Town town, bool atOnce = false)
        {
            if (!FindStreet(town, out var at)) return false;

            int steps = 10 + town.Houses * 4 / 9;
            var previous = at;
            for (int i = 0; i < steps; i++)
            {
                var (dx, dy) = Directions[growth.Next(4)];
                var next = at.Offset(dx, dy);
                // No doubling back, so a walk gets to the ends of long streets.
                if (!Map.Contains(next) || next.Equals(previous)) continue;

                // Half the time a walk that comes to a bridge or tunnel carries on at the other end.
                var span = Map.SpanAt(at);
                if (span != null && townRoads.ContainsKey(at) && !span.Other(at).Equals(previous) && growth.Next(2) == 0)
                {
                    previous = at;
                    at = span.Other(at);
                    continue;
                }

                // Over a river or a railway, if the far side is worth reaching.
                if (span == null && (IsAcross(next) || IsOpenGround(next) && IsAcross(next.Offset(dx, dy))) && growth.Next(3) == 0)
                {
                    if (TryTownBridge(town, at, dx, dy)) return true;
                    continue;
                }

                if (Map[next] == TileType.Road)
                {
                    if (Map.IsBay(next)) continue;
                    // Walk on, but not into another town's streets.
                    if (!townRoads.TryGetValue(next, out var owner) || owner == town)
                    {
                        previous = at;
                        at = next;
                    }
                    continue;
                }

                if (Map[next] == TileType.House)
                {
                    // Fill in behind the street where houses already stand on most sides.
                    var behind = next.Offset(dx, dy);
                    if (HouseNeighbours(behind) >= 3 && TryBuildHouse(town, behind, atOnce)) return true;
                    continue;
                }

                // A street at the end of a bridge or tunnel is left as it is.
                if (Map.SpanAt(at) != null) continue;

                bool deadEnd = IsDeadEnd(at, out var from);
                bool ahead = deadEnd && at.X - from.X == dx && at.Y - from.Y == dy;
                if (ahead)
                {
                    // Carry the street on, turning now and then.
                    if (growth.Next(4) == 0)
                    {
                        int turn = growth.Next(2) == 0 ? 1 : -1;
                        if (TryLayTownRoad(town, at, -dy * turn, dx * turn)) return true;
                    }
                    if (growth.Next(4) == 0 && TryTownTunnel(town, at, dx, dy)) return true;
                    if (TryLayTownRoad(town, at, dx, dy)) return true;
                    continue;
                }

                if (growth.Next(10) < 6)
                {
                    if (TryBuildHouse(town, next, atOnce)) return true;
                }
                else if (TryLayTownRoad(town, at, dx, dy)) return true;
            }
            return false;
        }

        private static readonly (int, int)[] Directions = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        /// <summary>A road tile at or close to the centre. If the town has none left, it lays one.</summary>
        private bool FindStreet(Town town, out TileCoord street)
        {
            for (int reach = 0; reach <= 3; reach++)
            {
                for (int dy = -reach; dy <= reach; dy++)
                {
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        street = town.Centre.Offset(dx, dy);
                        if (Map.Contains(street) && Map[street] == TileType.Road) return true;
                    }
                }
            }
            street = town.Centre;
            if (CanLayTownRoad(street, 0, 0)) AddTownRoad(town, street);
            return false;
        }

        private bool IsDeadEnd(TileCoord tile, out TileCoord from)
        {
            int links = 0;
            from = tile;
            foreach (var next in Map.RoadLinks(tile))
            {
                links++;
                from = next;
            }
            return links == 1;
        }

        private bool IsOpenGround(TileCoord tile) =>
            Map.Contains(tile) && tile.X > 0 && tile.Y > 0 && tile.X < Map.Width - 1 && tile.Y < Map.Height - 1 &&
            (Map[tile] == TileType.Grass || Map[tile] == TileType.Trees) && Map.SpanAt(tile) == null && !Map.UnderBridge(tile);

        private int HouseNeighbours(TileCoord tile)
        {
            int count = 0;
            if (!Map.Contains(tile)) return 0;
            foreach (var next in Map.Neighbours(tile))
            {
                if (Map[next] == TileType.House) count++;
            }
            return count;
        }

        private bool TryBuildHouse(Town town, TileCoord tile, bool atOnce)
        {
            if (!IsOpenGround(tile) || NearestTown(tile) != town || OnGridStreet(town, tile)) return false;
            // On a slope a house stands on a foundation, unless the town flattens the ground first.
            if (!Map.IsFlat(tile) && !LevelTownLand(tile) && !TryFound(tile)) return false;
            RaiseBuilding(town, tile, 0, atOnce);
            return true;
        }

        /// <summary>
        /// Now and then a town digs or banks up a sloping tile to make it flat, as long as only
        /// open ground has to move. It costs the company nothing.
        /// </summary>
        private bool LevelTownLand(TileCoord tile)
        {
            if (growth.Next(4) != 0) return false;
            int low = Map.TileHeight(tile);
            // First try filling up to the higher corners, then cutting down to the lowest.
            return TryLevel(tile, low + 1) || TryLevel(tile, low);
        }

        private bool TryLevel(TileCoord tile, int height)
        {
            var corners = new[] { (tile.X, tile.Y), (tile.X + 1, tile.Y), (tile.X, tile.Y + 1), (tile.X + 1, tile.Y + 1) };
            var all = new Dictionary<(int, int), int>();
            foreach (var (x, y) in corners)
            {
                if (Map.CornerHeight(x, y) == height) continue;
                var moved = PlanHeightChange(x, y, height, forTown: true);
                // Small earthworks only.
                if (moved == null || moved.Count > 4) return false;
                foreach (var corner in moved) all[corner.Key] = corner.Value;
            }
            var before = new Dictionary<(int, int), int>();
            foreach (var corner in all)
            {
                before[corner.Key] = Map.CornerHeight(corner.Key.Item1, corner.Key.Item2);
                Map.SetCornerHeight(corner.Key.Item1, corner.Key.Item2, corner.Value);
            }
            if (!Map.IsFlat(tile) || !NoStepTooHigh(all.Keys))
            {
                foreach (var corner in before) Map.SetCornerHeight(corner.Key.Item1, corner.Key.Item2, corner.Value);
                return false;
            }
            foreach (var (x, y) in all.Keys)
            {
                for (int ty = y - 1; ty <= y; ty++)
                {
                    for (int tx = x - 1; tx <= x; tx++)
                    {
                        if (Map.Contains(new TileCoord(tx, ty))) changedTiles.Add(new TileCoord(tx, ty));
                    }
                }
            }
            return true;
        }

        private bool NoStepTooHigh(IEnumerable<(int, int)> corners)
        {
            foreach (var (x, y) in corners)
            {
                for (int ny = y - 1; ny <= y + 1; ny++)
                {
                    for (int nx = x - 1; nx <= x + 1; nx++)
                    {
                        if (Map.ContainsCorner(nx, ny) && Math.Abs(Map.CornerHeight(x, y) - Map.CornerHeight(nx, ny)) > 1) return false;
                    }
                }
            }
            return true;
        }

        private bool TryLayTownRoad(Town town, TileCoord from, int dx, int dy)
        {
            var tile = from.Offset(dx, dy);
            if (!IsOpenGround(tile) || NearestTown(tile) != town || !Map.Joins(from, tile)) return false;
            if (!FollowsGrid(town, tile, dx, dy)) return false;
            int apart = StreetGap(town.Layout);
            if (!CanLayTownRoad(tile, dx, dy, apart) && !(!Map.IsFlat(tile) && LevelTownLand(tile) && CanLayTownRoad(tile, dx, dy, apart))) return false;
            AddTownRoad(town, tile);
            return true;
        }

        private void AddTownRoad(Town town, TileCoord tile)
        {
            Map[tile] = TileType.Road;
            townRoads[tile] = town;
            changedTiles.Add(tile);
        }

        /// <summary>Whether the town may lay road here, going the given way.</summary>
        private bool CanLayTownRoad(TileCoord tile, int dx, int dy, int apart = 2)
        {
            if (!IsOpenGround(tile)) return false;
            if (!RoadFitsSlopes(tile, added: tile)) return false;
            if (JoinsCrossingAlongTrack(tile) || BendsIntoCrossing(tile, added: tile) || StopBends(added: tile)) return false;
            foreach (var next in Map.Neighbours(tile))
            {
                if (Map[next] == TileType.RoadDepot) return false;
            }

            bool Road(int x, int y) => Map.Contains(tile.Offset(x, y)) && Map[tile.Offset(x, y)] == TileType.Road;

            // No solid blocks of road, and never cut a diagonal road that passes this corner.
            foreach (int x in new[] { -1, 1 })
            {
                foreach (int y in new[] { -1, 1 })
                {
                    if (Road(x, 0) && Road(0, y)) return false;
                }
            }

            // No street running right alongside another, one or two tiles away.
            if (dx == 0 && dy == 0) return true;
            for (int side = -apart; side <= apart; side++)
            {
                if (side == 0) continue;
                int x = -dy * side, y = dx * side;
                if (Road(x, y) && (Road(x + dx, y + dy) || Road(x - dx, y - dy))) return false;
            }
            return true;
        }
    }
}
