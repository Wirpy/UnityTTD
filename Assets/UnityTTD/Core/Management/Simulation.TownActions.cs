using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Advertising, statues, bribes and the like, and founding new towns. Effects and prices
    /// follow OpenTTD.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>OpenTTD's price for town actions, and each action's share of it in 256ths.</summary>
        private const int TownActionPrice = 750000;
        private static readonly int[] TownActionShares = { 2, 4, 9, 48, 53, 175 };
        private const int StatueRatingBonus = 26;
        private const int FundedMonths = 3;
        private const int BribeStep = 200;
        private const int BribeHighest = 800;
        private const int RatingAfterFailedBribe = -50;
        private const int UnwantedMonths = 6;
        private const int TownsApart = 16;

        private static readonly string[] TownNames =
            { "Norby", "Suthwick", "Aldham", "Birchford", "Coldbrook", "Dunmere", "Elmstead", "Fairholm", "Grimsby Edge", "Hartwell", "Ivybridge", "Kettleby" };

        public static int CostOf(TownAction action) => (int)((long)TownActionPrice * TownActionShares[(int)action] >> 8);

        /// <summary>Whether the action is on offer in this town, leaving money aside.</summary>
        public CommandResult Offers(Town town, TownAction action, int company)
        {
            int months = town.UnwantedMonths(company);
            if (months > 0) return CommandResult.Fail($"{town.Name} will not deal with you for {months} more months.");
            if (action == TownAction.Statue && town.HasStatue(company)) return CommandResult.Fail($"{town.Name} already has your statue.");
            return CommandResult.Success;
        }

        public CommandResult DoTownAction(Town town, TownAction action)
        {
            var offered = Offers(town, action, acting.Id);
            if (!offered.Ok) return offered;

            var site = default(TileCoord);
            if (action == TownAction.Statue && !StatueSite(town, out site)) return CommandResult.Fail("There is no room for a statue.");
            var result = Pay(CostOf(action), FinanceCategory.Other);
            if (!result.Ok) return result;

            switch (action)
            {
                case TownAction.SmallAdvert: Advertise(town, 10, 0x40); break;
                case TownAction.MediumAdvert: Advertise(town, 15, 0x70); break;
                case TownAction.LargeAdvert: Advertise(town, 20, 0xA0); break;
                case TownAction.Statue: BuildStatue(town, site); break;
                case TownAction.NewBuildings:
                    town.FundedMonths = FundedMonths;
                    DecideGrowth(town);
                    Post(NewsKind.Town, $"{Company.Name} has funded new buildings in {town.Name}.", town.Centre);
                    break;
                case TownAction.Bribe: return Bribe(town);
            }
            return result;
        }

        /// <summary>Lifts the rating of every station around the town centre; it then settles back.</summary>
        private void Advertise(Town town, int radius, int boost)
        {
            foreach (var station in Stations)
            {
                if (station.Owner == acting.Id && station.Tile.ManhattanDistance(town.Centre) <= radius) station.Boost(boost);
            }
            foreach (var stop in truckStops)
            {
                if (stop.Owner == acting.Id && stop.Tile.ManhattanDistance(town.Centre) <= radius) stop.Cargo.Boost(boost);
            }
        }

        /// <summary>Open ground near the centre, or failing that a house to clear.</summary>
        private bool StatueSite(Town town, out TileCoord site)
        {
            TileCoord? house = null;
            for (int reach = 1; reach <= 4; reach++)
            {
                for (int y = -reach; y <= reach; y++)
                {
                    for (int x = -reach; x <= reach; x++)
                    {
                        if (Math.Max(Math.Abs(x), Math.Abs(y)) != reach) continue;
                        var tile = town.Centre.Offset(x, y);
                        if (!Map.Contains(tile) || Map.SpanAt(tile) != null || Map.UnderBridge(tile) || !Map.IsFlat(tile)) continue;
                        if (Map[tile] == TileType.Grass || Map[tile] == TileType.Trees)
                        {
                            site = tile;
                            return true;
                        }
                        if (house == null && Map[tile] == TileType.House && (Map.BuildingAt(tile)?.Width ?? 1) == 1) house = tile;
                    }
                }
            }
            site = house ?? default;
            return house != null;
        }

        private void BuildStatue(Town town, TileCoord site)
        {
            if (Map[site] == TileType.House)
            {
                town.Houses--;
                Map[site] = TileType.Statue;
                UpdateHousesInReach();
            }
            Map[site] = TileType.Statue;
            town.SetStatue(acting.Id);
            changedTiles.Add(site);
            Post(NewsKind.Town, $"A statue of {Company.Name} has been unveiled in {town.Name}.", site);
        }

        /// <summary>A statue makes every station of its town a little better liked.</summary>
        private int RatingBonus(TileCoord station, int owner) => NearestTown(station).HasStatue(owner) ? StatueRatingBonus : 0;

        private int TruckStopBonus(TileCoord tile)
        {
            var stop = TruckStopAt(tile);
            return stop == null ? 0 : RatingBonus(tile, stop.Owner);
        }

        private CommandResult Bribe(Town town)
        {
            if (management.Next(14) != 0)
            {
                town.ChangeRating(acting.Id, BribeStep, BribeHighest);
                return CommandResult.Success;
            }

            town.Disgrace(acting.Id, UnwantedMonths, RatingAfterFailedBribe);
            foreach (var station in Stations)
            {
                if (station.Owner == acting.Id && station.Town == town) station.Disgrace();
            }
            foreach (var stop in truckStops)
            {
                if (stop.Owner == acting.Id && NearestTown(stop.Tile) == town) stop.Cargo.Disgrace();
            }
            Post(NewsKind.Town, $"Your bribe was found out. {town.Name} will not deal with you for {UnwantedMonths} months.", town.Centre, acting.Id);
            return CommandResult.Fail("Your attempted bribe has been discovered by a regional investigator.");
        }

        private void MonthlyTownActions()
        {
            foreach (var town in Towns)
            {
                if (town.FundedMonths > 0) town.FundedMonths--;
                town.ForgiveOneMonth();
            }
        }

        public int FoundTownCost(bool large) => large ? Settings.foundTownCost / 15 * 25 : Settings.foundTownCost;

        /// <summary>Founds a town around this tile, well away from the others.</summary>
        public CommandResult FoundTown(TileCoord tile, bool large = false)
        {
            if (!Settings.foundingTowns) return CommandResult.Fail("Founding towns is turned off in the settings.");
            const int edge = 4;
            if (tile.X < edge || tile.Y < edge || tile.X >= Map.Size - edge || tile.Y >= Map.Size - edge)
            {
                return CommandResult.Fail("That is too close to the edge of the map.");
            }
            foreach (var other in Towns)
            {
                if (other.Centre.ManhattanDistance(tile) < TownsApart) return CommandResult.Fail($"That is too close to {other.Name}.");
            }
            if (!IsOpenGround(tile) || !Map.IsFlat(tile)) return CommandResult.Fail("A town needs flat open ground at its centre.");

            var result = Pay(FoundTownCost(large), FinanceCategory.Other);
            if (!result.Ok) return result;

            var town = new Town(NewTownName(), tile);
            ((List<Town>)Towns).Add(town);
            AddTownRoad(town, tile);
            foreach (var (dx, dy) in Directions)
            {
                var at = tile;
                for (int i = 0; i < 3; i++)
                {
                    var next = at.Offset(dx, dy);
                    if (!CanLayTownRoad(next, dx, dy) || !Map.IsFlat(next)) break;
                    AddTownRoad(town, next);
                    at = next;
                }
            }
            int houses = large ? 20 : 8;
            for (int attempt = 0; attempt < houses * 20 && town.Houses < houses; attempt++) Grow(town, atOnce: true);
            DecideGrowth(town);
            Post(NewsKind.Town, $"A new town, {town.Name}, has been founded.", tile);
            return result;
        }

        private string NewTownName()
        {
            bool Taken(string name)
            {
                foreach (var town in Towns)
                {
                    if (town.Name == name) return true;
                }
                return false;
            }
            int first = management.Next(TownNames.Length);
            for (int i = 0; i < TownNames.Length; i++)
            {
                var name = TownNames[(first + i) % TownNames.Length];
                if (!Taken(name)) return name;
            }
            return $"Town {Towns.Count + 1}";
        }
    }
}
