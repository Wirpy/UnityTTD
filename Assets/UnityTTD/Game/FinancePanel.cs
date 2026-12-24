using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The yearly finance table and the loan buttons.</summary>
    internal static class FinancePanel
    {
        private const float LabelWidth = 120f;
        private const float ColumnWidth = 70f;

        private static Vector2 scroll;

        public static Rect Area => new Rect(320, 10, 360, Mathf.Min(580f, Screen.height - 20f));

        private static readonly (TransportGroup group, string name)[] Kinds =
        {
            (TransportGroup.Trains, "Trains"),
            (TransportGroup.Road, "Road vehicles"),
            (TransportGroup.Aircraft, "Aircraft"),
            (TransportGroup.Ships, "Ships"),
        };

        private static UpkeepBill upkeep;
        private static (Simulation, int) upkeepFor;
        private static float upkeepAt;

        /// <summary>The bill takes a walk over the whole map, so it is not worked out for every frame.</summary>
        private static UpkeepBill UpkeepOf(Simulation simulation, Company company)
        {
            if (upkeepFor != (simulation, company.Id) || Time.unscaledTime - upkeepAt > 2f)
            {
                upkeep = simulation.InfrastructureUpkeep(company);
                upkeepFor = (simulation, company.Id);
                upkeepAt = Time.unscaledTime;
            }
            return upkeep;
        }

        /// <summary>Draws a company's books. A loan button gives its command to "send".</summary>
        public static void Draw(Simulation simulation, Company company, System.Action<Command> send,
            System.Func<double, string> money, System.Func<string, string> words)
        {
            var years = company.Years;

            GUILayout.BeginArea(Area, GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);

            GUILayout.BeginHorizontal();
            GUILayout.Label(words("Finances"), GUILayout.Width(LabelWidth));
            for (int i = 0; i < years.Count; i++) Cell(years[i].Year.ToString());
            GUILayout.EndHorizontal();

            // Grouped the way OpenTTD groups its finance window.
            GUILayout.Label(words("Revenue"));
            foreach (var kind in Kinds) Row(years, words(kind.name), money, y => y.Fares(kind.group));
            Unsplit(years, FinanceCategory.TransportIncome, money, words);

            GUILayout.Label(words("Operating expenses"));
            foreach (var kind in Kinds) Row(years, words(kind.name), money, y => y.Running(kind.group));
            Unsplit(years, FinanceCategory.RunningCosts, money, words);
            Row(years, words("Infrastructure"), money, y => y[FinanceCategory.Infrastructure]);
            Row(years, words("Loan interest"), money, y => y[FinanceCategory.LoanInterest]);

            GUILayout.Label(words("Capital expenses"));
            Row(years, words("Construction"), money, y => y[FinanceCategory.Construction]);
            Row(years, words("Vehicles"), money, y => y[FinanceCategory.Vehicles]);
            Row(years, words("Other"), money, y => y[FinanceCategory.Other]);

            GUILayout.BeginHorizontal();
            GUILayout.Label(words("Profit or loss"), GUILayout.Width(LabelWidth));
            for (int i = 0; i < years.Count; i++) Cell(money(years[i].Total));
            GUILayout.EndHorizontal();

            GUILayout.Label($"Bank balance: {money(company.Money)}");
            GUILayout.Label($"Loan: {money(company.Loan)} of {money(simulation.MaxLoan)} at {simulation.Settings.loanInterestPercentPerYear}% a year");
            if (simulation.Settings.infrastructureMaintenance)
            {
                var bill = UpkeepOf(simulation, company);
                GUILayout.Label($"Upkeep a month: {money(bill.Total)}");
                GUILayout.Label($"  rail {money(bill.Rail)}, signals {money(bill.Signals)}, road {money(bill.Road)}");
                GUILayout.Label($"  water {money(bill.Water)}, stations {money(bill.Stations)}, airports {money(bill.Airports)}");
            }
            if (company.MonthsInTrouble >= Simulation.MonthsUntilWarning)
            {
                GUILayout.Label(simulation.CanGoBankrupt(company)
                    ? $"Warning: deep in debt. Your company closes after {Simulation.MonthsUntilClosed - company.MonthsInTrouble} more months like this."
                    : "Warning: your company is deep in debt.");
            }
            GUILayout.BeginHorizontal();
            bool all = Event.current.control;
            if (GUILayout.Button($"{words("Borrow")} {money(simulation.Settings.loanStep)}")) send(new BorrowCommand(all));
            if (GUILayout.Button($"{words("Repay")} {money(simulation.Settings.loanStep)}")) send(new RepayCommand(all));
            GUILayout.EndHorizontal();
            GUILayout.Label("Ctrl-click to borrow or repay all you can.");

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private static void Row(IReadOnlyList<YearlyFinances> years, string name, System.Func<double, string> money,
            System.Func<YearlyFinances, double> amount)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("  " + name, GUILayout.Width(LabelWidth));
            for (int i = 0; i < years.Count; i++) Cell(money(amount(years[i])));
            GUILayout.EndHorizontal();
        }

        /// <summary>A line only an older save has: sums no kind of vehicle is on record for.</summary>
        private static void Unsplit(IReadOnlyList<YearlyFinances> years, FinanceCategory category,
            System.Func<double, string> money, System.Func<string, string> words)
        {
            for (int i = 0; i < years.Count; i++)
            {
                if (years[i].Unsplit(category) == 0) continue;
                Row(years, words("Not split"), money, y => y.Unsplit(category));
                return;
            }
        }

        private static void Cell(string text) => GUILayout.Label(text, GUILayout.Width(ColumnWidth));
    }
}
