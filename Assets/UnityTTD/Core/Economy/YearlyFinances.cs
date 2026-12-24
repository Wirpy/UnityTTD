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
        /// <summary>The upkeep of track, road, stations and water, when that is switched on.</summary>
        Infrastructure,
    }

    /// <summary>The kinds of transport the finance table splits fares and running costs by.</summary>
    public enum TransportGroup { Trains, Road, Aircraft, Ships }

    /// <summary>What came in and went out during one year.</summary>
    public partial class YearlyFinances
    {
        private readonly double[] amounts = new double[Enum.GetValues(typeof(FinanceCategory)).Length];

        private static readonly int Groups = Enum.GetValues(typeof(TransportGroup)).Length;
        // Parts of TransportIncome and RunningCosts, not lines of their own.
        private readonly double[] fares = new double[Groups];
        private readonly double[] running = new double[Groups];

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

        /// <summary>What one kind of transport earned by carrying.</summary>
        public double Fares(TransportGroup group) => fares[(int)group];

        /// <summary>What one kind of transport cost to run, as a negative sum.</summary>
        public double Running(TransportGroup group) => running[(int)group];

        /// <summary>Fares or running costs that no kind is on record for, as in older saves.</summary>
        public double Unsplit(FinanceCategory category)
        {
            var parts = category == FinanceCategory.TransportIncome ? fares : running;
            double rest = this[category];
            foreach (var part in parts) rest -= part;
            return Math.Abs(rest) < 0.5 ? 0 : rest;
        }

        internal void Add(FinanceCategory category, double amount) => amounts[(int)category] += amount;

        internal void AddFares(TransportGroup group, double amount)
        {
            fares[(int)group] += amount;
            Add(FinanceCategory.TransportIncome, amount);
        }

        internal void AddRunning(TransportGroup group, double amount)
        {
            running[(int)group] -= amount;
            Add(FinanceCategory.RunningCosts, -amount);
        }
    }
}
