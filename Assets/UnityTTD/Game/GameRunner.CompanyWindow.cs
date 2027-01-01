using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// One company's own windows, opened from the toolbar as in OpenTTD: what it is, its books
    /// and what it owns.
    /// </summary>
    public partial class GameRunner
    {
        /// <summary>Opens a window about a company, or shuts it if it is open.</summary>
        private void ToggleCompanyWindow(Window kind, int company)
        {
            var found = Find(kind, id: company);
            if (found != null) Shut(found);
            else Open(kind, id: company);
        }

        /// <summary>
        /// A toolbar button about companies: a left click opens your own company's window, a right
        /// click lists the companies to pick from.
        /// </summary>
        private void PressCompanyButton(Window kind, Rect under, params Choosable[] after)
        {
            if (Event.current.button != 1)
            {
                ToggleCompanyWindow(kind, localCompany);
                return;
            }
            var items = new List<Choosable>();
            foreach (var company in simulation.Companies)
            {
                if (company.Closed) continue;
                int id = company.Id;
                items.Add(new Choosable { Text = $"{company.Name} ({T("Company")} {id + 1})", Run = () => Open(kind, id: id), Ticked = Find(kind, id: id) != null });
            }
            items.AddRange(after);
            Drop("company " + kind, under, items.ToArray());
        }

        private Company WindowCompany =>
            current.Id >= 0 && current.Id < simulation.Companies.Count && !simulation.Companies[current.Id].Closed
                ? simulation.Companies[current.Id] : null;

        private void DrawFinances()
        {
            var company = WindowCompany;
            if (company == null)
            {
                GUILayout.Label(T("That company is gone."));
                return;
            }
            if (simulation.Economy.InRecession) GUILayout.Label(T("Recession: industries send out half as much."));
            FinancePanel.Draw(simulation, company, command => Do(command, r => message = r.Error ?? (command is BorrowCommand ? "Money borrowed." : "Loan repaid.")),
                Money, T, () => Open(Window.Infrastructure, id: company.Id), loans: company.Id == localCompany);
        }

        private void DrawCompanyView()
        {
            var company = WindowCompany;
            if (company == null)
            {
                GUILayout.Label(T("That company is gone."));
                return;
            }
            bool mine = company.Id == localCompany;

            GUILayout.BeginHorizontal();
            var face = GUILayoutUtility.GetRect(FaceWidth * 2, FaceHeight * 2, GUILayout.ExpandWidth(false));
            GUI.DrawTexture(face, FacePicture(company.Face));
            GUILayout.BeginVertical();
            FigureRow(T("Manager"), company.Manager.Length > 0 ? company.Manager : "-");
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{T("Colour scheme")}: ", GUILayout.ExpandWidth(false));
            var swatch = GUILayoutUtility.GetRect(28f, 12f, GUILayout.Width(28f));
            if (Event.current.type == EventType.Repaint)
            {
                var was = GUI.color;
                GUI.color = WorldView.CompanyColours[(int)company.Colour];
                GUI.DrawTexture(new Rect(swatch.x, swatch.y + 3f, 28f, 12f), Texture2D.whiteTexture);
                GUI.color = was;
            }
            GUILayout.EndHorizontal();
            var owned = new int[4];
            foreach (var vehicle in simulation.Vehicles)
            {
                if (vehicle.Owner != company.Id) continue;
                owned[vehicle is Train ? 0 : vehicle is RoadVehicle ? 1 : vehicle is Aircraft ? 2 : 3]++;
            }
            FigureRow(T("Vehicles"), $"{owned[0]} {T("trains")}, {owned[1]} {T("road vehicles")}");
            FigureRow("", $"{owned[2]} {T("aircraft")}, {owned[3]} {T("ships")}");
            FigureRow(T("Company value"), Money(simulation.CompanyValue(company)));
            FigureRow(T("Performance rating"), simulation.PerformanceScore(company).ToString());
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (company.Headquarters.HasValue)
            {
                if (GUILayout.Button(T("View headquarters"))) Look(company.Headquarters.Value);
            }
            else if (mine && GUILayout.Button(T("Build headquarters")))
            {
                bar = Bar.Land;
                if (!openBars.Contains(Bar.Land)) openBars.Add(Bar.Land);
                PickTool(Tool.Headquarters);
            }
            if (GUILayout.Button(T("Infrastructure"))) Open(Window.Infrastructure, id: company.Id);
            if (GUILayout.Button(T("Finances"))) Open(Window.Finances, id: company.Id);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (mine)
            {
                if (GUILayout.Button(T("Face, names and colours"))) ShowCompanyPage(CompanyPage.Yours);
                if (company.Headquarters.HasValue && GUILayout.Button(T("Move headquarters")))
                {
                    bar = Bar.Land;
                    if (!openBars.Contains(Bar.Land)) openBars.Add(Bar.Land);
                    PickTool(Tool.Headquarters);
                }
            }
            else if (simulation.IsForSale(company) || company.Computer && !simulation.Networked)
            {
                int id = company.Id;
                if (GUILayout.Button($"{T("Buy for")} {Money(simulation.TakeoverPrice(company))}")) Do(new BuyCompanyCommand(id), r => message = r.Error ?? "Company bought.");
            }
            GUILayout.EndHorizontal();
        }

        private void DrawInfrastructure()
        {
            var company = WindowCompany;
            if (company == null) GUILayout.Label(T("That company is gone."));
            else DrawHoldings(company);
        }
    }
}
