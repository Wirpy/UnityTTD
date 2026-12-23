using System;

namespace UnityTTD.Core
{
    /// <summary>The lines of the yearly finance table.</summary>
    public enum FinanceCategory
    {
        Construction,
        Vehicles,
        RunningCosts,
        LoanInterest,
        TransportIncome,
        Other,
    }

    /// <summary>What came in and went out during one year.</summary>
    public partial class YearlyFinances
    {
        private readonly double[] amounts = new double[Enum.GetValues(typeof(FinanceCategory)).Length];

        public int Year { get; }

        public YearlyFinances(int year) => Year = year;

        /// <summary>The year's sum for one line. Negative means money went out.</summary>
        public double this[FinanceCategory category] => amounts[(int)category];

        public double Total
        {
            get
            {
                double sum = 0;
                foreach (var amount in amounts) sum += amount;
                return sum;
            }
        }

        internal void Add(FinanceCategory category, double amount) => amounts[(int)category] += amount;
    }
}
