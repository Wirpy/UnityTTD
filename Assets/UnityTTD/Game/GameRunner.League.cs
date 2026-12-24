using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The league table, with what is for sale.</summary>
    public partial class GameRunner
    {
        private static readonly Rect LeaguePanel = new Rect(320, 10, 420, 300);

        private void DrawLeague()
        {
            GUILayout.BeginArea(LeaguePanel, GUI.skin.box);
            GUILayout.Label("Companies, by what they are worth");
            int place = 1;
            foreach (var company in simulation.League())
            {
                GUILayout.BeginHorizontal();
                string you = company.Id == localCompany ? " (you)" : "";
                GUILayout.Label($"{place++}. {company.Name}{you}: {Money(simulation.CompanyValue(company))}");
                if (company.Id != localCompany && simulation.IsForSale(company))
                {
                    int id = company.Id;
                    if (GUILayout.Button($"Buy for {Money(simulation.TakeoverPrice(company))}", GUILayout.Width(130f)))
                    {
                        Do(new BuyCompanyCommand(id), r => message = r.Error ?? "Company bought.");
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndArea();
        }
    }
}
