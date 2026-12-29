namespace UnityTTD.Core
{
    /// <summary>Paying for new industries.</summary>
    public partial class Simulation
    {
        /// <summary>OpenTTD's price for a new industry, of which each kind costs so many 256ths.</summary>
        private const int IndustryPrice = 750000;

        public static int FundingCost(IndustryType type) => (int)((long)IndustryPrice * type.costShare >> 8);

        /// <summary>
        /// An industry that only produces cannot be placed: as in OpenTTD by default, you pay to
        /// prospect and it turns up somewhere. Others are built where you say.
        /// </summary>
        public static bool IsProspected(IndustryType type) => type.accepts == null || type.accepts.Length == 0;

        public CommandResult FundIndustry(IndustryType type, TileCoord tile = default)
        {
            int cost = Price(FundingCost(type));
            if (Company.Money < cost) return CommandResult.Fail($"You need {cost} money for that.");

            bool built = IsProspected(type)
                ? MapGenerator.TryAddIndustry(Map, Cargo, builder, type, Towns, SuitsZone)
                : MapGenerator.TryBuildIndustryAt(Map, Cargo, builder, type, tile, Towns);
            if (!built)
            {
                return CommandResult.Fail(IsProspected(type) ? "The prospectors found no suitable ground."
                    : "It needs flat open ground, away from towns and other industries. Related industries must be well apart.");
            }
            Company.Spend(cost, FinanceCategory.Other);

            var industry = Cargo.Industries[Cargo.Industries.Count - 1];
            changedTiles.AddRange(industry.Cells);
            Post(NewsKind.Industry, IsProspected(type) ? $"Prospectors have found a place for a {type.name.ToLowerInvariant()}."
                : $"A new {type.name.ToLowerInvariant()} has been built.", industry.Tile);
            return CommandResult.Success;
        }
    }
}
