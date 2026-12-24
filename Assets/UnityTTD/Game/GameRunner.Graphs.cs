using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Bar charts of the last quarters, and of what each cargo pays.</summary>
    public partial class GameRunner
    {
        private static readonly string[] GraphNames = { "Income", "Profit", "Delivered", "Value", "Pay rates" };
        private int graph;
        private int rateCargo;

        private void DrawGraphs()
        {
            graph = GUILayout.SelectionGrid(graph, Translated(GraphNames), 3);
            var values = new List<double>();
            var labels = new List<string>();

            if (graph == 4) PayRates(values, labels);
            else
            {
                foreach (var quarter in MyCompany.History)
                {
                    values.Add(graph == 0 ? quarter.Income : graph == 1 ? quarter.OperatingProfit
                        : graph == 2 ? quarter.Delivered : quarter.CompanyValue);
                    labels.Add($"Q{quarter.Quarter} {quarter.Year}");
                }
                GUILayout.Label(graph == 0 ? "Money earned by carrying, each quarter"
                    : graph == 1 ? "Income less running costs and interest, each quarter"
                    : graph == 2 ? "Passengers and cargo delivered, each quarter"
                    : $"Company value. Now {Money(simulation.CompanyValue(MyCompany))}");
            }

            if (values.Count == 0)
            {
                GUILayout.Label("The first figures come at the end of the quarter.");
                return;
            }
            // The third graph counts things carried; the others are money.
            Bars(values, labels, graph == 2 ? (Func<double, string>)(v => v.ToString("N0")) : Money);
        }

        /// <summary>What ten units carried twenty tiles earn, by how long the trip takes.</summary>
        private void PayRates(List<double> values, List<string> labels)
        {
            var cargo = simulation.Cargo.Content.cargo;
            var names = new string[cargo.Length + 1];
            names[0] = "Passengers";
            for (int i = 0; i < cargo.Length; i++) names[i + 1] = cargo[i].name;
            rateCargo = GUILayout.SelectionGrid(Math.Min(rateCargo, names.Length - 1), names, 4);
            GUILayout.Label("Pay for ten carried twenty tiles, by days on the way");

            float daysPerPeriod = simulation.Settings.periodSeconds / simulation.Settings.daySeconds;
            for (int periods = 0; periods <= 60; periods += 4)
            {
                double pay;
                if (rateCargo == 0) pay = Fares.ForPassengers(10, 20, periods * simulation.Settings.periodSeconds, simulation.Settings);
                else
                {
                    var type = cargo[rateCargo - 1];
                    pay = CargoPayment.Income(type.basePayment, 20, 10, (int)(periods * daysPerPeriod), type.fastPeriods, type.slowPeriods);
                }
                values.Add(pay);
                labels.Add($"{periods * daysPerPeriod:N0} days");
            }
        }

        private static void Bars(List<double> values, List<string> labels, Func<double, string> write)
        {
            double most = 1;
            foreach (var value in values) most = Math.Max(most, Math.Abs(value));
            const float Longest = 220f;
            var was = GUI.color;
            for (int i = 0; i < values.Count; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(labels[i], GUILayout.Width(70f));
                var area = GUILayoutUtility.GetRect(Longest, 16f, GUILayout.Width(Longest));
                GUI.color = values[i] < 0 ? new Color(0.9f, 0.35f, 0.3f) : new Color(0.4f, 0.75f, 0.95f);
                GUI.DrawTexture(new Rect(area.x, area.y + 3f, (float)(Math.Abs(values[i]) / most) * Longest, 12f), Texture2D.whiteTexture);
                GUI.color = was;
                GUILayout.Label(write(values[i]));
                GUILayout.EndHorizontal();
            }
        }
    }
}
