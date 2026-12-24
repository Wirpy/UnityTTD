using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The windows for running a big company: vehicles, stations, towns, industries, subsidies and news.</summary>
    public partial class GameRunner
    {
        private enum Window { None, Vehicles, Stations, Towns, Industries, Subsidies, Graphs, News, Orders }
        private static readonly string[] WindowNames = { "Vehicles", "Stations", "Towns", "Industries", "Subsidies", "Graphs", "News", "Map" };

        private const float WindowWidth = 440f;
        private Window window;
        private Vector2 windowScroll;
        private VehicleKind listKind;
        /// <summary>The group whose vehicles are listed, or 0 for all.</summary>
        private int listGroup;
        private string groupName = "";
        /// <summary>What the next click on the map does, instead of the tool: found a town or build an industry.</summary>
        private Func<TileCoord, Command> placing;

        private Rect WindowArea => new Rect(Screen.width - WindowWidth - 10f, 10f, WindowWidth,
            Mathf.Max(200f, Screen.height - 20f - (showMap ? MapPixels + 20f : 0f)));

        private bool OverWindows(Vector2 point) =>
            (window != Window.None && WindowArea.Contains(point)) || (showMap && MapArea.Contains(point));

        private void ResetWindows()
        {
            placing = null;
            orderVehicle = 0;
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
            // Adding orders ends when their window is left.
            if (window != Window.Orders && placing != null && placing(default) is AddOrderCommand) placing = null;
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
                case Window.Orders: DrawOrdersWindow(); break;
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
            var kind = (VehicleKind)GUILayout.Toolbar((int)listKind, new[] { "Buses", "Trucks", "Trains", "Trams", "Ships", "Aircraft" });
            if (kind != listKind)
            {
                listKind = kind;
                listGroup = 0;
            }
            DrawGroups();

            var listed = new List<IVehicle>();
            foreach (var vehicle in simulation.Vehicles)
            {
                if (vehicle.Owner == localCompany && vehicle.Kind == listKind && (listGroup == 0 || vehicle.GroupId == listGroup)) listed.Add(vehicle);
            }
            if (listed.Count == 0) GUILayout.Label("None yet.");

            bool craftListed = listKind == VehicleKind.Ship || listKind == VehicleKind.Aircraft;
            if ((listKind == VehicleKind.Train || craftListed) && listed.Count > 0)
            {
                GUILayout.BeginHorizontal();
                if (Small("Start all")) SetRunning(listed, true);
                if (Small("Stop all")) SetRunning(listed, false);
                if (Small("All to depot"))
                {
                    foreach (var vehicle in listed)
                    {
                        if (vehicle is Train train && train.State != TrainState.InDepot) Do(new SendToDepotCommand(train.Id), r => Report(r, "On their way."));
                        if (vehicle is Craft craft && craft.State != CraftState.InDepot) Do(new SendCraftToDepotCommand(craft.Id), r => Report(r, "On their way."));
                    }
                }
                GUILayout.EndHorizontal();
            }

            foreach (var vehicle in listed) DrawVehicle(vehicle);
            if (listKind != VehicleKind.Tram) DrawReplacements();
            var autorenew = GUILayout.Toggle(MyCompany.Autorenew, "Renew old vehicles when they visit a depot");
            if (autorenew != MyCompany.Autorenew) Do(new SetRuleCommand(GameRule.Autorenew, autorenew ? 1 : 0));
        }

        private void SetRunning(List<IVehicle> listed, bool running)
        {
            foreach (var vehicle in listed)
            {
                if (vehicle is Train train && train.Started != running) Do(new StartStopTrainCommand(train.Id), r => Report(r, running ? "Started." : "Stopped."));
                if (vehicle is Craft craft && craft.Started != running) Do(new StartStopCraftCommand(craft.Id), r => Report(r, running ? "Started." : "Stopped."));
            }
        }

        private void DrawGroups()
        {
            GUILayout.BeginHorizontal();
            if (Small(listGroup == 0 ? "[All]" : "All")) listGroup = 0;
            foreach (var group in simulation.Groups)
            {
                if (group.Kind != listKind || group.Owner != localCompany) continue;
                if (!Small(listGroup == group.Id ? $"[{group.Name}]" : group.Name)) continue;
                listGroup = group.Id;
                groupName = group.Name;
            }
            if (Small("+ Group")) Do(new CreateGroupCommand(listKind), r => Report(r, "Group made."));
            GUILayout.EndHorizontal();

            if (listGroup == 0 || simulation.Group(listGroup) == null) return;
            GUILayout.BeginHorizontal();
            groupName = GUILayout.TextField(groupName, 30);
            if (Small("Rename")) Do(new RenameGroupCommand(listGroup, groupName), r => Report(r, "Renamed."));
            if (Small("Delete group"))
            {
                Do(new DeleteGroupCommand(listGroup), r => Report(r, "Group deleted."));
                listGroup = 0;
            }
            GUILayout.EndHorizontal();
        }

        private string Describe(IVehicle vehicle)
        {
            if (vehicle is Bus bus)
            {
                var model = vehicle is Tram ? "" : $"{bus.Type.name}, ";
                return model + (bus.BrokenDown ? "broken down" : $"{bus.Passengers} aboard, {Route(bus)}") + Told(bus);
            }
            if (vehicle is Truck truck)
            {
                var cargo = simulation.Cargo.Content.Cargo(truck.CargoId).name.ToLowerInvariant();
                return $"{truck.Type.name}, " + (truck.BrokenDown ? "broken down" : $"{truck.Load} {cargo}{(truck.RefitTo != null ? ", refitting" : "")}") + Told(truck);
            }
            if (vehicle is Craft craft)
            {
                var carried = craft.CargoId == null ? "people" : simulation.Cargo.Content.Cargo(craft.CargoId).name.ToLowerInvariant();
                var mail = craft.MailCapacity > 0 ? $", {craft.MailLoad} of {craft.MailCapacity} mail" : "";
                return $"{craft.Type.name}, {Doing(craft)}, {craft.Load} {carried}{mail}";
            }
            var train = (Train)vehicle;
            return $"{train.Engine.name}, {train.State}";
        }

        private static string Told(RoadVehicle road) => road.Halted ? ", stopped"
            : road.Parked ? ", stopped in a depot" : road.StoppingAtDepot ? ", going to a depot" : "";

        private static string Titled(IVehicle vehicle) => vehicle.Name ?? $"{vehicle.Kind} {vehicle.Number}";

        /// <summary>The vehicle whose name is being typed, and the text so far.</summary>
        private IVehicle renaming;
        private string newName = "";

        /// <summary>The buttons of a bus, truck or tram.</summary>
        private void DrawRoadButtons(RoadVehicle road)
        {
            if (Small(road.Halted || road.Parked ? "Start" : "Stop")) Do(new StartStopRoadVehicleCommand(road), r => Report(r, ""));
            if (Small("Turn round")) Do(new TurnRoadVehicleCommand(road), r => Report(r, ""));
            if (Small(road.StoppingAtDepot ? "Carry on" : "Go to depot")) Do(new SendRoadVehicleToDepotCommand(road), r => Report(r, ""));
        }

        /// <summary>A vehicle's name and how often it is serviced.</summary>
        private void DrawNameAndService(IVehicle vehicle)
        {
            GUILayout.BeginHorizontal();
            if (renaming == vehicle)
            {
                newName = GUILayout.TextField(newName, Simulation.MaxVehicleName, GUILayout.Width(150f));
                if (Small("Save name"))
                {
                    Do(new RenameVehicleCommand(vehicle, newName), r => Report(r, "Renamed."));
                    renaming = null;
                }
            }
            else if (Small("Name"))
            {
                renaming = vehicle;
                newName = vehicle.Name ?? "";
            }
            int own = vehicle.ServiceIntervalDays;
            int days = own > 0 ? own : simulation.Settings.serviceIntervalDays;
            GUILayout.Label($"Service every {days} days{(own > 0 ? "" : " (as the game)")}", GUILayout.ExpandWidth(false));
            int step = 0;
            if (Small("-")) step = -30;
            if (Small("+")) step = 30;
            if (step != 0)
            {
                int next = Mathf.Clamp((days > 0 ? days : 90) + step, Simulation.ShortestServiceInterval, Simulation.LongestServiceInterval);
                Do(new SetServiceIntervalCommand(vehicle, next), r => Report(r, ""));
            }
            if (own > 0 && Small("As the game")) Do(new SetServiceIntervalCommand(vehicle, 0), r => Report(r, ""));
            GUILayout.EndHorizontal();
        }

        /// <summary>A new model on offer to this company, with the button that takes it.</summary>
        private void DrawOffer()
        {
            var offer = simulation.OfferFor(localCompany);
            if (offer == null) return;
            GUILayout.Label($"Offered to you first, for {offer.DaysLeft} more days: {offer.Model}");
            if (GUILayout.Button("Take the offer")) Do(new AcceptOfferCommand(offer.Model), r => message = r.Error ?? $"You can buy the {offer.Model}.");
        }

        private static string Doing(Craft craft) => craft is Aircraft plane && plane.Crashed ? "crashed"
            : craft.State == CraftState.InDepot ? "in depot"
            : craft.BrokenDown ? "broken down"
            : craft.State == CraftState.Lost ? "lost" : craft.State == CraftState.AtStation ? "loading" : "on the way";

        private void DrawVehicle(IVehicle vehicle)
        {
            GUILayout.BeginVertical(GUI.skin.box);
            var group = simulation.Group(vehicle.GroupId);
            GUILayout.Label($"{Titled(vehicle)}{(group != null ? $" ({group.Name})" : "")}: {Describe(vehicle)}");
            GUILayout.Label($"Profit this year {vehicle.ProfitThisYear:N0}, last year {vehicle.ProfitLastYear:N0}");
            GUILayout.BeginHorizontal();
            if (Small("Show")) ShowVehicle(vehicle);
            if (Small("Orders")) OpenOrders(vehicle);
            if (Small("Clone")) Do(new CloneVehicleCommand(vehicle), r => Report(r, "Cloned."));
            if (Small("Clone sharing orders")) Do(new CloneVehicleCommand(vehicle, true), r => Report(r, "Cloned."));
            if (Small("Sell")) Do(new SellVehicleCommand(vehicle), r => Report(r, "Sold, or on its way to be."));
            if (vehicle is Craft one && Small(one.Started ? "Stop" : "Start")) Do(new StartStopCraftCommand(one.Id), r => Report(r, ""));
            if (Small("Move to next group")) Do(new SetGroupCommand(vehicle, NextGroup(vehicle)), r => Report(r, "Moved."));
            if (vehicle is Truck truck)
            {
                int shown = 0;
                foreach (var cargo in simulation.RefitOptions(truck))
                {
                    // Three to a row.
                    if (shown++ % 3 == 0)
                    {
                        GUILayout.EndHorizontal();
                        GUILayout.BeginHorizontal();
                    }
                    var name = simulation.Cargo.Content.Cargo(cargo).name.ToLowerInvariant();
                    if (Small($"Refit to {name}")) Do(new RefitTruckCommand(truck, cargo), r => Report(r, "It will change at the depot."));
                }
            }
            GUILayout.EndHorizontal();
            if (vehicle is RoadVehicle road)
            {
                GUILayout.BeginHorizontal();
                DrawRoadButtons(road);
                GUILayout.EndHorizontal();
            }
            DrawNameAndService(vehicle);
            GUILayout.EndVertical();
        }

        private int NextGroup(IVehicle vehicle)
        {
            bool passed = vehicle.GroupId == 0;
            foreach (var group in simulation.Groups)
            {
                if (group.Kind != vehicle.Kind || group.Owner != vehicle.Owner) continue;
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
            else if (vehicle is Ship ship) Look(ship.Tile);
            else if (vehicle is Aircraft plane) Look(new TileCoord((int)plane.X, (int)plane.Y));
            else
            {
                var train = (Train)vehicle;
                Look(train.GetCar(0, out var leg, out _) ? leg.Tile : train.Depot);
            }
        }

        /// <summary>One line for each engine or type in use: clicking cycles through what to replace it with.</summary>
        private void DrawReplacements()
        {
            var used = new List<string>();
            foreach (var vehicle in simulation.Vehicles)
            {
                if (vehicle.Kind != listKind || vehicle.Owner != localCompany || (listGroup != 0 && vehicle.GroupId != listGroup)) continue;
                if (vehicle is Train train)
                {
                    foreach (var engine in train.Engines)
                    {
                        if (!used.Contains(engine.name)) used.Add(engine.name);
                    }
                    continue;
                }
                var name = vehicle is Truck truck ? truck.Type.name : vehicle is Bus bus ? bus.Type.name : ((Craft)vehicle).Type.name;
                if (!used.Contains(name)) used.Add(name);
            }

            // What this kind can be replaced with, and which of those can be bought now.
            var names = new List<string>();
            var buyable = new List<bool>();
            if (listKind == VehicleKind.Train)
            {
                foreach (var engine in simulation.Settings.engines)
                {
                    names.Add(engine.name);
                    buyable.Add(simulation.CanBuy(engine, localCompany));
                }
            }
            else if (listKind == VehicleKind.Bus || listKind == VehicleKind.Truck)
            {
                foreach (var type in simulation.Settings.roadVehicles)
                {
                    if (type.IsBus != (listKind == VehicleKind.Bus)) continue;
                    names.Add(type.name);
                    buyable.Add(simulation.CanBuy(type, localCompany));
                }
            }
            else
            {
                foreach (var type in listKind == VehicleKind.Ship ? simulation.Settings.ships : simulation.Settings.planes)
                {
                    names.Add(type.name);
                    buyable.Add(simulation.CanBuy(type, localCompany));
                }
            }

            foreach (var rule in simulation.ReplaceRules)
            {
                if (rule.Owner == localCompany && rule.GroupId == listGroup && names.Contains(rule.From) && !used.Contains(rule.From)) used.Add(rule.From);
            }
            if (used.Count == 0) return;

            GUILayout.Label(listGroup == 0 ? "Replace (all of this kind)" : "Replace (this group)");
            foreach (var from in used)
            {
                string to = from;
                foreach (var rule in simulation.ReplaceRules)
                {
                    if (rule.Owner == localCompany && rule.From == from && rule.GroupId == listGroup) to = rule.To;
                }
                GUILayout.Label(from);
                if (!GUILayout.Button(to == from ? "  keep" : $"  with {to}")) continue;

                int at = names.IndexOf(to);
                for (int i = 1; i <= names.Count; i++)
                {
                    int next = (at + i) % names.Count;
                    // A truck is only replaced by one for the same cargo.
                    var old = simulation.RoadType(from);
                    if (old != null && next != names.IndexOf(from) && simulation.RoadType(names[next]).cargo != old.cargo) continue;
                    if (!buyable[next] && names[next] != from) continue;
                    Do(new SetReplacementCommand(from, names[next], listGroup), r => Report(r, names[next] == from ? "No replacement." : "They change at a depot."));
                    break;
                }
            }
        }

        private void DrawStations()
        {
            foreach (var station in simulation.Stations)
            {
                if (station.Owner != localCompany) continue;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{simulation.StationName(station)}: {station.Waiting} waiting, " +
                    (station.Served ? $"rating {station.Rating * 100 / StationRating.Maximum}%" : "not visited"));
                if (Small("Show")) Look(station.Tile);
                GUILayout.EndHorizontal();
                DrawBoundFor("People", simulation.PassengersBoundFor(station));
                var cargo = station is RailStation rail ? rail.Cargo : (station as HubStation)?.Cargo;
                if (cargo == null) continue;
                foreach (var cargoId in cargo.ServedCargo)
                {
                    var name = simulation.Cargo.Content.Cargo(cargoId).name;
                    GUILayout.Label($"  {cargo.Waiting(cargoId)} {name.ToLowerInvariant()} ({cargo.Rating(cargoId) * 100 / StationRating.Maximum}%)");
                    DrawBoundFor(name, simulation.CargoBoundFor(cargo, cargoId));
                }
            }

            foreach (var truckStop in simulation.TruckStops)
            {
                if (truckStop.Owner != localCompany) continue;
                var text = simulation.TruckStopName(truckStop) + ":";
                foreach (var cargoId in truckStop.Cargo.ServedCargo)
                {
                    var name = simulation.Cargo.Content.Cargo(cargoId).name.ToLowerInvariant();
                    text += $" {truckStop.Cargo.Waiting(cargoId)} {name} ({truckStop.Cargo.Rating(cargoId) * 100 / StationRating.Maximum}%)";
                }
                GUILayout.BeginHorizontal();
                GUILayout.Label(text);
                if (Small("Show")) Look(truckStop.Tile);
                GUILayout.EndHorizontal();
                foreach (var cargoId in truckStop.Cargo.ServedCargo)
                {
                    DrawBoundFor(simulation.Cargo.Content.Cargo(cargoId).name, simulation.CargoBoundFor(truckStop.Cargo, cargoId));
                }
            }
        }

        /// <summary>One line naming the few places most of those waiting are going.</summary>
        private static void DrawBoundFor(string what, List<BoundFor> bound)
        {
            const int most = 4;
            if (bound.Count == 0) return;
            var parts = new List<string>();
            for (int i = 0; i < bound.Count && i < most; i++) parts.Add($"{bound[i].Units} to {bound[i].Place}");
            if (bound.Count > most) parts.Add($"and {bound.Count - most} more places");
            GUILayout.Label($"    {what} going: {string.Join(", ", parts)}");
        }

        private static readonly string[] ActionNames =
            { "Small advertising", "Medium advertising", "Large advertising", "Statue", "Fund new buildings", "Bribe the council", "Road reconstruction", "Exclusive transport rights" };

        /// <summary>The order OpenTTD lists them in, cheapest first.</summary>
        private static readonly TownAction[] ActionOrder =
        {
            TownAction.SmallAdvert, TownAction.MediumAdvert, TownAction.LargeAdvert, TownAction.RoadReconstruction,
            TownAction.Statue, TownAction.NewBuildings, TownAction.ExclusiveRights, TownAction.Bribe,
        };

        private void DrawTowns()
        {
            for (int t = 0; t < simulation.Towns.Count; t++)
            {
                var town = simulation.Towns[t];
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{town.Name}: {town.Houses} houses. Council: {Town.NameOfRating(town.RatingOf(localCompany))}{(town.HasStatue(localCompany) ? ". Has your statue" : "")}");
                if (Small("Show")) Look(town.Centre);
                GUILayout.EndHorizontal();
                if (town.ExclusiveMonths > 0) GUILayout.Label($"{simulation.Companies[town.ExclusiveCompany].Name} has exclusive transport rights for {town.ExclusiveMonths} more months.");
                if (town.RoadWorkMonths > 0) GUILayout.Label($"Road works for {town.RoadWorkMonths} more months.");
                foreach (var action in ActionOrder)
                {
                    GUI.enabled = simulation.Offers(town, action, localCompany).Ok && MyCompany.Money >= Simulation.CostOf(action);
                    if (GUILayout.Button($"{ActionNames[(int)action]}: {Simulation.CostOf(action):N0}"))
                    {
                        Do(new TownActionCommand(t, action), r => Report(r, "Done."));
                    }
                    GUI.enabled = true;
                }
                if (town.UnwantedMonths(localCompany) > 0) GUILayout.Label($"They will not deal with you for {town.UnwantedMonths(localCompany)} months.");
                GUILayout.EndVertical();
            }

            if (!simulation.Settings.foundingTowns) return;
            GUILayout.Label("Found a town, then click its centre:");
            for (int size = 0; size < 2; size++)
            {
                bool large = size == 1;
                GUI.enabled = MyCompany.Money >= simulation.FoundTownCost(large);
                if (GUILayout.Button($"{(large ? "Large" : "Small")} town: {simulation.FoundTownCost(large):N0}"))
                {
                    placing = tile => new FoundTownCommand(tile, large);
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
                GUI.enabled = MyCompany.Money >= Simulation.FundingCost(type);
                if (GUILayout.Button($"{(prospected ? "Prospect for" : "Build")} {type.name.ToLowerInvariant()}: {Simulation.FundingCost(type):N0}"))
                {
                    if (prospected) Do(new FundIndustryCommand(type.id), r => Report(r, "Found one."));
                    else
                    {
                        var picked = type;
                        placing = tile => new FundIndustryCommand(picked.id, tile);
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
                GUILayout.Label(!subsidy.Awarded ? $"Offered: {simulation.SubsidyText(subsidy)}"
                    : $"{(subsidy.Winner == localCompany ? "Yours" : simulation.Companies[subsidy.Winner].Name)}: {simulation.SubsidyText(subsidy)}");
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
                if (!Shows(item)) continue;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{item.Date:d MMM yyyy}: {item.Text}");
                if (item.Tile.HasValue && Small("Show")) Look(item.Tile.Value);
                GUILayout.EndHorizontal();
            }
        }

        private bool Shows(NewsItem item) =>
            (item.Company == Simulation.Nobody || item.Company == localCompany) && playerOptions.Shows(item.Kind);

        private string LatestNews()
        {
            for (int i = simulation.News.Count - 1; i >= 0; i--)
            {
                if (Shows(simulation.News[i])) return simulation.News[i].Text;
            }
            return null;
        }

        /// <summary>Choosing a tool cancels a town or industry waiting to be placed.</summary>
        private bool Place(TileCoord tile)
        {
            if (placing == null) return false;
            var command = placing(tile);
            Do(command, result =>
            {
                message = result.Error ?? "Done.";
                PlayResult(result, SoundId.Build);
                // Orders are added one after another, until the player is done.
                if (result.Ok && !(command is AddOrderCommand)) placing = null;
            });
            return true;
        }
    }
}
