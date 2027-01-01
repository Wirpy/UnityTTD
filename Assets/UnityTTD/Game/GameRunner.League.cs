using System;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The league table, with what is for sale, each company's rating, and your own name and colours.</summary>
    public partial class GameRunner
    {
        private enum CompanyPage { League, Rating, Yours }

        private static readonly string[] CompanyPageNames = { "League", "Performance", "Your company" };

        private CompanyPage companyPage;
        /// <summary>Whose rating is shown.</summary>
        private int ratedCompany = -1;
        private string companyName, managerName;
        /// <summary>The company the two names above were read from.</summary>
        private Company namesOf;
        /// <summary>The kind of vehicle whose colours are being picked, or -1.</summary>
        private int liveryKind = -1;

        private void DrawLeague()
        {
            companyPage = (CompanyPage)GUILayout.Toolbar((int)companyPage, CompanyPageNames);
            if (companyPage == CompanyPage.Rating) DrawRating();
            else if (companyPage == CompanyPage.Yours) DrawYourCompany();
            else DrawLeagueTable();
        }

        private void DrawLeagueTable()
        {
            GUILayout.Label("Companies, by what they are worth");
            int place = 1;
            foreach (var company in simulation.League())
            {
                GUILayout.BeginHorizontal();
                string you = company.Id == localCompany ? " (you)" : "";
                GUI.DrawTexture(GUILayoutUtility.GetRect(FaceWidth / 2f, FaceHeight / 2f, GUILayout.ExpandWidth(false)), FacePicture(company.Face));
                string manager = company.Manager.Length > 0 ? $", run by {company.Manager}" : "";
                GUILayout.Label($"{place++}. {company.Name}{you}{manager}: {Money(simulation.CompanyValue(company))}, rating {simulation.PerformanceScore(company)}");
                if (company.Id != localCompany && Small(lookedInto == company.Id ? "Close" : "Look into")) lookedInto = lookedInto == company.Id ? -1 : company.Id;
                if (company.Id != localCompany && (simulation.IsForSale(company) || company.Computer && !simulation.Networked))
                {
                    int id = company.Id;
                    if (GUILayout.Button($"Buy for {Money(simulation.TakeoverPrice(company))}", GUILayout.Width(130f)))
                    {
                        Do(new BuyCompanyCommand(id), r => message = r.Error ?? "Company bought.");
                    }
                }
                GUILayout.EndHorizontal();
            }
            DrawRival();
        }

        private void DrawRating()
        {
            if (ratedCompany < 0 || ratedCompany >= simulation.Companies.Count || simulation.Companies[ratedCompany].Closed)
            {
                ratedCompany = localCompany;
            }
            foreach (var company in simulation.Companies)
            {
                if (company.Closed) continue;
                if (GUILayout.Button((company.Id == ratedCompany ? "> " : "") + company.Name)) ratedCompany = company.Id;
            }

            int total = 0, most = 0;
            foreach (var line in simulation.Performance(simulation.Companies[ratedCompany]))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(line.Name, GUILayout.Width(90f));
                var bar = GUILayoutUtility.GetRect(100f, 16f, GUILayout.Width(100f));
                var was = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.2f);
                GUI.DrawTexture(new Rect(bar.x, bar.y + 4f, bar.width, 12f), Texture2D.whiteTexture);
                GUI.color = new Color(0.4f, 0.75f, 0.45f);
                GUI.DrawTexture(new Rect(bar.x, bar.y + 4f, bar.width * line.Points / line.MaxPoints, 12f), Texture2D.whiteTexture);
                GUI.color = was;
                GUILayout.Label($"{line.Points}/{line.MaxPoints}", GUILayout.Width(60f));
                GUILayout.Label($"{Math.Min(line.Have, line.Needed):N0} of {line.Needed:N0}");
                GUILayout.EndHorizontal();
                total += line.Points;
                most += line.MaxPoints;
            }
            GUILayout.Label($"Total: {total} of {most}");
            GUILayout.Label("Vehicles: those that made a profit last year. Stations: those called at lately.");
            GUILayout.Label("Min. profit: the worst vehicle over two years old. Incomes: the worst and best quarter of the last twelve.");
            GUILayout.Label("Delivered: the last four quarters. Cargo: kinds delivered last quarter.");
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
            companyName = TextBox("company name", companyName, Simulation.MaxNameLength);
            if (Small("Rename")) Do(new SetCompanyNameCommand(companyName), r => Report(r, "Renamed."));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Manager", GUILayout.Width(70f));
            managerName = TextBox("manager name", managerName, Simulation.MaxNameLength);
            if (Small("Rename")) Do(new SetManagerNameCommand(managerName), r => Report(r, "Renamed."));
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
