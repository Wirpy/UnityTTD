using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Opening things by clicking them on the map, as in OpenTTD: vehicles, the names of towns,
    /// stations and signs, and stations, depots, industries and headquarters themselves. Only the
    /// Look tool opens things; with any other, a click does what the tool does.
    /// </summary>
    public partial class GameRunner
    {
        private enum Subject { Vehicle, Town, Station, TruckStop, Depot, Industry, Headquarters, Tile, Place }

        // What the information window being drawn is about.
        private Subject subject => current.Subject;
        private TileCoord subjectTile => current.Tile;
        private int subjectId => current.Id;

        private bool LooksAtThings => tool == Tool.Look && placing == null && !simulation.Editing;

        /// <summary>A name written on the map, and what clicking it does.</summary>
        private struct MapSign
        {
            public Rect Area;
            public string Text;
            public Action Open;
            /// <summary>The owner's colour for the board of a station.</summary>
            public Color? Board;
        }

        private static GUIStyle SignStyle() => nameStyle;

        /// <summary>
        /// Every name in view, those that win a click last: player signs, then towns, then stations,
        /// which is the order OpenTTD picks them in.
        /// </summary>
        private IEnumerable<MapSign> MapSigns()
        {
            var style = SignStyle();
            if (see[SeeKind.Signs] == SeeMode.Hidden) yield break;

            // Built at the point on screen over or under a place on the map.
            MapSign? At(TileCoord tile, float above, bool below, string text, Action open)
            {
                var place = new Vector3(tile.X + 0.5f, 0f, tile.Y + 0.5f);
                var point = Camera.main.WorldToScreenPoint(place + Vector3.up * (world.GroundHeight(place) + above));
                if (point.z <= 0f) return null;
                var size = style.CalcSize(new GUIContent(text));
                float y = (Screen.height - point.y) / uiScale + (below ? 6f : -size.y);
                var area = new Rect(point.x / uiScale - size.x / 2f, y, size.x, size.y);
                if (OverBars(area)) return null;
                return new MapSign { Area = area, Text = text, Open = open };
            }

            bool Wanted(int owner) => playerOptions.rivalSigns || owner == localCompany || owner < 0;

            foreach (var sign in simulation.Signs)
            {
                if (!Wanted(sign.Owner)) continue;
                var tile = sign.Tile;
                var shown = At(tile, 0.3f, false, sign.Text, () => ClickWithSignTool(tile));
                if (shown.HasValue) yield return shown.Value;
            }
            for (int i = 0; playerOptions.townNames && i < simulation.Towns.Count; i++)
            {
                var town = simulation.Towns[i];
                int index = i;
                var shown = At(town.Centre, 1.6f, false, $"{town.Name} ({town.Population})", () => OpenInfo(Subject.Town, default, index));
                if (shown.HasValue) yield return shown.Value;
            }

            foreach (var tile in WaypointsAndBuoys())
            {
                if (!playerOptions.waypointNames) break;
                if (!Wanted(simulation.Map.OwnerAt(tile))) continue;
                var at = tile;
                var shown = At(tile, 0f, true, simulation.PlaceNameAt(tile), () => OpenInfo(Subject.Place, at));
                if (shown.HasValue) yield return shown.Value;
            }
            if (!playerOptions.stationNames) yield break;
            var stations = new List<Station>(simulation.Stations);
            foreach (var station in stations)
            {
                if (!Wanted(station.Owner)) continue;
                var tile = station.Tile;
                var icons = station is RailStation ? TrainIcon : station is Dock ? ShipIcon : station is Airport ? PlaneIcon : BusIcon;
                var shown = At(simulation.NamePlaceOf(tile), 0f, true, Iconed(icons, simulation.StationName(station)), () => OpenInfo(Subject.Station, tile));
                if (shown.HasValue) yield return Boarded(shown.Value, tile);
            }
            foreach (var stop in simulation.TruckStops)
            {
                if (!Wanted(stop.Owner)) continue;
                // One built beside a train station, dock or airport goes by that station's name.
                if (stations.Exists(s => (s is RailStation rail && rail.Cargo.SameStationAs(stop.Cargo))
                    || (s is HubStation hub && hub.Cargo.SameStationAs(stop.Cargo)))) continue;
                var tile = stop.Tile;
                var shown = At(simulation.NamePlaceOf(tile), 0f, true, Iconed(LorryIcon, simulation.TruckStopName(stop)), () => OpenInfo(Subject.TruckStop, tile));
                if (shown.HasValue) yield return Boarded(shown.Value, tile);
            }
        }

        // OpenTTD's little pictures, where its font has them.
        private const string TrainIcon = "\uE2B4", LorryIcon = "\uE2B5", BusIcon = "\uE2B6", PlaneIcon = "\uE2B7", ShipIcon = "\uE2B8";

        private string Iconed(string icon, string name) => playerOptions.pixelFont ? $"{name} {icon}" : name;

        private MapSign Boarded(MapSign sign, TileCoord tile)
        {
            int owner = simulation.Map.OwnerAt(tile);
            if (owner >= 0 && owner < simulation.Companies.Count)
                sign.Board = WorldView.CompanyColours[(int)simulation.Companies[owner].Colour];
            return sign;
        }

        private void DrawMapSigns()
        {
            // See-through names lose the board behind them, as in OpenTTD.
            var style = see[SeeKind.Signs] == SeeMode.SeeThrough ? mapText : SignStyle();
            // Boxes take no clicks, so that building tools work through them.
            foreach (var sign in MapSigns())
            {
                if (style == mapText) GUI.Label(sign.Area, sign.Text, style);
                else
                {
                    var was = GUI.backgroundColor;
                    if (sign.Board.HasValue) GUI.backgroundColor = sign.Board.Value;
                    GUI.Box(sign.Area, sign.Text, style);
                    GUI.backgroundColor = was;
                }
            }
        }

        /// <summary>Opens whatever was clicked: a name first, then a vehicle, then what is on the tile.</summary>
        private void OpenAt(Vector2 point)
        {
            CloseSign();
            Action open = null;
            foreach (var sign in MapSigns())
            {
                if (sign.Area.Contains(point)) open = sign.Open;
            }
            if (open != null)
            {
                open();
                sounds.Play(SoundId.Click);
                return;
            }

            var vehicle = world.VehicleAt(Camera.main, new Vector2(point.x * uiScale, Screen.height - point.y * uiScale));
            if (vehicle != null) ClickVehicle(vehicle);
            else
            {
                if (!TileUnder(point, out var tile)) return;
                if (IsWaypointOrBuoy(tile))
                {
                    OpenInfo(Subject.Place, tile);
                    sounds.Play(SoundId.Click);
                    return;
                }
                switch (simulation.ClickKindAt(tile))
                {
                    case ClickKind.Station: OpenInfo(Subject.Station, tile); break;
                    case ClickKind.TruckStop: OpenInfo(Subject.TruckStop, tile); break;
                    case ClickKind.Depot: OpenInfo(Subject.Depot, tile); break;
                    case ClickKind.Industry: OpenInfo(Subject.Industry, simulation.Cargo.At(tile).Tile); break;
                    case ClickKind.Headquarters: OpenInfo(Subject.Headquarters, tile, simulation.Map.OwnerAt(tile)); break;
                    default: return;
                }
            }
            sounds.Play(SoundId.Click);
        }

        private void OpenInfo(Subject what, TileCoord tile, int id = 0)
        {
            Open(what == Subject.Vehicle ? Window.Vehicle : what == Subject.Depot ? Window.Depot : Window.Info, what, tile, id);
        }

        private IVehicle SubjectVehicle() => VehicleOf(subjectId);

        private Industry SubjectIndustry()
        {
            foreach (var industry in simulation.Cargo.Industries)
            {
                if (industry.Tile.Equals(subjectTile)) return industry;
            }
            return null;
        }

        private string InfoTitle()
        {
            switch (subject)
            {
                case Subject.Vehicle:
                    var vehicle = SubjectVehicle();
                    return vehicle == null ? "Vehicle" : $"{vehicle.Kind} {vehicle.Number}";
                case Subject.Town: return simulation.Towns[subjectId].Name;
                case Subject.Station:
                    var station = simulation.StationAt(subjectTile);
                    return station == null ? "Station" : simulation.StationName(station);
                case Subject.TruckStop:
                    var stop = simulation.TruckStopAt(subjectTile);
                    return stop == null ? "Truck stop" : simulation.TruckStopName(stop);
                case Subject.Depot:
                    var kind = simulation.DepotKindAt(subjectTile);
                    return !kind.HasValue ? "Depot" : kind == DepotKind.Hangar ? "Hangar" : simulation.PlaceNameAt(subjectTile);
                case Subject.Industry: return SubjectIndustry()?.Type.name ?? "Industry";
                case Subject.Tile: return "Land information";
                case Subject.Place:
                    var place = simulation.PlaceKindAt(subjectTile);
                    return place == NamedPlace.Buoy ? "Buoy" : "Waypoint";
                default: return "Headquarters";
            }
        }

        private void DrawInfo()
        {
            if (PlacePictured(current) != null) DrawPlacePicture();
            switch (subject)
            {
                case Subject.Town: DrawTown(subjectId); break;
                case Subject.Station:
                    var station = simulation.StationAt(subjectTile);
                    if (station == null) GUILayout.Label("That station is gone.");
                    else
                    {
                        DrawOwner(station.Owner);
                        DrawStation(station);
                        DrawReachButton(subjectTile);
                        DrawAirportClosure(station);
                        DrawCallers(subjectTile);
                    }
                    break;
                case Subject.TruckStop:
                    var stop = simulation.TruckStopAt(subjectTile);
                    if (stop == null) GUILayout.Label("That truck stop is gone.");
                    else
                    {
                        DrawOwner(stop.Owner);
                        DrawTruckStop(stop);
                        DrawReachButton(subjectTile);
                        DrawCallers(subjectTile);
                    }
                    break;
                case Subject.Industry: DrawIndustryInfo(); break;
                case Subject.Headquarters: DrawHeadquartersInfo(); break;
                case Subject.Tile: DrawTileInfo(); break;
                case Subject.Place: DrawPlaceInfo(); break;
            }
        }

        private void DrawOwner(int company)
        {
            if (company != localCompany && company >= 0 && company < simulation.Companies.Count)
            {
                GUILayout.Label($"Belongs to {simulation.Companies[company].Name}.");
            }
        }

        private void DrawIndustryInfo()
        {
            var industry = SubjectIndustry();
            if (industry == null)
            {
                GUILayout.Label("That industry has closed.");
                return;
            }
            string Names(IEnumerable<string> ids)
            {
                var names = new List<string>();
                foreach (var id in ids) names.Add(simulation.Cargo.Content.Cargo(id).name.ToLowerInvariant());
                return string.Join(", ", names);
            }

            var accepts = Names(industry.Type.accepts ?? new string[0]);
            if (accepts != "") GUILayout.Label($"Takes: {accepts}");
            var makes = Names(industry.Type.Outputs);
            if (makes != "")
            {
                GUILayout.Label($"Makes: {makes}");
                if (industry.Rate > 0) GUILayout.Label($"{industry.Rate} in each batch");
                if (simulation.Settings.setProduction && industry.Extracts)
                {
                    int rate = industry.Rate;
                    GUILayout.BeginHorizontal();
                    if (Small("Half")) rate = Math.Max(1, industry.Rate / 2);
                    if (Small("Less")) rate = Math.Max(1, industry.Rate - 1);
                    if (Small("More")) rate = Math.Min(255, industry.Rate + 1);
                    if (Small("Double")) rate = Math.Min(255, industry.Rate * 2);
                    GUILayout.EndHorizontal();
                    if (rate != industry.Rate) DoAsHost(new SandboxSetProductionCommand(industry.Tile, rate));
                }
            }
            DrawProduction(industry);
            GUILayout.Label($"{industry.Received} delivered here so far");
            if (industry.Wrecked) GUILayout.Label("Wrecked: it produces nothing for now.");
            GUILayout.BeginHorizontal();
            if (Small("Show")) Look(industry.Tile);
            DrawHistoryButton(Subject.Industry, industry.Tile);
            if (Small("Industry chain"))
            {
                chainPick = industry.Type.id;
                Open(Window.Chain);
            }
            GUILayout.EndHorizontal();
        }

        private void DrawHeadquartersInfo()
        {
            if (simulation.Map[subjectTile] != TileType.Headquarters) GUILayout.Label("The headquarters has moved.");
            else if (subjectId == localCompany) DrawCompany();
            else
            {
                DrawOwner(subjectId);
                GUILayout.Label($"Company value: {Money(simulation.CompanyValue(simulation.Companies[subjectId]))}");
            }
        }
    }
}
