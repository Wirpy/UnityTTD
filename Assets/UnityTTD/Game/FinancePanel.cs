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

        /// <summary>Draws a company's books. A loan button gives its command to "send".</summary>
        public static void Draw(Simulation simulation, Company company, System.Action<Command> send)
        {
            var years = company.Years;

            GUILayout.BeginArea(Area, GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Finances", GUILayout.Width(LabelWidth));
            for (int i = 0; i < years.Count; i++) Cell(years[i].Year.ToString());
            GUILayout.EndHorizontal();

            // Grouped the way OpenTTD groups its finance window.
            GUILayout.Label("Revenue");
            foreach (var kind in Kinds) Row(years, kind.name, y => y.Fares(kind.group));
            Unsplit(years, FinanceCategory.TransportIncome);

            GUILayout.Label("Operating expenses");
            foreach (var kind in Kinds) Row(years, kind.name, y => y.Running(kind.group));
            Unsplit(years, FinanceCategory.RunningCosts);
            Row(years, "Infrastructure", y => y[FinanceCategory.Infrastructure]);
            Row(years, "Loan interest", y => y[FinanceCategory.LoanInterest]);

            GUILayout.Label("Capital expenses");
            Row(years, "Construction", y => y[FinanceCategory.Construction]);
            Row(years, "Vehicles", y => y[FinanceCategory.Vehicles]);
            Row(years, "Other", y => y[FinanceCategory.Other]);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Profit or loss", GUILayout.Width(LabelWidth));
            for (int i = 0; i < years.Count; i++) Cell(years[i].Total.ToString("N0"));
            GUILayout.EndHorizontal();

            GUILayout.Label($"Bank balance: {company.Money:N0}");
            GUILayout.Label($"Loan: {company.Loan:N0} of {simulation.MaxLoan:N0} at {simulation.Settings.loanInterestPercentPerYear}% a year");
            if (simulation.Settings.infrastructureMaintenance)
            {
                var bill = simulation.InfrastructureUpkeep(company);
                GUILayout.Label($"Upkeep a month: {bill.Total:N0}");
                GUILayout.Label($"  rail {bill.Rail:N0}, signals {bill.Signals:N0}, road {bill.Road:N0}");
                GUILayout.Label($"  water {bill.Water:N0}, stations {bill.Stations:N0}, airports {bill.Airports:N0}");
            }
            if (company.MonthsInTrouble >= 4) GUILayout.Label("Warning: your company is deep in debt.");
            GUILayout.BeginHorizontal();
            bool all = Event.current.control;
            if (GUILayout.Button($"Borrow {simulation.Settings.loanStep:N0}")) send(new BorrowCommand(all));
            if (GUILayout.Button($"Repay {simulation.Settings.loanStep:N0}")) send(new RepayCommand(all));
            GUILayout.EndHorizontal();
            GUILayout.Label("Ctrl-click to borrow or repay all you can.");

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private static void Row(IReadOnlyList<YearlyFinances> years, string name, System.Func<YearlyFinances, double> amount)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("  " + name, GUILayout.Width(LabelWidth));
            for (int i = 0; i < years.Count; i++) Cell(amount(years[i]).ToString("N0"));
            GUILayout.EndHorizontal();
        }

        /// <summary>A line only an older save has: sums no kind of vehicle is on record for.</summary>
        private static void Unsplit(IReadOnlyList<YearlyFinances> years, FinanceCategory category)
        {
            for (int i = 0; i < years.Count; i++)
            {
                if (years[i].Unsplit(category) == 0) continue;
                Row(years, "Not split", y => y.Unsplit(category));
                return;
            }
        }

        private static void Cell(string text) => GUILayout.Label(text, GUILayout.Width(ColumnWidth));
    }
}
