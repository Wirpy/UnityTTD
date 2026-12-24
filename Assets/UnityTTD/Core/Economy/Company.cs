using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>The player's cash, loan and yearly books.</summary>
    public partial class Company
    {
        public const int YearsKept = 3;

        private readonly List<YearlyFinances> years = new List<YearlyFinances>();

        /// <summary>Its place in Simulation.Companies.</summary>
        public int Id { get; internal set; }
        public string Name { get; internal set; } = "Company 1";
        /// <summary>The name it started with, which a player who comes back to a network game is known by.</summary>
        public string FoundedAs { get; internal set; }
        /// <summary>The name of whoever runs it.</summary>
        public string Manager { get; internal set; } = "";
        public double Money { get; private set; }
        public double Loan { get; private set; }
        public double TotalEarned { get; private set; }
        public double TotalSpent { get; private set; }

        /// <summary>Run by the game itself, not a player.</summary>
        public bool Computer { get; internal set; }
        /// <summary>Bought or gone out of business. It keeps its place in the list.</summary>
        public bool Closed { get; internal set; }

        /// <summary>How many month ends in a row the company has owed more than the bank would ever lend.</summary>
        public int MonthsInTrouble { get; internal set; }

        /// <summary>Carrying income, and running costs with interest, since the quarter began.</summary>
        internal double QuarterIncome;
        internal double QuarterRunning;

        /// <summary>The last few years, oldest first. The last one is the current year.</summary>
        public IReadOnlyList<YearlyFinances> Years => years;
        public YearlyFinances ThisYear => years[years.Count - 1];

        /// <param name="startMoney">Cash at the start, including any borrowed money.</param>
        /// <param name="startLoan">How much of that cash is owed to the bank.</param>
        public Company(double startMoney, double startLoan = 0, int startYear = 1950)
        {
            Money = startMoney;
            Loan = Math.Max(0, startLoan);
            years.Add(new YearlyFinances(startYear));
        }

        internal void Earn(double amount, FinanceCategory category = FinanceCategory.TransportIncome)
        {
            Money += amount;
            TotalEarned += amount;
            if (category == FinanceCategory.TransportIncome) QuarterIncome += amount;
            ThisYear.Add(category, amount);
        }

        /// <summary>Fares and cargo payments earned by one kind of vehicle.</summary>
        internal void EarnFares(VehicleKind kind, double amount)
        {
            Money += amount;
            TotalEarned += amount;
            QuarterIncome += amount;
            ThisYear.AddFares(GroupOf(kind), amount);
        }

        internal void SpendRunning(VehicleKind kind, double amount)
        {
            Money -= amount;
            TotalSpent += amount;
            QuarterRunning += amount;
            ThisYear.AddRunning(GroupOf(kind), amount);
        }

        public static TransportGroup GroupOf(VehicleKind kind) =>
            kind == VehicleKind.Train ? TransportGroup.Trains : kind == VehicleKind.Ship ? TransportGroup.Ships
            : kind == VehicleKind.Aircraft ? TransportGroup.Aircraft : TransportGroup.Road;

        internal void Spend(double amount, FinanceCategory category = FinanceCategory.Construction)
        {
            Money -= amount;
            TotalSpent += amount;
            if (category == FinanceCategory.RunningCosts || category == FinanceCategory.LoanInterest
                || category == FinanceCategory.Infrastructure) QuarterRunning += amount;
            ThisYear.Add(category, -amount);
        }

        // Borrowing and repaying move cash without being income or an expense.
        internal void Borrow(double amount)
        {
            Money += amount;
            Loan += amount;
        }

        internal void Repay(double amount)
        {
            Money -= amount;
            Loan -= amount;
        }

        internal void StartYear(int year)
        {
            years.Add(new YearlyFinances(year));
            if (years.Count > YearsKept) years.RemoveAt(0);
        }
    }
}
