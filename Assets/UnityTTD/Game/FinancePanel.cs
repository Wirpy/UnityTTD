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
        public static void Draw(Simulation simulation, Company company, System.Action<Command> send)
        {
            var years = company.Years;

            GUILayout.BeginArea(Area, GUI.skin.box);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Finances", GUILayout.Width(LabelWidth));
            for (int i = 0; i < years.Count; i++) Cell(years[i].Year.ToString());
            GUILayout.EndHorizontal();

            foreach (var group in Groups)
            {
                GUILayout.Label(group.title);
                foreach (var line in group.lines)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("  " + line.name, GUILayout.Width(LabelWidth));
                    for (int i = 0; i < years.Count; i++) Cell(years[i][line.category].ToString("N0"));
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Profit or loss", GUILayout.Width(LabelWidth));
            for (int i = 0; i < years.Count; i++) Cell(years[i].Total.ToString("N0"));
            GUILayout.EndHorizontal();

            GUILayout.Label($"Loan: {company.Loan:N0} of {simulation.MaxLoan:N0} at {simulation.Settings.loanInterestPercentPerYear}% a year");
            if (company.MonthsInTrouble >= Simulation.MonthsUntilWarning)
            {
                GUILayout.Label(simulation.CanGoBankrupt(company)
                    ? $"Warning: deep in debt. Your company closes after {Simulation.MonthsUntilClosed - company.MonthsInTrouble} more months like this."
                    : "Warning: your company is deep in debt.");
            }
            GUILayout.BeginHorizontal();
            bool all = Event.current.control;
            if (GUILayout.Button($"Borrow {simulation.Settings.loanStep:N0}")) send(new BorrowCommand(all));
            if (GUILayout.Button($"Repay {simulation.Settings.loanStep:N0}")) send(new RepayCommand(all));
            GUILayout.EndHorizontal();
            GUILayout.Label("Ctrl-click to borrow or repay all you can.");

            GUILayout.EndArea();
        }

        private static void Cell(string text) => GUILayout.Label(text, GUILayout.Width(ColumnWidth));
    }
}
