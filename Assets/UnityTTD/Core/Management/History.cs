namespace UnityTTD.Core
{
    /// <summary>The company's figures for one quarter, for the graphs.</summary>
    public class QuarterStats
    {
        public int Year { get; internal set; }
        /// <summary>1 to 4.</summary>
        public int Quarter { get; internal set; }
        /// <summary>Money earned by carrying.</summary>
        public double Income { get; internal set; }
        /// <summary>Income less running costs and loan interest.</summary>
        public double OperatingProfit { get; internal set; }
        /// <summary>Passengers and units of cargo delivered.</summary>
        public int Delivered { get; internal set; }
        /// <summary>Cash and vehicles, less the loan.</summary>
        public double CompanyValue { get; internal set; }
    }
}
