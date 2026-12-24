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

        private static IEnumerable<TileCoord> Area(TileCoord from, TileCoord to)
        {
            for (int y = Math.Min(from.Y, to.Y); y <= Math.Max(from.Y, to.Y); y++)
            {
                for (int x = Math.Min(from.X, to.X); x <= Math.Max(from.X, to.X); x++) yield return new TileCoord(x, y);
            }
        }

        /// <summary>
        /// Brings every corner of a rectangle of tiles to one height, as far as the money and
        /// whatever is in the way allow. It succeeds if any land moved.
        /// </summary>
        public CommandResult LevelLand(TileCoord from, TileCoord to, int height)
        {
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");
            if (height < 0 || height > GameMap.MaxHeight) return CommandResult.Fail("Land cannot go there.");
            bool moved = false;
            var problem = CommandResult.Fail("That land is already level.");
            for (int y = Math.Min(from.Y, to.Y); y <= Math.Max(from.Y, to.Y) + 1; y++)
            {
                for (int x = Math.Min(from.X, to.X); x <= Math.Max(from.X, to.X) + 1; x++)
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
            }
            return moved ? CommandResult.Success : problem;
        }

        /// <summary>Plants trees on the open grass in a rectangle, which councils like a little.</summary>
        public CommandResult PlantTrees(TileCoord from, TileCoord to)
        {
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");
            var problem = CommandResult.Fail("Trees can only be planted on open grass.");
            bool planted = false;
            foreach (var tile in Area(from, to))
            {
                if (Map[tile] != TileType.Grass || Map.SpanAt(tile) != null || Map.UnderBridge(tile)) continue;
                var result = Pay(Settings.plantTreesCost);
                if (!result.Ok) return planted ? CommandResult.Success : result;
                Map[tile] = TileType.Trees;
                AuthorityAt(tile)?.ChangeRating(acting.Id, 7, 0);
                planted = true;
            }
            return planted ? CommandResult.Success : problem;
        }

        /// <summary>Buys the open ground in a rectangle, so that towns cannot build there.</summary>
        public CommandResult BuyLand(TileCoord from, TileCoord to)
        {
            if (!Map.Contains(from) || !Map.Contains(to)) return CommandResult.Fail("That is outside the map.");
            var problem = CommandResult.Fail("Only open ground can be bought.");
            bool bought = false;
            foreach (var tile in Area(from, to))
            {
                var type = Map[tile];
                if (type != TileType.Grass && type != TileType.Trees || Map.LayersAt(tile).Count > 0) continue;
                var result = Pay(Settings.buyLandCost + (type == TileType.Trees ? Settings.clearTreesCost : Settings.clearGrassCost));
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
            for (int y = 0; y < Map.Size; y++)
            {
                for (int x = 0; x < Map.Size; x++)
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
                else if (type != TileType.Headquarters) cost += Settings.clearGrassCost;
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

        /// <summary>Cash and vehicles, less the loan.</summary>
        public double CompanyValue(Company company)
        {
            double value = company.Money - company.Loan;
            foreach (var vehicle in RoadVehicles)
            {
                if (vehicle.Owner == company.Id) value += vehicle.Value;
            }
            foreach (var train in trains)
            {
                if (train.Owner == company.Id) value += train.Price * Math.Pow(0.85, train.AgeYears(Settings));
            }
            return value;
        }

        /// <summary>
        /// How well the company is doing, out of 1000, from a few of the things OpenTTD's
        /// performance rating counts.
        /// </summary>
        public int CompanyScore(Company company)
        {
            int stations = 0, vehicles = 0;
            foreach (var station in Stations)
            {
                if (station.Owner == company.Id) stations++;
            }
            foreach (var stop in truckStops)
            {
                if (stop.Owner == company.Id) stations++;
            }
            foreach (var vehicle in RoadVehicles)
            {
                if (vehicle.Owner == company.Id) vehicles++;
            }
            foreach (var train in trains)
            {
                if (train.Owner == company.Id) vehicles++;
            }
            int years = company.Years.Count;
            double income = years > 1 ? company.Years[years - 2][FinanceCategory.TransportIncome] : 0;
            double Part(double have, double full, int points) => Math.Max(0, Math.Min(1, have / full)) * points;
            return (int)(Part(vehicles, 120, 100) + Part(stations, 80, 100)
                + Part(income, 100000, 700) + Part(company.Money, 10000000, 50) + Part(250000 - company.Loan, 250000, 50));
        }

        private void GrowHeadquarters()
        {
            if (!Company.Headquarters.HasValue) return;
            int score = CompanyScore(Company), level = 0;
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
            var before = Connections(tile);
            Map.SetFoundation(tile, true);
            var after = Connections(tile);
            if (before.TrueForAll(after.Contains)) return true;
            Map.SetFoundation(tile, false);
            return false;
        }

        private void Unfound(IEnumerable<TileCoord> tiles)
        {
            foreach (var tile in tiles) Map.SetFoundation(tile, false);
        }

        /// <summary>
        /// Adds whatever foundations a new road tile needs, there and under road beside it, and
        /// lists them in <paramref name="founded"/>. False, with nothing changed, if the road still
        /// would not fit.
        /// </summary>
        private bool FoundRoad(TileCoord tile, List<TileCoord> founded)
        {
            var near = new List<TileCoord>();
            var links = new Dictionary<TileCoord, List<TileCoord>>();
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var at = tile.Offset(dx, dy);
                    if (!Map.Contains(at) || Map[at] != TileType.Road && !at.Equals(tile)) continue;
                    near.Add(at);
                    if (!at.Equals(tile)) links[at] = new List<TileCoord>(Map.RoadLinks(at));
                }
            }

            bool fits = RoadFitsSlopes(tile, added: tile);
            for (int round = 0; !fits && round < 3; round++)
            {
                foreach (var at in near)
                {
                    if (Map.IsFlat(at) || RoadTileFits(at, tile, null) || !MayChange(Map.RoadOwnerAt(at)).Ok) continue;
                    Map.SetFoundation(at, true);
                    founded.Add(at);
                }
                fits = RoadFitsSlopes(tile, added: tile);
            }

            // A foundation must not cut off a street that was joined before, except where the new
            // road itself now turns a diagonal into two straight steps.
            foreach (var pair in links)
            {
                var now = new List<TileCoord>(Map.RoadLinks(pair.Key, added: tile));
                fits &= pair.Value.TrueForAll(t => now.Contains(t) || t.X != pair.Key.X && t.Y != pair.Key.Y);
            }
            if (fits) return true;
            Unfound(founded);
            founded.Clear();
            return false;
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
            vehicle.TileClosed = CrossingClosed;
            vehicle.SpeedLimit = (from, to) =>
            {
                var span = Map.SpanAt(from);
                return span != null && span.Other(from).Equals(to) ? span.SpeedLimit : float.MaxValue;
            };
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
