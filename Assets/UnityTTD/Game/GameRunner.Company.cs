using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The windows for running a big company: vehicles, stations, towns, industries, subsidies and news.</summary>
    public partial class GameRunner
    {
        private enum Window { None, Vehicles, Stations, Towns, Industries, Subsidies, Graphs, News }
        private static readonly string[] WindowNames = { "Vehicles", "Stations", "Towns", "Industries", "Subsidies", "Graphs", "News", "Map" };

        private const float WindowWidth = 440f;
        private Window window;
        private Vector2 windowScroll;
        private VehicleKind listKind;
        /// <summary>The group whose vehicles are listed, or 0 for all.</summary>
        private int listGroup;
        private string groupName = "";
        /// <summary>What the next click on the map does, instead of the tool: found a town or build an industry.</summary>
        private Func<TileCoord, CommandResult> placing;

        private Rect WindowArea => new Rect(Screen.width - WindowWidth - 10f, 10f, WindowWidth,
            Mathf.Max(200f, Screen.height - 20f - (showMap ? MapPixels + 20f : 0f)));

        private bool OverWindows(Vector2 point) =>
            (window != Window.None && WindowArea.Contains(point)) || (showMap && MapArea.Contains(point));

        private void ResetWindows()
        {
            placing = null;
            listGroup = 0;
            windowScroll = Vector2.zero;
        }

        private void DrawWindowButtons()
        {
            for (int row = 0; row < WindowNames.Length; row += 4)
            {
                GUILayout.BeginHorizontal();
                for (int i = row; i < row + 4; i++)
                {
                    if (!GUILayout.Button(WindowNames[i])) continue;
                    if (i == WindowNames.Length - 1) showMap = !showMap;
                    else
                    {
                        var picked = (Window)(i + 1);
                        window = window == picked ? Window.None : picked;
                        windowScroll = Vector2.zero;
                    }
                }
                GUILayout.EndHorizontal();
            }
        }

        private void DrawWindows()
        {
            if (showMap) DrawMap();
            if (window == Window.None) return;

            GUILayout.BeginArea(WindowArea, GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label(window.ToString());
            if (GUILayout.Button("Close", GUILayout.Width(60f))) window = Window.None;
            GUILayout.EndHorizontal();
            windowScroll = GUILayout.BeginScrollView(windowScroll);
            switch (window)
            {
                case Window.Vehicles: DrawVehicles(); break;
                case Window.Stations: DrawStations(); break;
                case Window.Towns: DrawTowns(); break;
                case Window.Industries: DrawIndustries(); break;
                case Window.Subsidies: DrawSubsidies(); break;
                case Window.Graphs: DrawGraphs(); break;
                case Window.News: DrawNews(); break;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void Report(CommandResult result, string done) => message = result.Error ?? done;

        private void Look(TileCoord tile)
        {
            var camera = Camera.main;
            if (camera == null) return;
            camera.GetComponent<OrbitCamera>()?.Focus(new Vector3(tile.X + 0.5f, 0f, tile.Y + 0.5f));
        }

        private static bool Small(string text) => GUILayout.Button(text, GUILayout.ExpandWidth(false));

        private void DrawVehicles()
        {
            var kind = (VehicleKind)GUILayout.Toolbar((int)listKind, new[] { "Buses", "Trucks", "Trains" });
            if (kind != listKind)
            {
                listKind = kind;
                listGroup = 0;
            }
            DrawGroups();

            var listed = new List<IVehicle>();
            foreach (var vehicle in simulation.Vehicles)
            {
                if (vehicle.Kind == listKind && (listGroup == 0 || vehicle.GroupId == listGroup)) listed.Add(vehicle);
            }
            if (listed.Count == 0) GUILayout.Label("None yet.");

            if (listKind == VehicleKind.Train && listed.Count > 0)
            {
                GUILayout.BeginHorizontal();
                if (Small("Start all")) SetRunning(listed, true);
                if (Small("Stop all")) SetRunning(listed, false);
                if (Small("All to depot"))
                {
                    foreach (var vehicle in listed)
                    {
                        var train = (Train)vehicle;
                        if (train.State != TrainState.InDepot) simulation.SendToDepot(train);
                    }
                }
                GUILayout.EndHorizontal();
            }

            foreach (var vehicle in listed) DrawVehicle(vehicle);
            if (listKind == VehicleKind.Train) DrawReplacements();
            var autorenew = GUILayout.Toggle(simulation.Settings.autorenew, "Renew old vehicles when they visit a depot");
            if (autorenew != simulation.Settings.autorenew) simulation.SetRule(GameRule.Autorenew, autorenew ? 1 : 0);
        }

        private void SetRunning(List<IVehicle> listed, bool running)
        {
            foreach (var vehicle in listed)
            {
                var train = (Train)vehicle;
                if (train.Started != running) simulation.StartStopTrain(train);
            }
        }

        private void DrawGroups()
        {
            GUILayout.BeginHorizontal();
            if (Small(listGroup == 0 ? "[All]" : "All")) listGroup = 0;
            foreach (var group in simulation.Groups)
            {
                if (group.Kind != listKind) continue;
                if (!Small(listGroup == group.Id ? $"[{group.Name}]" : group.Name)) continue;
                listGroup = group.Id;
                groupName = group.Name;
            }
            if (Small("+ Group")) simulation.CreateGroup(listKind);
            GUILayout.EndHorizontal();

            if (listGroup == 0 || simulation.Group(listGroup) == null) return;
            GUILayout.BeginHorizontal();
            groupName = GUILayout.TextField(groupName, 30);
            if (Small("Rename")) Report(simulation.RenameGroup(listGroup, groupName), "Renamed.");
            if (Small("Delete group"))
            {
                simulation.DeleteGroup(listGroup);
                listGroup = 0;
            }
            GUILayout.EndHorizontal();
        }

        private string Describe(IVehicle vehicle)
        {
            if (vehicle is Bus bus) return bus.BrokenDown ? "broken down" : $"{bus.Passengers} aboard, {bus.From.Town.Name} to {bus.To.Town.Name}";
            if (vehicle is Truck truck)
            {
                var cargo = simulation.Cargo.Content.Cargo(truck.CargoId).name.ToLowerInvariant();
                return truck.BrokenDown ? "broken down" : $"{truck.Load} {cargo}{(truck.RefitTo != null ? ", refitting" : "")}";
            }
            var train = (Train)vehicle;
            return $"{train.Engine.name}, {train.State}";
        }

        private void DrawVehicle(IVehicle vehicle)
        {
            GUILayout.BeginVertical(GUI.skin.box);
            var group = simulation.Group(vehicle.GroupId);
            GUILayout.Label($"{vehicle.Kind} {vehicle.Number}{(group != null ? $" ({group.Name})" : "")}: {Describe(vehicle)}");
            GUILayout.Label($"Profit this year {vehicle.ProfitThisYear:N0}, last year {vehicle.ProfitLastYear:N0}");
            GUILayout.BeginHorizontal();
            if (Small("Show")) ShowVehicle(vehicle);
            if (Small("Clone")) Report(simulation.CloneVehicle(vehicle), "Cloned.");
            if (Small("Sell")) Report(simulation.SellVehicle(vehicle), "Sold, or on its way to be.");
            if (Small("Move to next group")) simulation.SetGroup(vehicle, NextGroup(vehicle));
            if (vehicle is Truck truck)
            {
                foreach (var cargo in simulation.RefitOptions(truck))
                {
                    var name = simulation.Cargo.Content.Cargo(cargo).name.ToLowerInvariant();
                    if (Small($"Refit to {name}")) Report(simulation.RefitTruck(truck, cargo), "It will change at the depot.");
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private int NextGroup(IVehicle vehicle)
        {
            bool passed = vehicle.GroupId == 0;
            foreach (var group in simulation.Groups)
            {
                if (group.Kind != vehicle.Kind) continue;
                if (passed) return group.Id;
                passed = group.Id == vehicle.GroupId;
            }
            return 0;
        }

        private void ShowVehicle(IVehicle vehicle)
        {
            if (vehicle is RoadVehicle road)
            {
                road.GetSegment(out var from, out _, out _);
                Look(from);
            }
            else
            {
                var train = (Train)vehicle;
                Look(train.GetCar(0, out var leg, out _) ? leg.Tile : train.Depot);
            }
        }

        /// <summary>One line for each engine in use: clicking cycles through what to replace it with.</summary>
        private void DrawReplacements()
        {
            var used = new List<string>();
            foreach (var train in simulation.Trains)
            {
                if ((listGroup == 0 || train.GroupId == listGroup) && !used.Contains(train.Engine.name)) used.Add(train.Engine.name);
            }
            foreach (var rule in simulation.ReplaceRules)
            {
                if (rule.GroupId == listGroup && !used.Contains(rule.From)) used.Add(rule.From);
            }
            if (used.Count == 0) return;

            GUILayout.Label(listGroup == 0 ? "Replace engines (all trains)" : "Replace engines (this group)");
            foreach (var from in used)
            {
                string to = from;
                foreach (var rule in simulation.ReplaceRules)
                {
                    if (rule.From == from && rule.GroupId == listGroup) to = rule.To;
                }
                GUILayout.Label(from);
                if (!GUILayout.Button(to == from ? "  keep" : $"  with {to}")) continue;

                var engines = simulation.Settings.engines;
                int at = Array.FindIndex(engines, e => e.name == to);
                for (int i = 1; i <= engines.Length; i++)
                {
                    var next = engines[(at + i) % engines.Length];
                    if (!simulation.CanBuy(next)) continue;
                    Report(simulation.SetReplacement(from, next.name, listGroup), next.name == from ? "No replacement." : "Trains change at a depot.");
                    break;
                }
            }
        }

        private void DrawStations()
        {
            var counts = new Dictionary<Town, int>();
            foreach (var station in simulation.Stations)
            {
                counts.TryGetValue(station.Town, out var number);
                counts[station.Town] = ++number;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{station.Town.Name} {(station is RailStation ? "station" : "bus stop")} {number}: {station.Waiting} waiting, " +
                    (station.Served ? $"rating {station.Rating * 100 / StationRating.Maximum}%" : "not visited"));
                if (Small("Show")) Look(station.Tile);
                GUILayout.EndHorizontal();
            }

            int stop = 0;
            foreach (var truckStop in simulation.TruckStops)
            {
                var text = $"Truck stop {++stop}:";
                foreach (var cargoId in truckStop.Cargo.ServedCargo)
                {
                    var name = simulation.Cargo.Content.Cargo(cargoId).name.ToLowerInvariant();
                    text += $" {truckStop.Cargo.Waiting(cargoId)} {name} ({truckStop.Cargo.Rating(cargoId) * 100 / StationRating.Maximum}%)";
                }
                GUILayout.BeginHorizontal();
                GUILayout.Label(text);
                if (Small("Show")) Look(truckStop.Tile);
                GUILayout.EndHorizontal();
            }
        }

        private static readonly string[] ActionNames =
            { "Small advertising", "Medium advertising", "Large advertising", "Statue", "Fund new buildings", "Bribe the council" };

        private void DrawTowns()
        {
            foreach (var town in simulation.Towns)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{town.Name}: {town.Houses} houses. Council: {town.RatingName}{(town.HasStatue ? ". Has your statue" : "")}");
                if (Small("Show")) Look(town.Centre);
                GUILayout.EndHorizontal();
                for (int i = 0; i < ActionNames.Length; i++)
                {
                    var action = (TownAction)i;
                    GUI.enabled = simulation.Offers(town, action).Ok && simulation.Company.Money >= Simulation.CostOf(action);
                    if (GUILayout.Button($"{ActionNames[i]}: {Simulation.CostOf(action):N0}"))
                    {
                        Report(simulation.DoTownAction(town, action), "Done.");
                    }
                    GUI.enabled = true;
                }
                if (town.UnwantedMonths > 0) GUILayout.Label($"They will not deal with you for {town.UnwantedMonths} months.");
                GUILayout.EndVertical();
            }

            if (!simulation.Settings.foundingTowns) return;
            GUILayout.Label("Found a town, then click its centre:");
            for (int size = 0; size < 2; size++)
            {
                bool large = size == 1;
                GUI.enabled = simulation.Company.Money >= simulation.FoundTownCost(large);
                if (GUILayout.Button($"{(large ? "Large" : "Small")} town: {simulation.FoundTownCost(large):N0}"))
                {
                    placing = tile => simulation.FoundTown(tile, large);
                    message = "Click where the new town should be. Choose a tool to cancel.";
                }
                GUI.enabled = true;
            }
        }

        private void DrawIndustries()
        {
            foreach (var industry in simulation.Cargo.Industries)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(industry.Rate > 0 ? $"{industry.Type.name}: makes {industry.Rate}, {industry.Transported:P0} carried" : industry.Type.name);
                if (Small("Show")) Look(industry.Tile);
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(8f);
            GUILayout.Label("Pay for a new one:");
            foreach (var type in simulation.Cargo.Content.industries)
            {
                bool prospected = Simulation.IsProspected(type);
                GUI.enabled = simulation.Company.Money >= Simulation.FundingCost(type);
                if (GUILayout.Button($"{(prospected ? "Prospect for" : "Build")} {type.name.ToLowerInvariant()}: {Simulation.FundingCost(type):N0}"))
                {
                    if (prospected) Report(simulation.FundIndustry(type), "Found one.");
                    else
                    {
                        var picked = type;
                        placing = tile => simulation.FundIndustry(picked, tile);
                        message = "Click where its corner should be. Choose a tool to cancel.";
                    }
                }
                GUI.enabled = true;
            }
        }

        private void DrawSubsidies()
        {
            if (simulation.Settings.subsidyYears == 0) GUILayout.Label("Subsidies are turned off.");
            else if (simulation.Subsidies.Count == 0) GUILayout.Label("No subsidies on offer. They turn up from time to time.");
            foreach (var subsidy in simulation.Subsidies)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label(subsidy.Awarded ? $"Yours: {simulation.SubsidyText(subsidy)}" : $"Offered: {simulation.SubsidyText(subsidy)}");
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{subsidy.MonthsLeft} months left, pays {simulation.SubsidyMultiplier}x");
                if (Small("From")) Look(simulation.PlaceTile(subsidy.From));
                if (Small("To")) Look(simulation.PlaceTile(subsidy.To));
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }
        }

        private void DrawNews()
        {
            for (int i = simulation.News.Count - 1; i >= 0; i--)
            {
                var item = simulation.News[i];
                if (!playerOptions.Shows(item.Kind)) continue;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{item.Date:d MMM yyyy}: {item.Text}");
                if (item.Tile.HasValue && Small("Show")) Look(item.Tile.Value);
                GUILayout.EndHorizontal();
            }
        }

        private string LatestNews()
        {
            for (int i = simulation.News.Count - 1; i >= 0; i--)
            {
                if (playerOptions.Shows(simulation.News[i].Kind)) return simulation.News[i].Text;
            }
            return null;
        }

        /// <summary>Choosing a tool cancels a town or industry waiting to be placed.</summary>
        private bool Place(TileCoord tile)
        {
            if (placing == null) return false;
            var result = placing(tile);
            message = result.Error ?? "Done.";
            PlayResult(result, SoundId.Build);
            if (result.Ok) placing = null;
            return true;
        }
    }
}
