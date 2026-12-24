using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The yearly finance table and the loan buttons.</summary>
    internal static class FinancePanel
    {
        private const float LabelWidth = 120f;
        private const float ColumnWidth = 70f;

        public static readonly Rect Area = new Rect(320, 10, 360, 390);

        // Grouped the way OpenTTD groups its finance window.
        private static readonly (string title, (FinanceCategory category, string name)[] lines)[] Groups =
        {
            ("Revenue", new[] { (FinanceCategory.TransportIncome, "Fares") }),
            ("Operating expenses", new[]
            {
                (FinanceCategory.RunningCosts, "Running costs"),
                (FinanceCategory.LoanInterest, "Loan interest"),
            }),
            ("Capital expenses", new[]
            {
                (FinanceCategory.Construction, "Construction"),
                (FinanceCategory.Vehicles, "Vehicles"),
                (FinanceCategory.Other, "Other"),
            }),
        };

        /// <summary>Draws a company's books. A loan button gives its command to "send".</summary>
        public static void Draw(Simulation simulation, Company company, System.Action<Command> send,
            System.Func<double, string> money, System.Func<string, string> words)
        {
            var years = company.Years;

            GUILayout.BeginArea(Area, GUI.skin.box);

            GUILayout.BeginHorizontal();
            GUILayout.Label(words("Finances"), GUILayout.Width(LabelWidth));
            for (int i = 0; i < years.Count; i++) Cell(years[i].Year.ToString());
            GUILayout.EndHorizontal();

            foreach (var group in Groups)
            {
                GUILayout.Label(words(group.title));
                foreach (var line in group.lines)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("  " + words(line.name), GUILayout.Width(LabelWidth));
                    for (int i = 0; i < years.Count; i++) Cell(money(years[i][line.category]));
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label(words("Profit or loss"), GUILayout.Width(LabelWidth));
            for (int i = 0; i < years.Count; i++) Cell(money(years[i].Total));
            GUILayout.EndHorizontal();

            GUILayout.Label($"Loan: {money(company.Loan)} of {money(simulation.MaxLoan)} at {simulation.Settings.loanInterestPercentPerYear}% a year");
            if (company.MonthsInTrouble >= 4) GUILayout.Label("Warning: your company is deep in debt.");
            GUILayout.BeginHorizontal();
            bool all = Event.current.control;
            if (GUILayout.Button($"{words("Borrow")} {money(simulation.Settings.loanStep)}")) send(new BorrowCommand(all));
            if (GUILayout.Button($"{words("Repay")} {money(simulation.Settings.loanStep)}")) send(new RepayCommand(all));
            GUILayout.EndHorizontal();
            GUILayout.Label("Ctrl-click to borrow or repay all you can.");

            GUILayout.EndArea();
        }

        private static void Cell(string text) => GUILayout.Label(text, GUILayout.Width(ColumnWidth));
    }
}
