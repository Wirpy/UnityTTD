using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Paying for new industries.</summary>
    public partial class Simulation
    {
        /// <summary>OpenTTD's price for a new industry, of which each kind costs so many 256ths.</summary>
        private const int IndustryPrice = 750000;
        private const int LargestIndustry = 8;

        public static int FundingCost(IndustryType type) => (int)((long)IndustryPrice * type.costShare >> 8);

        /// <summary>
        /// An industry that only produces cannot be placed: with the prospecting setting on, you pay
        /// to prospect and it turns up somewhere. Others are built where you say.
        /// </summary>
        public static bool IsProspected(IndustryType type) => type.accepts == null || type.accepts.Length == 0;

        public CommandResult FundIndustry(IndustryType type, TileCoord tile = default)
        {
            // As in OpenTTD by default, mines, farms and wells cannot be bought into being.
            if (IsProspected(type) && !Settings.prospecting && !Editing)
            {
                return CommandResult.Fail("Raw material industries cannot be funded in this game.");
            }
            int cost = Price(FundingCost(type));
            if (Company.Money < cost) return CommandResult.Fail($"You need {cost} money for that.");

            var trees = new List<TileCoord>();
            if (!IsProspected(type))
            {
                for (int y = 0; y < LargestIndustry; y++)
                {
                    for (int x = 0; x < LargestIndustry; x++)
                    {
                        var at = tile.Offset(x, y);
                        if (Map.Contains(at) && Map[at] == TileType.Trees) trees.Add(at);
                    }
                }
            }
            bool built = IsProspected(type)
                ? MapGenerator.TryAddIndustry(Map, Cargo, builder, type, Towns, SuitsZone)
                : MapGenerator.TryBuildIndustryAt(Map, Cargo, builder, type, tile, Towns);
            if (!built)
            {
                return CommandResult.Fail(IsProspected(type) ? "The prospectors found no suitable ground."
                    : "It needs flat open ground, away from towns and other industries. Related industries must be well apart.");
            }
            Company.Spend(cost, FinanceCategory.Other);
            // Trees in the way are cleared and paid for.
            foreach (var at in trees)
            {
                if (Map[at] != TileType.Industry) continue;
                Company.Spend(Price(Settings.clearTreesCost), FinanceCategory.Construction);
                TreesCleared(at);
            }

            var industry = Cargo.Industries[Cargo.Industries.Count - 1];
            changedTiles.AddRange(industry.Cells);
            Post(NewsKind.Industry, IsProspected(type) ? $"Prospectors have found a place for a {type.name.ToLowerInvariant()}."
                : $"A new {type.name.ToLowerInvariant()} has been built.", industry.Tile);
            return CommandResult.Success;
        }
    }
}
