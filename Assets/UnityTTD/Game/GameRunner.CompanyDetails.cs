using System;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The manager's face, the second colour, groups' colours and what the company owns.</summary>
    public partial class GameRunner
    {
        /// <summary>The part of the face window that is open, and the colour being picked: -1 for none.</summary>
        private bool pickingFace, pickingTrim;
        private int pickingGroup = -1;
        private string faceNumber = "";
        private Holdings held;
        private UpkeepBill heldBill;
        private float heldAt = -10f;
        private Company heldBy;

        private void SetFace(int face) => Do(new SetManagerFaceCommand(face), r => message = r.Error ?? "");

        private void DrawFaceAndTrim(Company company)
        {
            GUILayout.BeginHorizontal();
            var place = GUILayoutUtility.GetRect(FaceWidth * 2, FaceHeight * 2, GUILayout.ExpandWidth(false));
            GUI.DrawTexture(place, FacePicture(company.Face));
            GUILayout.BeginVertical();
            if (Small(pickingFace ? "Done" : "Change face"))
            {
                pickingFace = !pickingFace;
                faceNumber = company.Face.ToString();
            }
            if (Small("New face"))
            {
                // Only the choice is random; the game itself is not touched until the command.
                int face = UnityEngine.Random.Range(0, ManagerFace.Count);
                faceNumber = face.ToString();
                SetFace(face);
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            if (pickingFace)
            {
                for (int part = 0; part < ManagerFace.Parts.Length; part++)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(T(ManagerFace.Parts[part]), GUILayout.Width(100f));
                    int choice = ManagerFace.Get(company.Face, part), picked = choice;
                    if (Small("<")) picked--;
                    GUILayout.Label($"{choice + 1}/{ManagerFace.Choices[part]}", GUILayout.Width(40f));
                    if (Small(">")) picked++;
                    GUILayout.EndHorizontal();
                    if (picked != choice) SetFace(ManagerFace.With(company.Face, part, picked));
                }
                GUILayout.BeginHorizontal();
                GUILayout.Label(T("Face number"), GUILayout.Width(100f));
                faceNumber = TextBox("face number", faceNumber, 9, GUILayout.Width(90f));
                if (Small("Use") && int.TryParse(faceNumber, out int typed)) SetFace(typed);
                GUILayout.EndHorizontal();
            }

            var names = Enum.GetNames(typeof(CompanyColour));
            string trim = company.HasSecondColour ? company.SecondColour.ToString() : T("company colour");
            if (GUILayout.Button($"{T("Second colour, for roofs")}: {trim}")) pickingTrim = !pickingTrim;
            if (!pickingTrim) return;
            if (company.HasSecondColour && Small("Use the company colour")) PaintTrim(null);
            int now = company.HasSecondColour ? (int)company.SecondColour : -1;
            int wanted = GUILayout.SelectionGrid(now, names, 4);
            if (wanted != now) PaintTrim((CompanyColour)wanted);
        }

        private void PaintTrim(CompanyColour? colour)
        {
            pickingTrim = false;
            Do(new SetSecondColourCommand(colour), result =>
            {
                message = result.Error ?? "";
                world.Refresh();
            });
        }

        private void DrawGroupColours()
        {
            bool any = false;
            var names = Enum.GetNames(typeof(CompanyColour));
            foreach (var group in simulation.Groups)
            {
                if (group.Owner != localCompany) continue;
                if (!any) GUILayout.Label(T("Colours of vehicle groups:"));
                any = true;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{group.Name} ({T(group.Kind.ToString())})");
                for (int second = 0; second < 2; second++)
                {
                    var own = second == 0 ? group.Colour : group.SecondColour;
                    int key = group.Id * 2 + second;
                    string label = $"{T(second == 0 ? "Main" : "Trim")}: {(own.HasValue ? own.Value.ToString() : "-")}";
                    if (GUILayout.Button(label, GUILayout.ExpandWidth(false))) pickingGroup = pickingGroup == key ? -1 : key;
                }
                GUILayout.EndHorizontal();
                if (pickingGroup / 2 != group.Id || pickingGroup < 0) continue;

                bool trim = pickingGroup % 2 == 1;
                var had = trim ? group.SecondColour : group.Colour;
                int now = had.HasValue ? (int)had.Value : -1;
                CompanyColour? picked = had;
                if (had.HasValue && Small("No colour of its own")) picked = null;
                int wanted = GUILayout.SelectionGrid(now, names, 4);
                if (wanted != now) picked = (CompanyColour)wanted;
                if (picked == had) continue;
                pickingGroup = -1;
                Do(new SetGroupColourCommand(group.Id, trim, picked), result =>
                {
                    message = result.Error ?? "";
                    world.Refresh();
                });
            }
        }

        private void DrawHoldings(Company company)
        {
            // Counting walks the whole map, so it is not done for every event.
            if (Event.current.type == EventType.Layout && (heldBy != company || Time.unscaledTime - heldAt > 2f))
            {
                held = simulation.HoldingsOf(company);
                heldBill = simulation.InfrastructureUpkeep(company);
                heldBy = company;
                heldAt = Time.unscaledTime;
            }
            if (held == null) return;
            GUILayout.Space(6f);
            GUILayout.Label(T("Infrastructure:"));
            bool charged = simulation.RuleValue(GameRule.Upkeep) != 0;
            void Row(string what, int count, double bill)
            {
                if (count == 0) return;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"  {count:N0} {T(what)}");
                if (charged && bill > 0) GUILayout.Label($"{Money(bill)} {T("a month")}", GUILayout.ExpandWidth(false));
                GUILayout.EndHorizontal();
            }
            int rail = 0;
            foreach (int pieces in held.Rail) rail += pieces;
            // The bill for track is for all kinds together, as each makes the others dearer.
            Row("rail pieces", rail, heldBill.Rail);
            for (int i = 0; i < held.Rail.Length; i++)
            {
                if (held.Rail[i] > 0 && held.Rail[i] != rail) GUILayout.Label($"      {held.Rail[i]:N0} {T(((RailType)i).ToString())}");
            }
            Row("signals", held.Signals, heldBill.Signals);
            Row("road pieces", held.Road, held.Tram == 0 ? heldBill.Road : 0);
            Row("tram pieces", held.Tram, held.Road == 0 ? heldBill.Road : 0);
            if (held.Road > 0 && held.Tram > 0 && charged) GUILayout.Label($"      {T("Road and tramway together")}: {Money(heldBill.Road)} {T("a month")}");
            Row("water tiles", held.Water, heldBill.Water);
            Row("station tiles", held.StationTiles, heldBill.Stations);
            Row("airports", held.Airports, heldBill.Airports);
            if (rail + held.Road + held.Tram + held.Water + held.StationTiles + held.Airports == 0) GUILayout.Label("  " + T("None"));
        }
    }
}
