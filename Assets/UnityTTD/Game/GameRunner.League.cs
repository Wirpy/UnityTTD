using System;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The league table, with what is for sale, each company's rating, and your own name and colours: a window each.</summary>
    public partial class GameRunner
    {
        /// <summary>Whose rating is shown.</summary>
        private int ratedCompany = -1;
        private string companyName, managerName;
        /// <summary>The company the two names above were read from.</summary>
        private Company namesOf;
        /// <summary>The kind of vehicle whose colours are being picked, or -1.</summary>
        private int liveryKind = -1;

        /// <summary>
        /// OpenTTD's Company League Table: the place, the company's colour, its name and the title
        /// its rating earns. A click opens the company.
        /// </summary>
        private void DrawLeagueTable()
        {
            int place = 1;
            foreach (var company in simulation.PerformanceLeague())
            {
                GUILayout.BeginHorizontal();
                int id = company.Id;
                int rating = Simulation.LastRating(company);
                var tip = $"{T("Rating")}: {rating}. {T("Value")}: {Money(simulation.CompanyValue(company))}"
                    + (company.Manager.Length > 0 ? $". {T("Manager")}: {company.Manager}" : "");
                var line = GUILayoutUtility.GetRect(100f, 20f, GUILayout.ExpandWidth(true));
                if (GUI.Button(line, new GUIContent("", tip), shopRow)) Open(Window.Company, id: id);
                GUI.Label(new Rect(line.x, line.y + 1f, 28f, 18f), $"#{place++}", oneLine);
                CompanyIcon(new Rect(line.x + 30f, line.y + 5f, 14f, 10f), company);
                string you = id == localCompany ? $" ({T("you")})" : "";
                GUI.Label(new Rect(line.x + 50f, line.y + 1f, Mathf.Max(0f, line.width - 50f), 18f),
                    $"{company.Name}{you} '{T(Simulation.PerformanceTitle(rating))}'", oneLine);
                if (id != localCompany && Small(lookedInto == id ? "Close" : "Look into")) lookedInto = lookedInto == id ? -1 : id;
                if (id != localCompany && (simulation.IsForSale(company) || company.Computer && !simulation.Networked))
                {
                    if (GUILayout.Button($"Buy for {Money(simulation.TakeoverPrice(company))}", GUILayout.Width(130f)))
                    {
                        Do(new BuyCompanyCommand(id), r => message = r.Error ?? "Company bought.");
                    }
                }
                GUILayout.EndHorizontal();
            }
            DrawRival();
        }

        private static void CompanyIcon(Rect area, Company company)
        {
            var was = GUI.color;
            GUI.color = WorldView.CompanyColours[(int)company.Colour];
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = was;
        }

        /// <summary>What each line of the rating counts, in OpenTTD's words.</summary>
        private static readonly string[] RatingTips =
        {
            "Number of vehicles that turned a profit last year",
            "Number of recently-serviced stations",
            "The profit of the vehicle with the lowest income (only vehicles older than two years are considered)",
            "Amount of cash made in the quarter with the lowest profit of the last 12 quarters",
            "Amount of cash made in the quarter with the highest profit of the last 12 quarters",
            "Units of cargo delivered in the last four quarters",
            "Number of types of cargo delivered in the last quarter",
            "Amount of money this company has in the bank",
            "The amount of money this company has taken on loan",
        };

        /// <summary>The lines counted in money: the profit, the incomes, the money and the loan.</summary>
        private static bool CountsMoney(int line) => line >= 2 && line <= 4 || line >= 7;

        private static readonly Color RatingDone = new Color(0.25f, 0.6f, 0.25f), RatingLeft = new Color(0.7f, 0.2f, 0.15f);

        /// <summary>
        /// OpenTTD's Detailed Performance Rating: a button in each company's colour, then a line
        /// for each measure with its points, how far along it is, and the figures.
        /// </summary>
        private void DrawRating()
        {
            if (ratedCompany < 0 || ratedCompany >= simulation.Companies.Count || simulation.Companies[ratedCompany].Closed)
            {
                ratedCompany = localCompany;
            }
            int across = 0;
            GUILayout.BeginHorizontal();
            foreach (var company in simulation.Companies)
            {
                if (company.Closed) continue;
                if (across++ % 8 == 0 && across > 1)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
                var button = GUILayoutUtility.GetRect(30f, 22f, GUILayout.Width(30f));
                if (GUI.Toggle(button, company.Id == ratedCompany, new GUIContent("", company.Name), GUI.skin.button)) ratedCompany = company.Id;
                CompanyIcon(new Rect(button.center.x - 7f, button.center.y - 5f, 14f, 10f), company);
            }
            GUILayout.EndHorizontal();
            var rated = simulation.Companies[ratedCompany];
            GUILayout.Label(rated.Name);

            int total = 0, most = 0, number = 0;
            foreach (var line in simulation.Performance(rated))
            {
                int i = number++;
                var figures = !CountsMoney(i) ? $"({line.Have:N0}/{line.Needed:N0})" : $"({Money(line.Have)}/{Money(line.Needed)})";
                ScoreRow(line.Name, line.Points, Math.Min(line.Have, line.Needed) / line.Needed, figures, T(RatingTips[i]));
                total += line.Points;
                most += line.MaxPoints;
            }
            ScoreRow("Total", total, total / (double)most, $"({total}/{most})", T("Total points out of possible points"));
        }

        private void ScoreRow(string name, int points, double share, string figures, string tip)
        {
            var row = GUILayoutUtility.GetRect(100f, 20f, GUILayout.ExpandWidth(true));
            GUI.Label(row, new GUIContent("", tip));
            GUI.Label(new Rect(row.x, row.y + 1f, 90f, 18f), T(name) + ":", oneLine);
            GUI.Label(new Rect(row.x + 90f, row.y + 1f, 36f, 18f), points.ToString(), oneLine);
            var bar = new Rect(row.x + 130f, row.y + 3f, 90f, 14f);
            float done = Mathf.Clamp01((float)share);
            var was = GUI.color;
            GUI.color = RatingLeft;
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = RatingDone;
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * done, bar.height), Texture2D.whiteTexture);
            GUI.color = was;
            Shadowed(new Rect(bar.center.x - 14f, bar.y - 2f, 36f, 18f), $"{(int)(done * 100f)}%", Color.white, oneLine, false);
            GUI.Label(new Rect(row.x + 228f, row.y + 1f, Mathf.Max(0f, row.width - 228f), 18f), figures, oneLine);
        }

        private void DrawYourCompany()
        {
            var company = MyCompany;
            if (namesOf != company)
            {
                namesOf = company;
                companyName = company.Name;
                managerName = company.Manager;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Company", GUILayout.Width(70f));
            bool companyNameEnter = EnterIn("company name");
            companyName = TextBox("company name", companyName, Simulation.MaxNameLength);
            if (Small("Rename") | companyNameEnter) Do(new SetCompanyNameCommand(companyName), r => Report(r, "Renamed."));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Manager", GUILayout.Width(70f));
            bool managerNameEnter = EnterIn("manager name");
            managerName = TextBox("manager name", managerName, Simulation.MaxNameLength);
            if (Small("Rename") | managerNameEnter) Do(new SetManagerNameCommand(managerName), r => Report(r, "Renamed."));
            GUILayout.EndHorizontal();

            DrawFaceAndTrim(company);

            var colours = Enum.GetNames(typeof(CompanyColour));
            GUILayout.Label($"Company colour: {company.Colour}. Change it with the HQ tool.");
            GUILayout.Label("Colours by kind of vehicle:");
            var kinds = (VehicleKind[])Enum.GetValues(typeof(VehicleKind));
            foreach (var kind in kinds)
            {
                string now = company.HasOwnColour(kind) ? company.ColourOf(kind).ToString() : "company colour";
                if (GUILayout.Button($"{kind}: {now}")) liveryKind = liveryKind == (int)kind ? -1 : (int)kind;
                if (liveryKind != (int)kind) continue;

                int current = company.HasOwnColour(kind) ? (int)company.ColourOf(kind) : -1;
                if (current >= 0 && GUILayout.Button("Use the company colour")) Paint(kind, null);
                int picked = GUILayout.SelectionGrid(current, colours, 4);
                if (picked != current) Paint(kind, (CompanyColour)picked);
            }
            DrawGroupColours();
            DrawHoldings(company);
        }

        private void Paint(VehicleKind kind, CompanyColour? colour)
        {
            liveryKind = -1;
            Do(new SetLiveryCommand(kind, colour), result =>
            {
                message = result.Error ?? "";
                world.Refresh();
            });
        }
    }
}
