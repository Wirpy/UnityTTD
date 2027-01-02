using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// What the town, station and industry windows tell besides their names: acceptance, last
    /// month's figures, renaming, and the cargo history window.
    /// </summary>
    public partial class GameRunner
    {
        private string CargoWord(string id) => T(simulation.Cargo.Content.Cargo(id).name).ToLowerInvariant();

        private void DrawAccepts(TileCoord tile) => GUILayout.Label($"{T("Accepts")}: {CargoList(simulation.AcceptedAt(tile))}");

        private string CargoList(StationAcceptance what)
        {
            var names = new List<string>();
            if (what.Passengers) names.Add(T("Passengers").ToLowerInvariant());
            foreach (var id in what.Cargo) names.Add(CargoWord(id));
            return names.Count == 0 ? T("nothing") : string.Join(", ", names);
        }

        /// <summary>The button that opens the history graphs of what a window is about.</summary>
        private void DrawHistoryButton(Subject what, TileCoord tile, int id = 0)
        {
            if (Small("Cargo graph")) Open(Window.CargoHistory, what, tile, id);
        }

        private void DrawTownFigures(int t)
        {
            var town = simulation.Towns[t];
            var figures = town.Figures;
            if (figures.Months == 0) GUILayout.Label("Last month's figures come at the end of the month.");
            else
            {
                GUILayout.Label($"Passengers last month: {figures.Last(Town.PassengersCarried):N0} carried, of {figures.Last(Town.PassengersMade):N0}");
                GUILayout.Label($"Mail last month: {figures.Last(Town.MailCarried):N0} carried, of {figures.Last(Town.MailMade):N0}");
            }

            if (simulation.Settings.townGrowthRate == 0) GUILayout.Label("Towns are set not to grow.");
            else if (!town.Growing) GUILayout.Label("The town is not growing this month.");
            else
            {
                float days = simulation.SecondsPerGrowth(town) / simulation.Settings.daySeconds;
                GUILayout.Label($"The town grows about every {simulation.Duration(Mathf.Max(1f, days))}{(town.FundedMonths > 0 ? " (funded)" : "")}.");
            }
            var needs = simulation.GrowthNeeds(town);
            if (needs.Count > 0) GUILayout.Label(T("Cargo needed for town growth:"));
            foreach (var (id, delivered) in needs)
            {
                CargoLine(id, $"{T(simulation.Cargo.Content.Cargo(id).name)}: {T(delivered ? "delivered" : "required")}");
            }
            if (simulation.Settings.airportNoise) FigureRow(T("Noise limit in town"), $"{simulation.TownNoise(town)}  ({T("max")}: {simulation.AllowedNoise(town)})");
            GUILayout.Label($"Stations in use here: {simulation.StationsInUse(town)}. With one the town grows every month, and faster with up to five. With none it grows about one month in twelve.");

            GUILayout.BeginHorizontal();
            DrawHistoryButton(Subject.Town, default, t);
            if (localCompany == 0 && Small("Rename"))
            {
                renamingTown = t;
                placeText = town.Name;
            }
            GUILayout.EndHorizontal();
            if (renamingTown == t && DrawNameField("town name " + current.Serial, out bool save))
            {
                if (save) Do(new RenameTownCommand(t, placeText), r => Report(r, "Renamed."));
                renamingTown = -1;
            }
        }

        private int renamingTown = -1;
        private TileCoord? renamingPlace;
        private string placeText = "";

        /// <summary>A text field with its two buttons. True once one is pressed.</summary>
        private bool DrawNameField(string control, out bool save)
        {
            GUILayout.BeginHorizontal();
            bool enter = EnterIn(control);
            placeText = TextBox(control, placeText, Simulation.MaxPlaceNameLength);
            save = Small("Save name") | enter;
            bool cancel = Small("Cancel");
            GUILayout.EndHorizontal();
            return save || cancel;
        }

        /// <summary>The name of a depot, waypoint or buoy, with a way to change it.</summary>
        private void DrawPlaceName(TileCoord tile)
        {
            var name = simulation.PlaceNameAt(tile);
            if (name == null) return;
            GUILayout.BeginHorizontal();
            GUILayout.Label(name);
            if (Small("Rename"))
            {
                renamingPlace = tile;
                placeText = name;
            }
            GUILayout.EndHorizontal();
            if (renamingPlace.HasValue && renamingPlace.Value.Equals(tile) && DrawNameField("place name " + current.Serial, out bool save))
            {
                // An empty name goes back to the usual one.
                if (save) Do(new RenamePlaceCommand(tile, placeText), r => Report(r, "Renamed."));
                renamingPlace = null;
            }
        }

        /// <summary>The window of a waypoint or buoy.</summary>
        private void DrawPlaceInfo()
        {
            if (simulation.PlaceNameAt(subjectTile) == null)
            {
                GUILayout.Label("It is gone.");
                return;
            }
            DrawPlaceName(subjectTile);
            if (simulation.RailWaypointTiles(subjectTile).Count > 1 && simulation.Map.OwnerAt(subjectTile) == localCompany
                && Small("Move name")) MoveWaypointName(subjectTile);
            if (Small("Show")) Look(subjectTile);
            DrawCallers(subjectTile);
        }

        private bool IsWaypointOrBuoy(TileCoord tile)
        {
            var kind = simulation.PlaceKindAt(tile);
            return kind == NamedPlace.RailWaypoint || kind == NamedPlace.RoadWaypoint || kind == NamedPlace.Buoy;
        }

        private IEnumerable<TileCoord> WaypointsAndBuoys()
        {
            // Once for a waypoint over several tracks, over the tile its name is written on.
            foreach (var tile in simulation.RailWaypoints)
            {
                if (simulation.WaypointNamePlace(tile).Equals(tile)) yield return tile;
            }
            foreach (var tile in simulation.RoadWaypoints) yield return tile;
            foreach (var tile in simulation.Buoys) yield return tile;
        }

        /// <summary>Lines switched off under the history graphs.</summary>
        private readonly HashSet<int> hiddenHistory = new HashSet<int>();

        private string HistoryTitle()
        {
            switch (subject)
            {
                case Subject.Town: return simulation.Towns[subjectId].Name;
                default: return InfoTitle();
            }
        }

        private void DrawCargoHistory()
        {
            var series = new List<(string name, MonthLog log, int column)>();
            switch (subject)
            {
                case Subject.Town:
                    var town = simulation.Towns[subjectId];
                    series.Add(("Passengers made", town.Figures, Town.PassengersMade));
                    series.Add(("Passengers carried", town.Figures, Town.PassengersCarried));
                    series.Add(("Mail made", town.Figures, Town.MailMade));
                    series.Add(("Mail carried", town.Figures, Town.MailCarried));
                    break;
                case Subject.Industry:
                    var industry = SubjectIndustry();
                    if (industry == null) break;
                    int column = Industry.Made;
                    foreach (var id in industry.Type.Outputs)
                    {
                        string name = simulation.Cargo.Content.Cargo(id).name;
                        series.Add(($"{name} made", industry.Figures, column));
                        series.Add(($"{name} carried", industry.Figures, column + 1));
                        column = Industry.MadeAlso;
                    }
                    if ((industry.Type.accepts?.Length ?? 0) > 0) series.Add(("Delivered here", industry.Figures, Industry.Delivered));
                    break;
                default:
                    var station = subject == Subject.Station ? simulation.StationAt(subjectTile) : null;
                    if (station != null)
                    {
                        series.Add(("Passengers waiting", station.History, 0));
                        series.Add(("Passengers picked up", station.History, 1));
                    }
                    var cargo = simulation.CargoStationOn(subjectTile);
                    if (cargo == null) break;
                    foreach (var id in cargo.ServedCargo)
                    {
                        string name = simulation.Cargo.Content.Cargo(id).name;
                        series.Add(($"{name} waiting", cargo.HistoryOf(id), 0));
                        series.Add(($"{name} picked up", cargo.HistoryOf(id), 1));
                    }
                    break;
            }

            int months = 0;
            foreach (var entry in series) months = Math.Max(months, entry.log.Months);
            if (months == 0)
            {
                GUILayout.Label("The first figures come at the end of the month.");
                return;
            }

            GUILayout.Label("Each month, over the last two years at most");
            var lines = new List<GraphLine>();
            for (int i = 0; i < series.Count; i++)
            {
                if (hiddenHistory.Contains(i)) continue;
                var (_, log, column) = series[i];
                var values = new double?[months];
                // The newest month is at the right, whenever a line began.
                for (int m = 0; m < log.Months; m++) values[months - log.Months + m] = log.At(m, column);
                lines.Add(new GraphLine { Colour = CargoColour(i), Values = values });
            }
            // How many months ago, the last one at the right.
            Chart(lines, months, i => i == months - 1 ? T("last") : $"-{months - i}", 1, value => value.ToString("N0"), ChartHeight);
            for (int i = 0; i < series.Count; i++)
            {
                Key(hiddenHistory, i, CargoColour(i), $"{series[i].name}: {series[i].log.Last(series[i].column):N0}");
            }
        }
    }
}
