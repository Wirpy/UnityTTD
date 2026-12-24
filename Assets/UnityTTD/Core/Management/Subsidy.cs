namespace UnityTTD.Core
{
    /// <summary>A town or an industry at one end of a subsidised service.</summary>
    public readonly struct SubsidyPlace
    {
        /// <summary>The town's number in the list, or -1 for an industry.</summary>
        public readonly int Town;
        /// <summary>The industry's corner tile, if it is one.</summary>
        public readonly TileCoord Industry;

        public SubsidyPlace(int town)
        {
            Town = town;
            Industry = default;
        }

        public SubsidyPlace(TileCoord industry)
        {
            Town = -1;
            Industry = industry;
        }

        public bool IsTown => Town >= 0;
    }

    /// <summary>
    /// An offer of extra pay for carrying something from one place to another. The first delivery
    /// wins it, and it then pays more for a time.
    /// </summary>
    public class Subsidy
    {
        public const int OfferMonths = 12;

        /// <summary>A cargo id, or "passengers".</summary>
        public string Cargo { get; }
        public SubsidyPlace From { get; }
        public SubsidyPlace To { get; }
        public int MonthsLeft { get; internal set; }
        /// <summary>The company that won it, or -1 while it is on offer.</summary>
        public int Winner { get; internal set; } = -1;
        public bool Awarded => Winner >= 0;

        public Subsidy(string cargo, SubsidyPlace from, SubsidyPlace to, int monthsLeft = OfferMonths)
        {
            Cargo = cargo;
            From = from;
            To = to;
            MonthsLeft = monthsLeft;
        }
    }
}
