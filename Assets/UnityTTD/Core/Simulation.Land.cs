using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// What the company does to land itself: levelling, foundations, planting, buying, signs and
    /// its headquarters.
    /// </summary>
    public partial class Simulation
    {
        private const string Cliff = "That would meet a cliff. Level the land first.";

        private readonly List<Sign> signs = new List<Sign>();

        public IReadOnlyList<Sign> Signs => signs;

        /// <summary>Ground the company may build on: open, or its own land.</summary>
        private bool OpenForCompany(TileCoord tile) =>
            Map[tile] == TileType.Grass || Map[tile] == TileType.Trees
            || Map[tile] == TileType.OwnedLand && Map.OwnerAt(tile) == acting.Id;

        /// <summary>What clearing open ground costs. Bought land has been cleared already.</summary>
        private int ClearCost(TileCoord tile) =>
            Map[tile] == TileType.Trees ? Settings.clearTreesCost : Map[tile] == TileType.Grass ? GrassCost(tile) : 0;

        /// <summary>
        /// The tiles of a rectangle from one corner to the other: square to the map, or, as with
        /// Ctrl in OpenTTD, turned half a right angle to it.
        /// </summary>
        public static IEnumerable<TileCoord> Area(TileCoord from, TileCoord to, bool diagonal = false)
        {
            if (diagonal)
            {
                int u1 = from.X + from.Y, u2 = to.X + to.Y, v1 = from.X - from.Y, v2 = to.X - to.Y;
                int low = Math.Min(u1, u2), high = Math.Max(u1, u2), left = Math.Min(v1, v2), right = Math.Max(v1, v2);
                for (int u = low; u <= high; u++)
                {
                    for (int v = left; v <= right; v++)
                    {
                        // Both sums of a tile's two numbers are odd or both even.
                        if (((u + v) & 1) == 0) yield return new TileCoord((u + v) >> 1, (u - v) >> 1);
                    }
                }
                yield break;
            }
            for (int y = Math.Min(from.Y, to.Y); y <= Math.Max(from.Y, to.Y); y++)
            {
                for (int x = Math.Min(from.X, to.X); x <= Math.Max(from.X, to.X); x++) yield return new TileCoord(x, y);
            }
        }

        /// <summary>
        /// Brings every corner of a rectangle of tiles to one height, as far as the money and
        /// whatever is in the way allow, and fills in water and bog that already lies at that height.
        /// It succeeds if any land changed.
        /// </summary>
        public CommandResult LevelLand(TileCoord from, TileCoord to, int height, bool diagonal = false)
        {
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");
            if (height < 0 || height > GameMap.MaxHeight) return CommandResult.Fail("Land cannot go there.");
            bool moved = false;
            var problem = CommandResult.Fail("That land is already level.");
            var corners = new List<(int x, int y)>();
            var seen = new HashSet<(int, int)>();
            foreach (var tile in Area(from, to, diagonal))
            {
                if (!Map.Contains(tile)) continue;
                for (int y = tile.Y; y <= tile.Y + 1; y++)
                {
                    for (int x = tile.X; x <= tile.X + 1; x++)
                    {
                        if (seen.Add((x, y))) corners.Add((x, y));
                    }
                }
            }
            corners.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            foreach (var (x, y) in corners)
            {
                while (Map.CornerHeight(x, y) != height)
                {
                    var result = ChangeHeight(x, y, Math.Sign(height - Map.CornerHeight(x, y)));
                    if (!result.Ok)
                    {
                        problem = result;
                        break;
                    }
                    moved = true;
                }
            }
            foreach (var tile in Area(from, to, diagonal))
            {
                if (!Map.Contains(tile) || !Map.IsFlat(tile) || Map.TileHeight(tile) != height) continue;
                if (Map.CoverAt(tile) == GroundCover.Bog)
                {
                    Map.SetCover(tile, GroundCover.None);
                    moved = true;
                }
                if (!Drainable(tile)) continue;
                var paid = Pay(DrainCost(tile));
                if (!paid.Ok)
                {
                    problem = paid;
                    break;
                }
                Drain(tile);
                moved = true;
            }
            return moved ? CommandResult.Success : problem;
        }

        /// <summary>Plants trees on the open grass in a rectangle, which councils like a little.</summary>
        public CommandResult PlantTrees(TileCoord from, TileCoord to, bool diagonal = false, int species = -1)
        {
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");
            var problem = CommandResult.Fail("Trees can only be planted on open grass.");
            bool planted = false;
            foreach (var tile in Area(from, to, diagonal))
            {
                if (!CanPlant(tile)) continue;
                var result = Pay(Settings.plantTreesCost);
                if (!result.Ok) return planted ? CommandResult.Success : result;
                PutTrees(tile, species);
                AuthorityAt(tile)?.ChangeRating(acting.Id, 7, 220);
                planted = true;
            }
            return planted ? CommandResult.Success : problem;
        }

        private bool CanPlant(TileCoord tile) =>
            Map.Contains(tile) && Map[tile] == TileType.Grass && Map.CoverAt(tile) != GroundCover.Rocks && Map.CoverAt(tile) != GroundCover.Crag
            && Map.SpanAt(tile) == null && !Map.UnderBridge(tile);

        /// <summary>How far from its middle a scattered forest reaches.</summary>
        private const int ForestReach = 7;

        /// <summary>
        /// Plants a loose wood around a tile, thick in the middle and thin at the edge, as far as
        /// the money goes.
        /// </summary>
        public CommandResult ScatterForest(TileCoord centre, int species = -1)
        {
            if (!Map.Contains(centre)) return CommandResult.Fail("That is outside the map.");
            var problem = CommandResult.Fail("Trees can only be planted on open grass.");
            bool planted = false;
            for (int dy = -ForestReach; dy <= ForestReach; dy++)
            {
                for (int dx = -ForestReach; dx <= ForestReach; dx++)
                {
                    var tile = centre.Offset(dx, dy);
                    int far = dx * dx + dy * dy, edge = ForestReach * ForestReach;
                    // Worked out from the tile and the day, so that every computer gets the same wood.
                    uint scrambled = unchecked((uint)(tile.X * 73856093) ^ (uint)(tile.Y * 19349663) ^ (uint)(Today * 83492791));
                    if (far > edge || (scrambled >> 7) % 100 >= 85 - 70 * far / edge || !CanPlant(tile)) continue;
                    var result = Pay(Settings.plantTreesCost);
                    if (!result.Ok) return planted ? CommandResult.Success : result;
                    PutTrees(tile, species);
                    AuthorityAt(tile)?.ChangeRating(acting.Id, 7, 220);
                    planted = true;
                }
            }
            return planted ? CommandResult.Success : problem;
        }

        /// <summary>Buys the open ground in a rectangle, so that towns cannot build there.</summary>
        public CommandResult BuyLand(TileCoord from, TileCoord to, bool diagonal = false)
        {
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");
            var problem = CommandResult.Fail("Only open ground can be bought.");
            bool bought = false;
            foreach (var tile in Area(from, to, diagonal))
            {
                if (!Map.Contains(tile)) continue;
                var type = Map[tile];
                if (type != TileType.Grass && type != TileType.Trees || Map.LayersAt(tile).Count > 0) continue;
                var result = Pay(Settings.buyLandCost + (type == TileType.Trees ? Settings.clearTreesCost : GrassCost(tile)));
                if (!result.Ok) return bought ? CommandResult.Success : result;
                if (type == TileType.Trees) TreesCleared(tile);
                Map[tile] = TileType.OwnedLand;
                Map.SetOwner(tile, acting.Id);
                bought = true;
            }
            return bought ? CommandResult.Success : problem;
        }

        public CommandResult SellLand(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.OwnedLand) return CommandResult.Fail("You do not own that land.");
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            Company.Spend(-Settings.sellLandRefund);
            Map.SetOwner(tile, Nobody);
            Map[tile] = TileType.Grass;
            return CommandResult.Success;
        }

        public Sign SignAt(TileCoord tile) => signs.Find(s => s.Tile.Equals(tile));

        public CommandResult PlaceSign(TileCoord tile, string text)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            if (SignAt(tile) != null) return CommandResult.Fail("There is already a sign there.");
            text = Tidy(text);
            if (text.Length == 0) return CommandResult.Fail("Write something on the sign.");
            int id = 1;
            foreach (var sign in signs) id = Math.Max(id, sign.Id + 1);
            signs.Add(new Sign(id, tile, text) { Owner = acting.Id });
            return CommandResult.Success;
        }

        /// <summary>Writes new text on a sign, or with no text takes it down.</summary>
        public CommandResult RenameSign(int id, string text)
        {
            var sign = signs.Find(s => s.Id == id);
            if (sign == null) return CommandResult.Fail("That sign is gone.");
            var allowed = MayChange(sign.Owner);
            if (!allowed.Ok) return allowed;
            text = Tidy(text);
            if (text.Length == 0) signs.Remove(sign);
            else sign.Text = text;
            return CommandResult.Success;
        }

        private static string Tidy(string text)
        {
            text = (text ?? "").Trim();
            return text.Length > Sign.MaxLength ? text.Substring(0, Sign.MaxLength) : text;
        }

        /// <summary>No two companies may have the same colour, as in OpenTTD.</summary>
        public CommandResult SetCompanyColour(CompanyColour colour)
        {
            if (!Enum.IsDefined(typeof(CompanyColour), colour)) return CommandResult.Fail("There is no such colour.");
            var other = companies.Find(c => c != Company && c.Colour == colour);
            if (other != null) return CommandResult.Fail($"{other.Name} has that colour.");
            Company.Colour = colour;
            for (int y = 0; y < Map.Height; y++)
            {
                for (int x = 0; x < Map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (Map[tile] == TileType.Headquarters || Map[tile] == TileType.OwnedLand) changedTiles.Add(tile);
                }
            }
            return CommandResult.Success;
        }

        public static IEnumerable<TileCoord> HeadquartersTiles(TileCoord corner) => Area(corner, corner.Offset(1, 1));

        /// <summary>
        /// Builds the 2 by 2 headquarters, with this as its south-west tile. A company has one;
        /// building it somewhere else moves it, at 1% of the company's value, as in OpenTTD.
        /// </summary>
        public CommandResult BuildHeadquarters(TileCoord corner)
        {
            if (!Map.Contains(corner) || !Map.Contains(corner.Offset(1, 1))) return CommandResult.Fail("That is outside the map.");
            var old = Company.Headquarters;
            if (old.HasValue && old.Value.Equals(corner)) return CommandResult.Fail("Your headquarters is already there.");

            var sloping = new List<TileCoord>();
            int level = Map.IsFlat(corner) ? Map.TileHeight(corner) : Map.HighestCorner(corner);
            int cost = old.HasValue ? (int)(Math.Max(0, CompanyValue(Company)) / 100) : 0;
            foreach (var tile in HeadquartersTiles(corner))
            {
                var type = Map[tile];
                // It may move onto part of where it stands now.
                bool own = type == TileType.Headquarters && Map.OwnerAt(tile) == acting.Id;
                if (!own && !OpenForCompany(tile)) return CommandResult.Fail("Headquarters needs 2 by 2 tiles of open ground.");
                if (Map.LayersAt(tile).Count > 0 || Map.SpanAt(tile) != null) return CommandResult.Fail("A bridge or tunnel is in the way.");
                if ((Map.IsFlat(tile) ? Map.TileHeight(tile) : Map.HighestCorner(tile)) != level) return CommandResult.Fail(NeedsFlat);
                if (!Map.IsFlat(tile)) sloping.Add(tile);
                if (type == TileType.Trees) cost += Settings.clearTreesCost;
                else if (type != TileType.Headquarters) cost += GrassCost(tile);
            }
            cost += sloping.Count * Settings.foundationCost;
            var result = Pay(cost);
            if (!result.Ok) return result;

            if (old.HasValue)
            {
                foreach (var tile in HeadquartersTiles(old.Value))
                {
                    Map.SetOwner(tile, Nobody);
                    Map[tile] = TileType.Grass;
                    changedTiles.Add(tile);
                }
            }
            foreach (var tile in HeadquartersTiles(corner))
            {
                if (Map[tile] == TileType.Trees) TreesCleared(tile);
                Map[tile] = TileType.Headquarters;
                Map.SetOwner(tile, acting.Id);
                changedTiles.Add(tile);
            }
            foreach (var tile in sloping) Map.SetFoundation(tile, true);
            Company.Headquarters = corner;
            GrowHeadquarters();
            return result;
        }

        private void GrowHeadquarters()
        {
            if (!Company.Headquarters.HasValue) return;
            int score = PerformanceScore(Company), level = 0;
            foreach (int needed in new[] { 170, 350, 520, 720 })
            {
                if (score >= needed) level++;
            }
            if (level <= Company.HeadquartersLevel) return;
            Company.HeadquartersLevel = level;
            changedTiles.AddRange(HeadquartersTiles(Company.Headquarters.Value));
        }

        /// <summary>The tiles that road or track on a tile carries on to.</summary>
        private List<TileCoord> Connections(TileCoord tile)
        {
            var found = Map[tile] == TileType.Road ? new List<TileCoord>(Map.RoadLinks(tile)) : new List<TileCoord>();
            foreach (var side in Track.Sides)
            {
                var next = Track.Next(tile, side);
                if (!Track.Touches(Map.TrackAt(tile), side) || !Map.Contains(next) || !Map.Joins(tile, next)) continue;
                if (HasTrackFacing(next, Track.Opposite(side))) found.Add(next);
            }
            return found;
        }

        private bool HasTrackFacing(TileCoord tile, Side side) =>
            depots.TryGetValue(tile, out var door) ? door == side : Track.Touches(Map.TrackAt(tile), side);

        /// <summary>
        /// Puts a foundation under a sloping tile, unless that would break off road or track which
        /// runs up into it.
        /// </summary>
        private bool TryFound(TileCoord tile)
        {
            if (Map.IsFlat(tile)) return false;
            var was = BedAt(tile);
            var before = Connections(tile);
            Map.SetFoundation(tile, true);
            var after = Connections(tile);
            if (before.TrueForAll(after.Contains)) return true;
            Lay(tile, was);
            return false;
        }

        private void Unfound(IEnumerable<TileCoord> tiles)
        {
            foreach (var tile in tiles) Map.SetFoundation(tile, false);
        }

        /// <summary>Road that may have its bed changed to meet a new neighbour.</summary>
        private bool PlainRoad(TileCoord tile) => Map[tile] == TileType.Road && Map.TrackAt(tile) == TrackPieces.None
            && Map.SpanAt(tile) == null && Map.LayersAt(tile).Count == 0 && !Map.IsBay(tile) && !IsRoadWaypoint(tile)
            && StopAt(tile) == null && TruckStopAt(tile) == null && MayChange(Map.RoadOwnerAt(tile)).Ok;

        private bool PlainTrack(TileCoord tile) => Map[tile] == TileType.Rail && GroundStationAt(tile) == null
            && Map.SpanAt(tile) == null && Map.LayersAt(tile).Count == 0 && !IsRailWaypoint(tile) && !OnCurve(tile)
            && MayChange(Map.OwnerAt(tile)).Ok;

        /// <summary>
        /// Gives a new road tile the ramp or foundation it needs, and road beside it likewise where
        /// it would not meet the new tile otherwise. <paramref name="changed"/> lists what was there
        /// before. False, with nothing changed, if the road would not fit.
        /// </summary>
        private bool FoundRoad(TileCoord tile, List<(TileCoord tile, Bed was)> changed)
        {
            var near = new List<TileCoord>();
            var links = new Dictionary<TileCoord, List<TileCoord>>();
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var at = tile.Offset(dx, dy);
                    if (!Map.Contains(at) || Map[at] != TileType.Road || at.Equals(tile)) continue;
                    near.Add(at);
                    links[at] = new List<TileCoord>(Map.RoadLinks(at));
                }
            }

            var own = RoadBed(tile, tile);
            if (own == null) return false;
            Reshape(tile, own.Value, changed);

            foreach (var at in near)
            {
                bool meets = Map.Joins(tile, at) && RoadTileFits(at, tile, null);
                if (meets || !PlainRoad(at) || !(RoadBed(at, tile) is Bed bed)) continue;
                Reshape(at, bed, changed);
            }

            bool fits = RoadFitsSlopes(tile, added: tile);
            // Road never steps up or down where it carries on.
            foreach (var next in Map.RoadLinks(tile, added: tile, anyHeight: true)) fits &= Map.Joins(tile, next);
            // A foundation must not cut off a street that was joined before, except where the new
            // road itself now turns a diagonal into two straight steps.
            foreach (var pair in links)
            {
                var now = new List<TileCoord>(Map.RoadLinks(pair.Key, added: tile));
                fits &= pair.Value.TrueForAll(t => now.Contains(t) || t.X != pair.Key.X && t.Y != pair.Key.Y);
            }
            if (fits) return true;
            Unreshape(changed);
            changed.Clear();
            return false;
        }

        private void Reshape(TileCoord tile, Bed bed, List<(TileCoord tile, Bed was)> changed)
        {
            var was = BedAt(tile);
            if (was.Same(bed)) return;
            changed.Add((tile, was));
            Lay(tile, bed);
        }

        private void Unreshape(List<(TileCoord tile, Bed was)> changed)
        {
            for (int i = changed.Count - 1; i >= 0; i--) Lay(changed[i].tile, changed[i].was);
        }

        /// <summary>
        /// Refits track next to a new piece that a foundation from before these rules holds a step
        /// above or below it.
        /// </summary>
        private void MeetTrack(TileCoord tile, TrackPieces piece, List<(TileCoord tile, Bed was)> changed)
        {
            Track.Ends(piece, out var a, out var b);
            foreach (var side in new[] { a, b })
            {
                var next = Track.Next(tile, side);
                if (!Map.Contains(next) || Map.Joins(tile, next) || !HasTrackFacing(next, Track.Opposite(side))) continue;
                if (!PlainTrack(next)) continue;
                foreach (var other in new[] { TrackBed(next, Map.TrackAt(next)), IsBareSlope(next) ? new Bed(false) : (Bed?)null })
                {
                    if (!(other is Bed bed)) continue;
                    var was = BedAt(next);
                    var before = Connections(next);
                    Lay(next, bed);
                    var after = Connections(next);
                    if (Map.Joins(tile, next) && before.TrueForAll(after.Contains))
                    {
                        changed.Add((next, was));
                        break;
                    }
                    Lay(next, was);
                }
            }
        }

        /// <summary>Whether a new road tile would only run up against a step left by a foundation.</summary>
        private bool RoadMeetsCliff(TileCoord tile)
        {
            bool cliff = false;
            foreach (var next in Map.Neighbours(tile))
            {
                cliff |= Map[next] == TileType.Road && !Map.Joins(tile, next);
            }
            if (!cliff) return false;
            foreach (var _ in Map.RoadLinks(tile, added: tile)) return false;
            return true;
        }

        /// <summary>Whether new track would run up against a step left by a foundation.</summary>
        private bool TrackMeetsCliff(TileCoord tile, TrackPieces piece)
        {
            Track.Ends(piece, out var a, out var b);
            foreach (var side in new[] { a, b })
            {
                var next = Track.Next(tile, side);
                if (Map.Contains(next) && HasTrackFacing(next, Track.Opposite(side)) && !Map.Joins(tile, next)) return true;
            }
            return false;
        }

        /// <summary>Gives a road vehicle what it has to look out for on the way.</summary>
        private void Watch(RoadVehicle vehicle)
        {
            vehicle.OpenToPass = OpenToPass;
            vehicle.Ground = Map;
            vehicle.Over = (from, to) => Map.FreeRoadBetween(from, to, vehicle is Tram);
            vehicle.TileClosed = tile => CrossingClosed(tile) || Map.HasRoadWorks(tile);
            vehicle.Uphill = (from, to) => Map.SpanAt(from) == null && Map.SpanAt(to) == null
                && Map.SurfaceHeight(to.X + 0.5f, to.Y + 0.5f) - Map.SurfaceHeight(from.X + 0.5f, from.Y + 0.5f) > 0.25f;
            vehicle.SpeedLimit = (from, to) =>
            {
                var span = Map.SpanAt(from);
                return span != null && span.Other(from).Equals(to) ? span.SpeedLimit : float.MaxValue;
            };
        }

        /// <summary>
        /// Straight road on to the far side from <paramref name="from"/>, with no junction, stop,
        /// bridge or tunnel: somewhere one vehicle may go past another.
        /// </summary>
        private bool OpenToPass(TileCoord tile, TileCoord from)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.Road || Map.SpanAt(tile) != null || Map.IsBay(tile)) return false;
            if (StopAt(tile) != null || TruckStopAt(tile) != null) return false;
            var on = tile.Offset(tile.X - from.X, tile.Y - from.Y);
            int links = 0;
            foreach (var next in Map.RoadLinks(tile))
            {
                if (!next.Equals(from) && !next.Equals(on)) return false;
                links++;
            }
            return links == 2;
        }

        /// <summary>The fastest a train can go with every part of it on the bridges it is on now.</summary>
        public float BridgeSpeedLimit(Train train)
        {
            var path = train.Path;
            float limit = float.MaxValue;
            if (path.Count == 0) return limit;
            int rear = Math.Max(0, (int)(train.Head - train.Length));
            int front = Math.Min(path.Count - 1, (int)train.Head);
            for (int i = rear; i <= front; i++)
            {
                var span = path[i].Span ?? Map.SpanAt(path[i].Tile);
                if (span != null) limit = Math.Min(limit, span.SpeedLimit);
            }
            return limit;
        }
    }
}
