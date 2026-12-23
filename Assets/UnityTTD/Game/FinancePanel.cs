using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The yearly finance table and the loan buttons.</summary>
    internal static class FinancePanel
    {
        private const int YearsShown = 3;
        private const float LabelWidth = 120f;
        private const float ColumnWidth = 70f;

        public static readonly Rect Area = new Rect(320, 10, 360, 250);

        private static readonly (FinanceCategory category, string name)[] Lines =
        {
            (FinanceCategory.TransportIncome, "Fares"),
            (FinanceCategory.Construction, "Construction"),
            (FinanceCategory.Vehicles, "Vehicles"),
            (FinanceCategory.RunningCosts, "Running costs"),
            (FinanceCategory.LoanInterest, "Loan interest"),
        };

        /// <summary>Draws the panel. Returns a message if a loan button was pressed, otherwise null.</summary>
        public static string Draw(Simulation simulation)
        {
            var company = simulation.Company;
            var years = company.Years;
            int first = Mathf.Max(0, years.Count - YearsShown);
            string message = null;

            GUILayout.BeginArea(Area, GUI.skin.box);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Finances", GUILayout.Width(LabelWidth));
            for (int i = first; i < years.Count; i++) Cell(years[i].Year.ToString());
            GUILayout.EndHorizontal();

            foreach (var line in Lines)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(line.name, GUILayout.Width(LabelWidth));
                for (int i = first; i < years.Count; i++) Cell(years[i][line.category].ToString("N0"));
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Total", GUILayout.Width(LabelWidth));
            for (int i = first; i < years.Count; i++) Cell(years[i].Total.ToString("N0"));
            GUILayout.EndHorizontal();

            GUILayout.Label($"Loan: {company.Loan:N0} of {simulation.Settings.maxLoan:N0} at {simulation.Settings.loanInterestPercentPerYear}% a year");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button($"Borrow {simulation.Settings.loanStep:N0}")) message = simulation.Borrow().Error ?? "Money borrowed.";
            if (GUILayout.Button($"Repay {simulation.Settings.loanStep:N0}")) message = simulation.Repay().Error ?? "Loan repaid.";
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
            return message;
        }

        private static void Cell(string text) => GUILayout.Label(text, GUILayout.Width(ColumnWidth));
    }
}
