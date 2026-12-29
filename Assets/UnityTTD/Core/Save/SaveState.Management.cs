using System.Collections.Generic;
using System;

namespace UnityTTD.Core
{
    // The saved form of vehicle groups, autoreplace, subsidies, news and graphs. A save made
    // before any of these existed has none of them.

    public partial class Simulation
    {
        private void ManagementToSave(SaveNode node)
        {
            SharedOrdersToSave(node);
            ModelsToSave(node);
            node.SetNodes("groups", groups, group =>
            {
                var saved = new SaveNode();
                saved.Set("id", group.Id);
                saved.Set("owner", group.Owner);
                saved.Set("kind", group.Kind.ToString());
                saved.Set("name", group.Name);
                saved.Set("parent", group.ParentId);
                saved.Set("keepLength", group.KeepLength);
                saved.Set("protected", group.Protected);
                if (group.Colour.HasValue) saved.Set("colour", group.Colour.Value.ToString());
                if (group.SecondColour.HasValue) saved.Set("secondColour", group.SecondColour.Value.ToString());
                return saved;
            });
            node.SetNodes("replaceRules", replaceRules, rule =>
            {
                var saved = new SaveNode();
                saved.Set("owner", rule.Owner);
                saved.Set("from", rule.From);
                saved.Set("to", rule.To);
                saved.Set("group", rule.GroupId);
                return saved;
            });
            node.SetNodes("subsidies", subsidies, subsidy =>
            {
                var saved = new SaveNode();
                saved.Set("cargo", subsidy.Cargo);
                saved.Set("fromTown", subsidy.From.Town);
                saved.Set("fromTile", subsidy.From.Industry);
                saved.Set("toTown", subsidy.To.Town);
                saved.Set("toTile", subsidy.To.Industry);
                saved.Set("months", subsidy.MonthsLeft);
                saved.Set("winner", subsidy.Winner);
                return saved;
            });
            node.SetNodes("newsItems", news, item =>
            {
                var saved = new SaveNode();
                saved.Set("date", item.Date.Ticks);
                saved.Set("kind", item.Kind.ToString());
                saved.Set("text", item.Text);
                saved.Set("company", item.Company);
                if (item.Tile.HasValue) saved.Set("tile", item.Tile.Value);
                return saved;
            });
            node.Set("newsPosted", NewsPosted);
            node.Set("cargoNewsSeen", cargoNewsSeen);
            node.SetTiles("visited", visited);
            node.Set("managementRandom", unchecked((long)management.State));
        }

        internal static int IdOf(IVehicle vehicle) => vehicle is RoadVehicle road ? road.Id : vehicle is Craft craft ? craft.Id : ((Train)vehicle).Id;

        private IHasOrders WithOrders(int id) =>
            TrainWithId(id) ?? (IHasOrders)RoadVehicleWithId(id) ?? (IHasOrders)ShipWithId(id) ?? AircraftWithId(id);

        /// <summary>Which vehicles share orders, each named with the first one that has them.</summary>
        private void SharedOrdersToSave(SaveNode node)
        {
            var pairs = new List<(int Vehicle, int With)>();
            var seen = new List<IVehicle>();
            foreach (var vehicle in Vehicles)
            {
                var first = seen.Find(v => ((IHasOrders)v).Orders.SharesWith(((IHasOrders)vehicle).Orders));
                if (first == null) seen.Add(vehicle);
                else pairs.Add((IdOf(vehicle), IdOf(first)));
            }
            node.SetNodes("sharedOrders", pairs, pair =>
            {
                var saved = new SaveNode();
                saved.Set("vehicle", pair.Vehicle);
                saved.Set("with", pair.With);
                return saved;
            });
        }

        /// <summary>Ships and aircraft once had ids of their own, which now must not repeat any other vehicle's.</summary>
        private void NumberCraftApart()
        {
            var taken = new HashSet<int>();
            var craft = new List<Craft>();
            foreach (var vehicle in Vehicles)
            {
                if (vehicle is Craft one) craft.Add(one);
                else taken.Add(IdOf(vehicle));
            }
            foreach (var one in craft) nextVehicleId = Math.Max(nextVehicleId, one.Id + 1);
            foreach (var one in craft)
            {
                if (!taken.Add(one.Id)) one.Id = nextVehicleId++;
            }
        }

        private void RestoreManagement(SaveNode node)
        {
            foreach (var saved in node.GetNodes("groups"))
            {
                groups.Add(new VehicleGroup(saved.GetInt("id"), saved.GetInt("owner"), saved.GetEnum<VehicleKind>("kind"), saved.GetString("name"))
                {
                    ParentId = saved.GetInt("parent"),
                    KeepLength = saved.GetBool("keepLength"),
                    Protected = saved.GetBool("protected"),
                    Colour = saved.Has("colour") ? saved.GetEnum("colour", CompanyColour.DarkBlue) : (CompanyColour?)null,
                    SecondColour = saved.Has("secondColour") ? saved.GetEnum("secondColour", CompanyColour.DarkBlue) : (CompanyColour?)null,
                });
            }
            foreach (var saved in node.GetNodes("replaceRules"))
            {
                replaceRules.Add(new ReplaceRule(saved.GetInt("owner"), CraftType.CurrentName(saved.GetString("from")),
                    CraftType.CurrentName(saved.GetString("to")), saved.GetInt("group")));
            }
            foreach (var saved in node.GetNodes("subsidies"))
            {
                SubsidyPlace Place(string end) => saved.GetInt(end + "Town") >= 0
                    ? new SubsidyPlace(saved.GetInt(end + "Town"))
                    : new SubsidyPlace(saved.GetTile(end + "Tile"));
                subsidies.Add(new Subsidy(saved.GetString("cargo"), Place("from"), Place("to"), saved.GetInt("months"))
                {
                    Winner = saved.GetInt("winner", -1),
                });
            }
            foreach (var saved in node.GetNodes("newsItems"))
            {
                news.Add(new NewsItem(new DateTime(saved.GetLong("date")), saved.GetEnum<NewsKind>("kind"), saved.GetString("text"),
                    saved.Has("tile") ? saved.GetTile("tile") : (TileCoord?)null, saved.GetInt("company", Nobody)));
            }
            NewsPosted = node.GetInt("newsPosted");
            // An older save has cargo news that nothing has collected; it is not news any more.
            cargoNewsSeen = node.GetInt("cargoNewsSeen", Cargo.News.Count);
            visited.AddRange(node.GetTiles("visited"));
            management = ManagementRandom(Settings.seed);
            ModelsFromSave(node);
            if (node.Has("managementRandom")) management.State = unchecked((ulong)node.GetLong("managementRandom"));

            // Vehicles from an older save have no numbers yet.
            var actor = acting;
            foreach (var vehicle in Vehicles)
            {
                if (vehicle.Number != 0) continue;
                acting = companies[vehicle.Owner];
                if (vehicle is RoadVehicle road) road.Number = NextNumber(road.Kind);
                else if (vehicle is Craft craft) craft.Number = NextNumber(craft.Kind);
                else ((Train)vehicle).Number = NextNumber(VehicleKind.Train);
            }
            acting = actor;
            foreach (var train in trains) train.yearSeconds = YearSeconds;
            NumberCraftApart();
            foreach (var saved in node.GetNodes("sharedOrders"))
            {
                var sharer = WithOrders(saved.GetInt("vehicle"));
                var source = WithOrders(saved.GetInt("with"));
                if (sharer != null && source != null) sharer.Orders.ShareWith(source.Orders, keepPlace: true);
            }
        }
    }

    public partial class Company
    {
        internal void ManagementToSave(SaveNode node)
        {
            node.Set("autorenew", Autorenew);
            node.Set("renewMonths", RenewMonthsBefore);
            node.Set("renewMoney", RenewMoney);
            node.Set("replaceKeepLength", ReplaceKeepLength);
            node.Set("quarterIncome", QuarterIncome);
            node.Set("quarterRunning", QuarterRunning);
            node.Set("quarterDelivered", QuarterDelivered);
            node.SetList("quarterCargo", QuarterCargo, id => (object)id);
            node.SetNodes("history", history, quarter =>
            {
                var saved = new SaveNode();
                saved.Set("year", quarter.Year);
                saved.Set("quarter", quarter.Quarter);
                saved.Set("income", quarter.Income);
                saved.Set("profit", quarter.OperatingProfit);
                saved.Set("delivered", quarter.Delivered);
                saved.Set("value", quarter.CompanyValue);
                saved.Set("cargoTypes", quarter.CargoTypes);
                saved.Set("score", quarter.Score);
                return saved;
            });
        }

        internal void RestoreManagement(SaveNode node)
        {
            Autorenew = node.GetBool("autorenew");
            // An older save keeps what its settings said, which the company started with.
            RenewMonthsBefore = node.GetInt("renewMonths", RenewMonthsBefore);
            RenewMoney = node.GetInt("renewMoney", RenewMoney);
            ReplaceKeepLength = node.GetBool("replaceKeepLength");
            QuarterIncome = node.GetDouble("quarterIncome");
            QuarterRunning = node.GetDouble("quarterRunning");
            QuarterDelivered = node.GetInt("quarterDelivered");
            QuarterCargo.Clear();
            if (node.Has("quarterCargo"))
            {
                foreach (var id in node.GetList("quarterCargo")) QuarterCargo.Add((string)id);
            }
            foreach (var saved in node.GetNodes("history"))
            {
                Record(new QuarterStats
                {
                    Year = saved.GetInt("year"),
                    Quarter = saved.GetInt("quarter"),
                    Income = saved.GetDouble("income"),
                    OperatingProfit = saved.GetDouble("profit"),
                    Delivered = saved.GetInt("delivered"),
                    CompanyValue = saved.GetDouble("value"),
                    CargoTypes = saved.GetInt("cargoTypes"),
                    Score = saved.GetInt("score"),
                });
            }
        }
    }
}
