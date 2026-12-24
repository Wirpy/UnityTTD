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
        private enum Subject { Vehicle, Town, Station, TruckStop, Depot, Industry, Headquarters }

        /// <summary>What the information window is about.</summary>
        private Subject subject;
        /// <summary>Where it stands, for those that stay put.</summary>
        private TileCoord subjectTile;
        /// <summary>The id of the vehicle or company, or the place of the town in the list.</summary>
        private int subjectId;
        private bool showNames = true;

        private bool LooksAtThings => tool == Tool.Look && placing == null && !simulation.Editing;

        /// <summary>A name written on the map, and what clicking it does.</summary>
        private struct MapSign
        {
            public Rect Area;
            public string Text;
            public Action Open;
        }

        private static GUIStyle SignStyle()
        {
            var style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = Color.white;
            return style;
        }

        /// <summary>
        /// Every name in view, those that win a click last: player signs, then towns, then stations,
        /// which is the order OpenTTD picks them in.
        /// </summary>
        private IEnumerable<MapSign> MapSigns()
        {
            var style = SignStyle();

            // Built at the point on screen over or under a place on the map.
            MapSign? At(TileCoord tile, float above, bool below, string text, Action open)
            {
                var place = new Vector3(tile.X + 0.5f, 0f, tile.Y + 0.5f);
                var point = Camera.main.WorldToScreenPoint(place + Vector3.up * (world.GroundHeight(place) + above));
                if (point.z <= 0f) return null;
                var size = style.CalcSize(new GUIContent(text));
                float y = Screen.height - point.y + (below ? 6f : -size.y);
                var area = new Rect(point.x - size.x / 2f, y, size.x, size.y);
                if (area.Overlaps(Panel)) return null;
                return new MapSign { Area = area, Text = text, Open = open };
            }

            foreach (var sign in simulation.Signs)
            {
                var tile = sign.Tile;
                var shown = At(tile, 0.3f, false, sign.Text, () => ClickWithSignTool(tile));
                if (shown.HasValue) yield return shown.Value;
            }
            if (!showNames) yield break;

            for (int i = 0; i < simulation.Towns.Count; i++)
            {
                var town = simulation.Towns[i];
                int index = i;
                var shown = At(town.Centre, 1.6f, false, $"{town.Name} ({town.Houses})", () => OpenInfo(Subject.Town, default, index));
                if (shown.HasValue) yield return shown.Value;
            }

            var stations = new List<Station>(simulation.Stations);
            foreach (var station in stations)
            {
                var tile = station.Tile;
                var shown = At(tile, 0f, true, simulation.StationName(station), () => OpenInfo(Subject.Station, tile));
                if (shown.HasValue) yield return shown.Value;
            }
            foreach (var stop in simulation.TruckStops)
            {
                // One built beside a train station, dock or airport goes by that station's name.
                if (stations.Exists(s => (s is RailStation rail && rail.Cargo.SameStationAs(stop.Cargo))
                    || (s is HubStation hub && hub.Cargo.SameStationAs(stop.Cargo)))) continue;
                var tile = stop.Tile;
                var shown = At(tile, 0f, true, simulation.TruckStopName(stop), () => OpenInfo(Subject.TruckStop, tile));
                if (shown.HasValue) yield return shown.Value;
            }
        }

        private void DrawMapSigns()
        {
            var style = SignStyle();
            // Boxes take no clicks, so that building tools work through them.
            foreach (var sign in MapSigns()) GUI.Box(sign.Area, sign.Text, style);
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

            var vehicle = world.VehicleAt(Camera.main, new Vector2(point.x, Screen.height - point.y));
            if (vehicle != null) OpenInfo(Subject.Vehicle, default, IdOf(vehicle));
            else
            {
                if (!TileUnder(point, out var tile)) return;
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
            subject = what;
            subjectTile = tile;
            subjectId = id;
            window = Window.Info;
            windowScroll = Vector2.zero;
            // The window would be hidden under the finances.
            showFinances = false;
        }

        private IVehicle SubjectVehicle()
        {
            foreach (var vehicle in simulation.Vehicles)
            {
                if (IdOf(vehicle) == subjectId) return vehicle;
            }
            return null;
        }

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
                    return !kind.HasValue ? "Depot" : kind == DepotKind.Hangar ? "Hangar" : $"{kind} depot";
                case Subject.Industry: return SubjectIndustry()?.Type.name ?? "Industry";
                default: return "Headquarters";
            }
        }

        private void DrawInfo()
        {
            switch (subject)
            {
                case Subject.Vehicle: DrawVehicleInfo(); break;
                case Subject.Town: DrawTown(subjectId); break;
                case Subject.Station:
                    var station = simulation.StationAt(subjectTile);
                    if (station == null) GUILayout.Label("That station is gone.");
                    else
                    {
                        DrawOwner(station.Owner);
                        DrawStation(station);
                    }
                    break;
                case Subject.TruckStop:
                    var stop = simulation.TruckStopAt(subjectTile);
                    if (stop == null) GUILayout.Label("That truck stop is gone.");
                    else
                    {
                        DrawOwner(stop.Owner);
                        DrawTruckStop(stop);
                    }
                    break;
                case Subject.Depot: DrawDepotInfo(); break;
                case Subject.Industry: DrawIndustryInfo(); break;
                case Subject.Headquarters: DrawHeadquartersInfo(); break;
            }
        }

        private void DrawOwner(int company)
        {
            if (company != localCompany && company >= 0 && company < simulation.Companies.Count)
            {
                GUILayout.Label($"Belongs to {simulation.Companies[company].Name}.");
            }
        }

        private void DrawVehicleInfo()
        {
            var vehicle = SubjectVehicle();
            if (vehicle == null)
            {
                GUILayout.Label("That vehicle is gone.");
                return;
            }
            // Another company's vehicle can be looked at, and no more.
            if (vehicle.Owner != localCompany)
            {
                DrawOwner(vehicle.Owner);
                GUILayout.Label(Describe(vehicle));
                if (Small("Show")) ShowVehicle(vehicle);
                return;
            }

            DrawVehicle(vehicle);
            if (vehicle is Train train)
            {
                DrawLoads(train);
                GUILayout.BeginHorizontal();
                if (Small(train.Started ? "Stop" : "Start")) Do(new StartStopTrainCommand(train.Id), r => Report(r, ""));
                if (train.State != TrainState.InDepot && Small("Go to depot")) Do(new SendToDepotCommand(train.Id), r => Report(r, "On its way."));
                GUILayout.EndHorizontal();
            }
            else if (vehicle is Craft craft)
            {
                if (craft.State != CraftState.InDepot && Small("Go to depot")) Do(new SendCraftToDepotCommand(craft.Id), r => Report(r, "On its way."));
            }
            else if (vehicle is RoadVehicle road && road.Parked && Small("Start")) Do(new StartVehicleCommand(road.Id), r => Report(r, ""));
        }

        private void DrawDepotInfo()
        {
            var kind = simulation.DepotKindAt(subjectTile);
            if (!kind.HasValue)
            {
                GUILayout.Label("That depot is gone.");
                return;
            }
            int owner = simulation.DepotOwner(subjectTile);
            if (owner != localCompany)
            {
                DrawOwner(owner);
                return;
            }

            // Buying is done with the tool for that kind of vehicle.
            var tile = subjectTile;
            GUILayout.BeginHorizontal();
            if (kind == DepotKind.Rail && Small("Buy a train here"))
            {
                BuyWith(Tool.Train);
                depot = tile;
            }
            if (kind == DepotKind.Ship && Small("Buy a ship here"))
            {
                BuyWith(Tool.Ship);
                depotTile = new Vector2Int(tile.X, tile.Y);
            }
            if (kind == DepotKind.Hangar && Small("Buy an aircraft here"))
            {
                BuyWith(Tool.Aircraft);
                depotTile = new Vector2Int(tile.X, tile.Y);
            }
            if (kind == DepotKind.Road)
            {
                if (Small("Buy a bus")) BuyWith(Tool.Bus);
                if (Small("Buy a truck")) BuyWith(Tool.Truck);
            }
            if (kind == DepotKind.Tram && Small("Buy a tram")) BuyWith(Tool.Tram);
            GUILayout.EndHorizontal();

            var inside = simulation.VehiclesInDepot(tile);
            if (inside.Count == 0) GUILayout.Label("No vehicles in here.");
            foreach (var vehicle in inside)
            {
                if (vehicle.Owner != localCompany) continue;
                DrawVehicle(vehicle);
                if (vehicle is Train train && Small(train.Started ? "Stop" : "Start")) Do(new StartStopTrainCommand(train.Id), r => Report(r, ""));
                if (vehicle is RoadVehicle road && road.Parked && Small("Start")) Do(new StartVehicleCommand(road.Id), r => Report(r, ""));
            }
        }

        private void BuyWith(Tool picked)
        {
            PickTool(picked);
            window = Window.None;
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
                GUILayout.Label($"{industry.Transported:P0} carried away last month");
            }
            GUILayout.Label($"{industry.Received} delivered here so far");
            if (industry.Wrecked) GUILayout.Label("Wrecked: it produces nothing for now.");
            if (Small("Show")) Look(industry.Tile);
        }

        private void DrawHeadquartersInfo()
        {
            if (simulation.Map[subjectTile] != TileType.Headquarters) GUILayout.Label("The headquarters has moved.");
            else if (subjectId == localCompany) DrawCompany();
            else
            {
                DrawOwner(subjectId);
                GUILayout.Label($"Company value: {simulation.CompanyValue(simulation.Companies[subjectId]):N0}");
            }
        }
    }
}
