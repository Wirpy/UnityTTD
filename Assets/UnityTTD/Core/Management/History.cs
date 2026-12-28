using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    public partial class Company
    {
        private const int QuartersKept = 24;
        private readonly List<QuarterStats> history = new List<QuarterStats>();

        /// <summary>The last quarters, oldest first.</summary>
        public IReadOnlyList<QuarterStats> History => history;
        internal int QuarterDelivered;
        /// <summary>The kinds delivered since the quarter began, passengers among them.</summary>
        internal readonly SortedSet<string> QuarterCargo = new SortedSet<string>(StringComparer.Ordinal);
        /// <summary>Whether its old vehicles are renewed when they visit a depot.</summary>
        public bool Autorenew { get; internal set; }
        /// <summary>How long before the end of its life a vehicle is renewed. Below zero is after it.</summary>
        public int RenewMonthsBefore { get; internal set; }
        /// <summary>Money that renewing and replacing must leave in the bank.</summary>
        public int RenewMoney { get; internal set; }
        /// <summary>Whether trains in no group drop wagons rather than grow when engines are replaced.</summary>
        public bool ReplaceKeepLength { get; internal set; }

        internal void Record(QuarterStats quarter)
        {
            history.Add(quarter);
            if (history.Count > QuartersKept) history.RemoveAt(0);
        }
    }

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
        /// <summary>How many kinds were delivered.</summary>
        public int CargoTypes { get; internal set; }
        /// <summary>The performance score at the quarter's end, out of 1000.</summary>
        public int Score { get; internal set; }
    }
}
