using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Line graphs that compare the companies' quarters, and what each cargo pays.</summary>
    public partial class GameRunner
    {
        private static readonly string[] GraphNames = { "Income", "Profit", "Delivered", "Value", "Rating", "Pay rates" };
        /// <summary>OpenTTD's names for its graphs, which the window takes as its title.</summary>
        private static readonly string[] GraphTitles =
        {
            "Income Graph",
            "Operating Profit Graph",
            "Units of cargo delivered",
            "Company Value Graph",
            "Company performance ratings (out of 1000)",
            "Cargo Payment Rates",
        };

        private const float ChartHeight = 220f, AxisWidth = 70f;
        /// <summary>As many quarters across as OpenTTD shows.</summary>
        private const int GraphQuarters = 24;
        private static readonly string[] QuarterMonths = { "Jan", "Apr", "Jul", "Oct" };
        private bool graphKey = true;

        private void ShowGraph(int which)
        {
            graph = which;
            Open(Window.Graphs);
        }

        private int graph;
        /// <summary>What has been switched off in the keys under the graphs.</summary>
        private readonly HashSet<int> hiddenCompanies = new HashSet<int>();
        private readonly HashSet<int> hiddenCargo = new HashSet<int>();

        private sealed class GraphLine
        {
            public Color Colour;
            /// <summary>One for each step across; null where there is no figure.</summary>
            public double?[] Values;
        }

        private void DrawGraphs()
        {
            GUILayout.BeginHorizontal();
            graph = GUILayout.SelectionGrid(graph, Translated(GraphNames), 3);
            graphKey = GUILayout.Toggle(graphKey, T("Key"), GUI.skin.button, GUILayout.ExpandWidth(false));
            // As in OpenTTD, the ratings graph opens what they are made up of.
            if (graph == 4 && Small("Detail")) Open(Window.Rating);
            GUILayout.EndHorizontal();
            if (graph == 5) DrawPayRates();
            else DrawCompanyGraph();
        }

        /// <summary>The height that leaves room for the tabs and a short key.</summary>
        private float GraphHeight => Mathf.Max(ChartHeight, current.Area.height - 150f);

        /// <summary>Things delivered and ratings are plain numbers; the other graphs show money.</summary>
        private string Figure(double value) => graph == 2 || graph == 4 ? value.ToString("N0") : Money(value);

        private void DrawCompanyGraph()
        {
            // Quarters are counted from year 0, so that companies founded at different times line up.
            // The one now under way stands at the right until there is a newer figure.
            var now = simulation.Calendar.Date;
            int last = now.Year * 4 + (now.Month - 1) / 3 - 1;
            foreach (var company in simulation.Companies)
            {
                foreach (var quarter in company.History) last = Math.Max(last, quarter.Year * 4 + quarter.Quarter - 1);
            }
            int first = last - GraphQuarters + 1;

            var lines = new List<GraphLine>();
            foreach (var company in simulation.Companies)
            {
                if (company.Closed || hiddenCompanies.Contains(company.Id)) continue;
                var line = new GraphLine { Colour = WorldView.CompanyColours[(int)company.Colour], Values = new double?[GraphQuarters] };
                foreach (var quarter in company.History)
                {
                    int at = quarter.Year * 4 + quarter.Quarter - 1 - first;
                    if (at < 0) continue;
                    line.Values[at] = graph == 0 ? quarter.Income
                        : graph == 1 ? quarter.OperatingProfit : graph == 2 ? quarter.Delivered
                        : graph == 3 ? quarter.CompanyValue : quarter.Score;
                }
                lines.Add(line);
            }
            // The month under every line, and the year under each January.
            Chart(lines, GraphQuarters, i =>
            {
                int quarter = first + i;
                return quarter % 4 == 0 ? $"{T(QuarterMonths[0])}\n{simulation.YearLabel(quarter / 4)}" : T(QuarterMonths[quarter % 4]);
            }, 1, Figure, GraphHeight);

            if (!graphKey) return;
            // Click a company to hide or show it.
            foreach (var company in simulation.Companies)
            {
                if (company.Closed) continue;
                string figure = "";
                if (company.History.Count > 0)
                {
                    var latest = company.History[company.History.Count - 1];
                    figure = ": " + Figure(graph == 0 ? latest.Income : graph == 1 ? latest.OperatingProfit
                        : graph == 2 ? latest.Delivered : graph == 3 ? latest.CompanyValue : latest.Score);
                }
                Key(hiddenCompanies, company.Id, WorldView.CompanyColours[(int)company.Colour], company.Name + figure);
            }
        }

        /// <summary>What ten units carried twenty tiles earn, by how long the trip takes.</summary>
        private void DrawPayRates()
        {
            const int Step = 4, Last = 100;
            var cargo = simulation.Cargo.Content.cargo;
            float daysPerPeriod = simulation.Settings.periodSeconds / simulation.Settings.daySeconds;
            var lines = new List<GraphLine>();
            for (int kind = 0; kind <= cargo.Length; kind++)
            {
                if (hiddenCargo.Contains(kind)) continue;
                var values = new double?[Last / Step + 1];
                for (int periods = 0; periods <= Last; periods += Step)
                {
                    double pay;
                    if (kind == 0) pay = Fares.ForPassengers(10, 20, periods * simulation.Settings.periodSeconds, simulation.Settings);
                    else
                    {
                        var type = cargo[kind - 1];
                        pay = CargoPayment.Income(type.basePayment, 20, 10, (int)(periods * daysPerPeriod), type.fastPeriods, type.slowPeriods, simulation.Settings.cargoAgeing);
                    }
                    values[periods / Step] = pay * simulation.Economy.PaymentFactor;
                }
                lines.Add(new GraphLine { Colour = CargoColour(kind), Values = values });
            }
            Chart(lines, Last / Step + 1, i => simulation.Duration(i * Step * daysPerPeriod).Replace("days", T("days")), 5, Money, GraphHeight);

            if (!graphKey) return;
            for (int kind = 0; kind <= cargo.Length; kind++)
            {
                Key(hiddenCargo, kind, CargoColour(kind), T(kind == 0 ? "Passengers" : cargo[kind - 1].name));
            }
        }

        private static Color CargoColour(int kind) => WorldView.CompanyColours[(kind * 5 + 4) % WorldView.CompanyColours.Length];

        private static void Key(HashSet<int> hidden, int id, Color colour, string text)
        {
            GUILayout.BeginHorizontal();
            var box = GUILayoutUtility.GetRect(14f, 16f, GUILayout.Width(14f));
            var was = GUI.color;
            GUI.color = hidden.Contains(id) ? new Color(colour.r, colour.g, colour.b, 0.2f) : colour;
            GUI.DrawTexture(new Rect(box.x, box.y + 4f, 12f, 12f), Texture2D.whiteTexture);
            GUI.color = was;
            if (GUILayout.Toggle(!hidden.Contains(id), text)) hidden.Remove(id);
            else hidden.Add(id);
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// A dark plot as OpenTTD draws one: a grid from the start, amounts at the left with those
        /// below nothing in red, and a line with square points for each thing shown.
        /// </summary>
        /// <param name="columns">Places across, each with its line.</param>
        /// <param name="every">Which places are named under the plot.</param>
        private static void Chart(List<GraphLine> lines, int columns, Func<int, string> label, int every, Func<double, string> write, float height)
        {
            const int Rows = 8;
            double low = 0, high = 0;
            foreach (var line in lines)
            {
                foreach (var value in line.Values)
                {
                    if (!value.HasValue) continue;
                    low = Math.Min(low, value.Value);
                    high = Math.Max(high, value.Value);
                }
            }
            // Whole steps of 1, 2 or 5, with nothing always on a line.
            double step = NiceStep(Math.Max(high - low, Rows * 10) / Rows);
            while (Math.Ceiling(high / step) - Math.Floor(low / step) > Rows) step = NiceStep(step * 1.5);
            low = Math.Floor(low / step) * step;
            high = low + Rows * step;

            var area = GUILayoutUtility.GetRect(200f, height, GUILayout.ExpandWidth(true));
            var plot = new Rect(area.x + AxisWidth, area.y + 6f, area.width - AxisWidth - 26f, area.height - 38f);
            float Height(double value) => plot.yMax - (float)((value - low) / (high - low)) * plot.height;
            float Across(int i) => plot.x + (columns <= 1 ? 0.5f : (i + 0.5f) / columns) * plot.width;

            var was = GUI.color;
            // The company colours show up against a dark ground.
            GUI.color = new Color(0.13f, 0.13f, 0.13f, 1f);
            GUI.DrawTexture(plot, Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, 0.16f);
            for (int row = 0; row <= Rows; row++) GUI.DrawTexture(new Rect(plot.x, Height(low + row * step), plot.width, 1f), Texture2D.whiteTexture);
            for (int i = 0; i < columns; i++) GUI.DrawTexture(new Rect(Across(i), plot.y, 1f, plot.height), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, 0.5f);
            GUI.DrawTexture(new Rect(plot.x, Height(0), plot.width, 1f), Texture2D.whiteTexture);
            GUI.color = was;

            var amount = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, wordWrap = false, fontSize = 10 };
            var under = new GUIStyle(amount) { alignment = TextAnchor.UpperCenter };
            for (int row = 0; row <= Rows; row++)
            {
                double mark = low + row * step;
                amount.normal.textColor = mark < -step / 2 ? StoppedColour : (Color)Ink;
                GUI.Label(new Rect(area.x, Height(mark) - 8f, AxisWidth - 3f, 16f), write(Math.Abs(mark) < step / 2 ? 0 : mark), amount);
            }
            // Named only as often as the names have room.
            int apart = every;
            while (apart * plot.width / columns < 24f) apart += every;
            for (int i = 0; i < columns; i++)
            {
                if (i % apart == 0) GUI.Label(new Rect(Across(i) - 24f, plot.yMax + 2f, 48f, 32f), label(i), under);
            }
            if (Event.current.type != EventType.Repaint) return;

            foreach (var line in lines)
            {
                GUI.color = line.Colour;
                Vector2? before = null;
                for (int i = 0; i < line.Values.Length; i++)
                {
                    if (!line.Values[i].HasValue)
                    {
                        before = null;
                        continue;
                    }
                    var point = new Vector2(Across(i), Height(line.Values[i].Value));
                    Dot(point, 5f);
                    if (before.HasValue)
                    {
                        // A line is a row of small squares, which stays inside the scrolled window.
                        int dots = Mathf.CeilToInt(Vector2.Distance(before.Value, point) / 1.5f);
                        for (int d = 1; d < dots; d++) Dot(Vector2.Lerp(before.Value, point, d / (float)dots), 2f);
                    }
                    before = point;
                }
            }
            GUI.color = was;
        }

        private static double NiceStep(double at)
        {
            double power = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(at, 1))));
            foreach (var step in new[] { 1, 2, 5, 10 })
            {
                if (step * power >= at) return step * power;
            }
            return 10 * power;
        }

        private static void Dot(Vector2 at, float size) =>
            GUI.DrawTexture(new Rect(at.x - size / 2f, at.y - size / 2f, size, size), Texture2D.whiteTexture);
    }
}
