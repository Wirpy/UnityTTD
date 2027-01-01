using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The yearly finance table and the loan buttons.</summary>
    internal static class FinancePanel
    {
        private const float LabelWidth = 150f;
        private const float ColumnWidth = 86f;
        private const float RowHeight = 15f;

        private static readonly Color Gold = new Color(1f, 0.82f, 0.1f);
        private static GUIStyle text, right;

        private static readonly (TransportGroup group, string name)[] Kinds =
        {
            (TransportGroup.Trains, "Trains"),
            (TransportGroup.Road, "Road vehicles"),
            (TransportGroup.Aircraft, "Aircraft"),
            (TransportGroup.Ships, "Ships"),
        };

        /// <summary>
        /// Draws a company's books, laid out as OpenTTD's finance window: three sections with their
        /// totals, then the funds, the loan and the buttons. A loan button gives its command to "send".
        /// </summary>
        public static void Draw(Simulation simulation, Company company, System.Action<Command> send,
            System.Func<double, string> money, System.Func<string, string> words, System.Action infrastructure, bool loans = true)
        {
            if (text == null || text.font != GUI.skin.label.font)
            {
                text = new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Clip };
                right = new GUIStyle(text) { alignment = TextAnchor.UpperRight };
            }
            var years = company.Years;

            var line = Line();
            Words(Name(line), words("Year"), Color.white);
            for (int i = 0; i < years.Count; i++) Amount(line, i, simulation.YearLabel(years[i].Year), Color.white);
            GUILayout.Space(4f);

            var total = new double[years.Count];
            var section = new double[years.Count];
            void Open(string title)
            {
                Words(Line(), words(title), Color.white);
                System.Array.Clear(section, 0, section.Length);
            }
            void Row(string name, System.Func<YearlyFinances, double> amount)
            {
                var row = Line();
                var label = Name(row);
                label.xMin += 10f;
                Words(label, words(name), Gold);
                for (int i = 0; i < years.Count; i++)
                {
                    double sum = amount(years[i]);
                    section[i] += sum;
                    total[i] += sum;
                    Amount(row, i, Signed(sum, money), Color.black);
                }
            }
            void Close()
            {
                Rule(years.Count);
                var row = Line();
                for (int i = 0; i < years.Count; i++) Amount(row, i, Signed(section[i], money), Color.black);
                GUILayout.Space(4f);
            }

            // Grouped the way OpenTTD groups its finance window.
            Open("Revenue");
            foreach (var kind in Kinds) Row(kind.name, y => y.Fares(kind.group));
            if (Any(years, FinanceCategory.TransportIncome)) Row("Not split", y => y.Unsplit(FinanceCategory.TransportIncome));
            Close();

            Open("Operating expenses");
            Row("Infrastructure", y => y[FinanceCategory.Infrastructure]);
            foreach (var kind in Kinds) Row(kind.name, y => y.Running(kind.group));
            if (Any(years, FinanceCategory.RunningCosts)) Row("Not split", y => y.Unsplit(FinanceCategory.RunningCosts));
            Row("Loan interest", y => y[FinanceCategory.LoanInterest]);
            Close();

            Open("Capital expenses");
            Row("Construction", y => y[FinanceCategory.Construction]);
            Row("New vehicles", y => y[FinanceCategory.Vehicles]);
            Row("Other", y => y[FinanceCategory.Other]);
            Close();

            var profit = Line();
            Words(Name(profit), words("Profit"), Color.white);
            for (int i = 0; i < years.Count; i++) Amount(profit, i, Signed(total[i], money), Color.black);
            GUILayout.Space(8f);

            Funds(words("Own funds"), money(company.Money - company.Loan), null);
            Funds(words("Loan"), money(company.Loan), $"{words("Loan interest")}: {simulation.Settings.loanInterestPercentPerYear}%");
            Rule(1);
            Funds(words("Bank balance"), money(company.Money), $"{words("Maximum loan")}: {money(simulation.MaxLoan)}");

            if (company.MonthsInTrouble >= Simulation.MonthsUntilWarning)
            {
                GUILayout.Label(simulation.CanGoBankrupt(company)
                    ? $"Warning: deep in debt. Your company closes after {Simulation.MonthsUntilClosed - company.MonthsInTrouble} more months like this."
                    : "Warning: your company is deep in debt.");
            }

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            // Only its own company can be borrowed for.
            if (loans)
            {
                bool all = Event.current.control;
                if (GUILayout.Button(new GUIContent($"{words("Borrow")} {money(simulation.Settings.loanStep)}", words("With Ctrl, all you can")))) send(new BorrowCommand(all));
                if (GUILayout.Button(new GUIContent($"{words("Repay")} {money(simulation.Settings.loanStep)}", words("With Ctrl, all you can")))) send(new RepayCommand(all));
            }
            if (GUILayout.Button(words("Infrastructure"))) infrastructure();
            GUILayout.EndHorizontal();
        }

        private static Rect Line() => GUILayoutUtility.GetRect(LabelWidth + 3f * ColumnWidth, RowHeight, GUILayout.ExpandWidth(true));

        private static Rect Name(Rect line) => new Rect(line.x, line.y - 1f, LabelWidth, line.height + 4f);

        /// <summary>The room a year's column has; the three take what the names leave.</summary>
        private static float Column(Rect line) => Mathf.Max(ColumnWidth, (line.width - LabelWidth) / Company.YearsKept);

        private static void Amount(Rect line, int year, string value, Color colour)
        {
            float width = Column(line);
            Words(new Rect(line.x + LabelWidth + year * width, line.y - 1f, width - 4f, line.height + 4f), value, colour, right);
        }

        /// <summary>A line over the figures that a total is made of.</summary>
        private static void Rule(int columns)
        {
            var line = GUILayoutUtility.GetRect(10f, 3f, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            var was = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(line.x + LabelWidth, line.y + 1f, columns * Column(line), 1f), Texture2D.whiteTexture);
            GUI.color = was;
        }

        private static void Funds(string name, string value, string beside)
        {
            var line = Line();
            Words(Name(line), name, Color.white);
            Amount(line, 0, value, Color.black);
            float width = Column(line);
            if (beside != null) Words(new Rect(line.x + LabelWidth + width + 8f, line.y - 1f, line.width - LabelWidth - width - 8f, line.height + 4f), beside, Color.white);
        }

        /// <summary>Money as OpenTTD writes it in the books: what comes in with a plus.</summary>
        private static string Signed(double sum, System.Func<double, string> money) => sum > 0 ? "+" + money(sum) : money(sum);

        /// <summary>White and gold words get a black shadow, as on OpenTTD's grey.</summary>
        private static void Words(Rect area, string words, Color colour, GUIStyle style = null)
        {
            style ??= text;
            var was = style.normal.textColor;
            if (colour != Color.black)
            {
                style.normal.textColor = Color.black;
                GUI.Label(new Rect(area.x + 1f, area.y + 1f, area.width, area.height), words, style);
            }
            style.normal.textColor = colour;
            GUI.Label(area, words, style);
            style.normal.textColor = was;
        }

        /// <summary>Whether an older save left sums that no kind of vehicle is on record for.</summary>
        private static bool Any(IReadOnlyList<YearlyFinances> years, FinanceCategory category)
        {
            for (int i = 0; i < years.Count; i++)
            {
                if (years[i].Unsplit(category) != 0) return true;
            }
            return false;
        }
    }
}
