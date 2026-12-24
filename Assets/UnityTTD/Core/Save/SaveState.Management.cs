using System;

namespace UnityTTD.Core
{
    // The saved form of vehicle groups, autoreplace, subsidies, news and graphs. A save made
    // before any of these existed has none of them.

    public partial class Simulation
    {
        private void ManagementToSave(SaveNode node)
        {
            node.SetNodes("groups", groups, group =>
            {
                var saved = new SaveNode();
                saved.Set("id", group.Id);
                saved.Set("kind", group.Kind.ToString());
                saved.Set("name", group.Name);
                return saved;
            });
            node.SetNodes("replaceRules", replaceRules, rule =>
            {
                var saved = new SaveNode();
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
                saved.Set("awarded", subsidy.Awarded);
                return saved;
            });
            node.SetNodes("newsItems", news, item =>
            {
                var saved = new SaveNode();
                saved.Set("date", item.Date.Ticks);
                saved.Set("kind", item.Kind.ToString());
                saved.Set("text", item.Text);
                if (item.Tile.HasValue) saved.Set("tile", item.Tile.Value);
                return saved;
            });
            node.Set("newsPosted", NewsPosted);
            node.Set("cargoNewsSeen", cargoNewsSeen);
            node.SetNodes("history", history, quarter =>
            {
                var saved = new SaveNode();
                saved.Set("year", quarter.Year);
                saved.Set("quarter", quarter.Quarter);
                saved.Set("income", quarter.Income);
                saved.Set("profit", quarter.OperatingProfit);
                saved.Set("delivered", quarter.Delivered);
                saved.Set("value", quarter.CompanyValue);
                return saved;
            });
            node.Set("quarterDelivered", quarterDelivered);
            node.SetTiles("visited", visited);
            node.Set("managementRandom", unchecked((long)management.State));
        }

        private void RestoreManagement(SaveNode node)
        {
            foreach (var saved in node.GetNodes("groups"))
            {
                groups.Add(new VehicleGroup(saved.GetInt("id"), saved.GetEnum<VehicleKind>("kind"), saved.GetString("name")));
            }
            foreach (var saved in node.GetNodes("replaceRules"))
            {
                replaceRules.Add(new ReplaceRule(saved.GetString("from"), saved.GetString("to"), saved.GetInt("group")));
            }
            foreach (var saved in node.GetNodes("subsidies"))
            {
                SubsidyPlace Place(string end) => saved.GetInt(end + "Town") >= 0
                    ? new SubsidyPlace(saved.GetInt(end + "Town"))
                    : new SubsidyPlace(saved.GetTile(end + "Tile"));
                subsidies.Add(new Subsidy(saved.GetString("cargo"), Place("from"), Place("to"), saved.GetInt("months"))
                {
                    Awarded = saved.GetBool("awarded"),
                });
            }
            foreach (var saved in node.GetNodes("newsItems"))
            {
                news.Add(new NewsItem(new DateTime(saved.GetLong("date")), saved.GetEnum<NewsKind>("kind"), saved.GetString("text"),
                    saved.Has("tile") ? saved.GetTile("tile") : (TileCoord?)null));
            }
            NewsPosted = node.GetInt("newsPosted");
            // An older save has cargo news that nothing has collected; it is not news any more.
            cargoNewsSeen = node.GetInt("cargoNewsSeen", Cargo.News.Count);
            foreach (var saved in node.GetNodes("history"))
            {
                history.Add(new QuarterStats
                {
                    Year = saved.GetInt("year"),
                    Quarter = saved.GetInt("quarter"),
                    Income = saved.GetDouble("income"),
                    OperatingProfit = saved.GetDouble("profit"),
                    Delivered = saved.GetInt("delivered"),
                    CompanyValue = saved.GetDouble("value"),
                });
            }
            quarterDelivered = node.GetInt("quarterDelivered");
            visited.AddRange(node.GetTiles("visited"));
            management = ManagementRandom(Settings.seed);
            if (node.Has("managementRandom")) management.State = unchecked((ulong)node.GetLong("managementRandom"));

            // Vehicles from an older save have no numbers yet.
            foreach (var vehicle in Vehicles)
            {
                if (vehicle.Number != 0) continue;
                if (vehicle is RoadVehicle road) road.Number = NextNumber(road.Kind);
                else ((Train)vehicle).Number = NextNumber(VehicleKind.Train);
            }
            foreach (var train in trains) train.yearSeconds = YearSeconds;
        }
    }
}
