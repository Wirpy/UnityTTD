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
        private static readonly string[] GraphCaptions =
        {
            "Money earned by carrying, each quarter",
            "Income less running costs, upkeep and interest, each quarter",
            "Passengers and cargo delivered, each quarter",
            "Company value at the end of each quarter",
            "Performance rating at the end of each quarter, out of 1000",
            "Pay for ten carried twenty tiles, by days on the way",
        };

        private const float ChartWidth = 400f, ChartHeight = 220f, AxisWidth = 70f;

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
            graph = GUILayout.SelectionGrid(graph, Translated(GraphNames), 3);
            GUILayout.Label(GraphCaptions[graph]);
            if (graph == 5) DrawPayRates();
            else DrawCompanyGraph();
        }

        /// <summary>Things delivered and ratings are plain numbers; the other graphs show money.</summary>
        private string Figure(double value) => graph == 2 || graph == 4 ? value.ToString("N0") : Money(value);

        private void DrawCompanyGraph()
        {
            // Quarters are counted from year 0, so that companies founded at different times line up.
            int first = int.MaxValue, last = int.MinValue;
            var shown = new List<Company>();
            foreach (var company in simulation.Companies)
            {
                if (company.Closed || hiddenCompanies.Contains(company.Id)) continue;
                shown.Add(company);
                foreach (var quarter in company.History)
                {
                    int at = quarter.Year * 4 + quarter.Quarter - 1;
                    first = Math.Min(first, at);
                    last = Math.Max(last, at);
                }
            }

            if (first > last) GUILayout.Label("The first figures come at the end of the quarter.");
            else
            {
                var lines = new List<GraphLine>();
                foreach (var company in shown)
                {
                    var line = new GraphLine { Colour = WorldView.CompanyColours[(int)company.Colour], Values = new double?[last - first + 1] };
                    foreach (var quarter in company.History)
                    {
                        line.Values[quarter.Year * 4 + quarter.Quarter - 1 - first] = graph == 0 ? quarter.Income
                            : graph == 1 ? quarter.OperatingProfit : graph == 2 ? quarter.Delivered
                            : graph == 3 ? quarter.CompanyValue : quarter.Score;
                    }
                    lines.Add(line);
                }
                Chart(lines, $"Q{first % 4 + 1} {simulation.YearLabel(first / 4)}", $"Q{last % 4 + 1} {simulation.YearLabel(last / 4)}", Figure);
            }

            // The key: click a company to hide or show it.
            foreach (var company in simulation.Companies)
            {
                if (company.Closed || company.History.Count == 0) continue;
                var latest = company.History[company.History.Count - 1];
                double figure = graph == 0 ? latest.Income : graph == 1 ? latest.OperatingProfit
                    : graph == 2 ? latest.Delivered : graph == 3 ? latest.CompanyValue : latest.Score;
                Key(hiddenCompanies, company.Id, WorldView.CompanyColours[(int)company.Colour], $"{company.Name}: {Figure(figure)}");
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
            Chart(lines, simulation.Duration(0), simulation.Duration(Last * daysPerPeriod), Money);

            for (int kind = 0; kind <= cargo.Length; kind++)
            {
                Key(hiddenCargo, kind, CargoColour(kind), kind == 0 ? "Passengers" : cargo[kind - 1].name);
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

        private static void Chart(List<GraphLine> lines, string from, string to, Func<double, string> write)
        {
            double low = 0, high = 1;
            foreach (var line in lines)
            {
                foreach (var value in line.Values)
                {
                    if (!value.HasValue) continue;
                    low = Math.Min(low, value.Value);
                    high = Math.Max(high, value.Value);
                }
            }

            var area = GUILayoutUtility.GetRect(ChartWidth, ChartHeight, GUILayout.Width(ChartWidth), GUILayout.Height(ChartHeight));
            var plot = new Rect(area.x + AxisWidth, area.y + 6f, area.width - AxisWidth - 6f, area.height - 30f);
            float Height(double value) => plot.yMax - (float)((value - low) / (high - low)) * plot.height;

            var was = GUI.color;
            // The company colours show up against a dark ground.
            GUI.color = new Color(0.15f, 0.15f, 0.15f, 1f);
            GUI.DrawTexture(plot, Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, 0.25f);
            foreach (var mark in new[] { high, 0, low }) GUI.DrawTexture(new Rect(plot.x, Height(mark), plot.width, 1f), Texture2D.whiteTexture);
            GUI.color = was;
            GUI.Label(new Rect(area.x, Height(high) - 8f, AxisWidth, 20f), write(high));
            GUI.Label(new Rect(area.x, Height(0) - 10f, AxisWidth, 20f), "0");
            if (low < 0) GUI.Label(new Rect(area.x, Height(low) - 8f, AxisWidth, 20f), write(low));
            GUI.Label(new Rect(plot.x, plot.yMax + 4f, 100f, 20f), from);
            GUI.Label(new Rect(plot.xMax - 70f, plot.yMax + 4f, 80f, 20f), to);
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
                    float x = plot.x + (line.Values.Length == 1 ? 0.5f : i / (float)(line.Values.Length - 1)) * plot.width;
                    var point = new Vector2(x, Height(line.Values[i].Value));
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

        private static void Dot(Vector2 at, float size) =>
            GUI.DrawTexture(new Rect(at.x - size / 2f, at.y - size / 2f, size, size), Texture2D.whiteTexture);
    }
}
