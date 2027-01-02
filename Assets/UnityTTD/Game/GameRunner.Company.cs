using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The windows for running a big company: vehicles, stations, towns, industries, subsidies and news.</summary>
    public partial class GameRunner
    {
        private enum Window { None, Vehicles, Stations, Towns, Industries, Subsidies, Graphs, News, Orders, Info, Chain, Keys, Finances, Companies, Goals, Map, Editor, Build, Options, Vehicle, Details, Refit, Replace, Depot, Buy, Music, CargoHistory, SeeThrough, Signs, ExtraView, Performance, Company, Infrastructure, League, Rating, Authority }

        private VehicleKind listKind { get => current.ListKind; set => current.ListKind = value; }
        /// <summary>The group whose vehicles are listed, or 0 for all.</summary>
        private int listGroup { get => current.ListGroup; set => current.ListGroup = value; }
        private string groupName = "";
        /// <summary>What the next click on the map does, instead of the tool: found a town or build an industry.</summary>
        private Func<TileCoord, Command> placing;

        private void Report(CommandResult result, string done) => message = result.Error ?? T(done);

        private void Look(TileCoord tile)
        {
            var camera = Camera.main;
            if (camera == null) return;
            var point = new Vector3(tile.X + 0.5f, 0f, tile.Y + 0.5f);
            // With Ctrl, in a view of its own.
            if (Event.current != null && (Event.current.control || Event.current.command)) OpenExtraView(point);
            else camera.GetComponent<OrbitCamera>()?.Focus(point);
        }

        private static bool Small(string text) => GUILayout.Button(T(text), GUILayout.ExpandWidth(false));

        private string Describe(IVehicle vehicle)
        {
            if (vehicle is Bus bus)
            {
                var model = vehicle is Tram ? "" : $"{ModelName(bus.Type.name)}, ";
                return model + (bus.BrokenDown ? "broken down" : $"{bus.Passengers} {T("aboard")}, {Route(bus)}") + Told(bus);
            }
            if (vehicle is Truck truck)
            {
                var cargo = CargoWord(truck.CargoId);
                return $"{ModelName(truck.Type.name)}, " + (truck.BrokenDown ? "broken down" : $"{truck.Load} {cargo}{(truck.RefitTo != null ? ", refitting" : "")}") + Told(truck);
            }
            if (vehicle is Craft craft)
            {
                var carried = craft.CargoId == null ? T("Passengers").ToLowerInvariant() : CargoWord(craft.CargoId);
                var mail = craft.MailCapacity > 0 ? $", {craft.MailLoad} of {craft.MailCapacity} mail" : "";
                return $"{ModelName(craft.Type.name)}, {Doing(craft)}, {craft.Load} {carried}{mail}";
            }
            var train = (Train)vehicle;
            return $"{ModelName(train.Engine.name)}, {train.State}";
        }

        private static string Told(RoadVehicle road) => road.Halted ? ", stopped"
            : road.Parked ? ", stopped in a depot" : road.StoppingAtDepot ? ", going to a depot" : "";

        private static string Titled(IVehicle vehicle) => vehicle.Name ?? $"{T(vehicle.Kind.ToString())} {vehicle.Number}";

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
                bool enter = EnterIn("vehicle name");
                newName = TextBox("vehicle name", newName, Simulation.MaxVehicleName, GUILayout.Width(150f));
                if (Small("Save name") | enter)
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
            GUILayout.EndHorizontal();

            bool own = vehicle.ServiceIntervalDays > 0;
            var (every, percent) = simulation.ServiceIntervalOf(vehicle);
            var interval = every <= 0 ? T("Never") : percent ? $"{every}%" : simulation.Duration(every).Replace("days", T("days"));
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{T("Servicing interval")}: {interval}{(own ? "" : $" ({T("as the game")})")}", GUILayout.ExpandWidth(false));
            int step = 0;
            // As in OpenTTD, ten at a time, or five with Ctrl.
            int by = Event.current.control || Event.current.command ? 5 : 10;
            if (every > 0 && Small("-")) step = -by;
            if (every > 0 && Small("+")) step = by;
            if (step != 0)
            {
                int next = percent ? Mathf.Clamp(every + step, Simulation.LeastServicePercent, Simulation.MostServicePercent)
                    : Mathf.Clamp(every + step, Simulation.ShortestServiceInterval, Simulation.LongestServiceInterval);
                Do(new SetServiceIntervalCommand(vehicle, next, percent), r => Report(r, ""));
            }
            GUILayout.EndHorizontal();

            // OpenTTD's three choices: as the game says, or this vehicle's own in days or percent.
            GUILayout.BeginHorizontal();
            if (own && Small("As the game")) Do(new SetServiceIntervalCommand(vehicle, 0), r => Report(r, ""));
            if ((!own || percent) && Small("In days"))
            {
                int days = percent || every <= 0 ? simulation.Settings.serviceIntervalDays : every;
                if (percent || days <= 0) days = new GameSettings().serviceIntervalDays;
                days = Mathf.Clamp(days, Simulation.ShortestServiceInterval, Simulation.LongestServiceInterval);
                Do(new SetServiceIntervalCommand(vehicle, days), r => Report(r, ""));
            }
            if ((!own || !percent) && Small("In percent"))
            {
                int share = percent && every > 0 ? every : Simulation.UsualServicePercent;
                Do(new SetServiceIntervalCommand(vehicle, share, true), r => Report(r, ""));
            }
            GUILayout.EndHorizontal();
            Figure("Last service", $"{simulation.LastServiceOf(vehicle):d MMM yyyy}");
        }

        private static string Doing(Craft craft) => craft is Aircraft plane && plane.Crashed ? "crashed"
            : craft.State == CraftState.InDepot ? "in depot"
            : craft.BrokenDown ? "broken down"
            : craft.State == CraftState.Lost ? "lost" : craft.State == CraftState.AtStation ? "loading" : "on the way";

        private int NextGroup(IVehicle vehicle)
        {
            bool passed = vehicle.GroupId == 0;
            foreach (var group in simulation.Groups)
            {
                if (!Simulation.SameFleet(group.Kind, vehicle.Kind) || group.Owner != vehicle.Owner) continue;
                if (passed) return group.Id;
                passed = group.Id == vehicle.GroupId;
            }
            return 0;
        }

        private void ShowVehicle(IVehicle vehicle) => Look(TileOf(vehicle));

        /// <summary>The tile a vehicle of any kind is on or over.</summary>
        private static TileCoord TileOf(IVehicle vehicle)
        {
            if (vehicle is RoadVehicle road)
            {
                road.GetSegment(out var from, out _, out _);
                return from;
            }
            if (vehicle is Ship ship) return ship.Tile;
            if (vehicle is Aircraft plane) return new TileCoord((int)plane.X, (int)plane.Y);
            var train = (Train)vehicle;
            return train.GetCar(0, out var leg, out _) ? leg.Tile : train.Depot;
        }

        private void DrawStations()
        {
            var listed = new List<(string name, int waiting, int rating, Station station, TruckStop stop)>();
            var names = simulation.NameStations();
            foreach (var station in simulation.Stations)
            {
                if (station.Owner != localCompany) continue;
                var cargo = station is RailStation rail ? rail.Cargo : (station as HubStation)?.Cargo;
                int waiting = station.Waiting;
                if (cargo != null)
                {
                    foreach (var id in cargo.ServedCargo) waiting += cargo.Waiting(id);
                }
                listed.Add((names.Of(station), waiting, station.Rating, station, null));
            }
            foreach (var truckStop in simulation.TruckStops)
            {
                if (truckStop.Owner != localCompany) continue;
                int waiting = 0, rating = 0, count = 0;
                foreach (var id in truckStop.Cargo.ServedCargo)
                {
                    waiting += truckStop.Cargo.Waiting(id);
                    rating += truckStop.Cargo.Rating(id);
                    count++;
                }
                listed.Add((names.Of(truckStop), waiting, count > 0 ? rating / count : 0, null, truckStop));
            }

            DrawStationFilter();
            var filter = current.Stations;
            // Looking at every part of every station is only needed once something is left out.
            if (filter.Facilities != Facilities.All || filter.Without.Count > 0 || !filter.Unrated)
            {
                listed.RemoveAll(e =>
                {
                    var (has, rated) = simulation.StationOffers(e.station != null ? e.station.Tile : e.stop.Tile);
                    return !filter.Matches(has, rated);
                });
            }

            DrawCargoFilter();
            if (current.Cargo != "") listed.RemoveAll(e => !(CargoAt(e.station, e.stop)?.ServedCargo.Contains(current.Cargo) ?? false));
            DrawSortAndFilter("Name", "Waiting", "Rating", "Type");
            int sort = current.Sort;
            var rows = Listing.Apply(listed, e => e.name, current.Filter,
                e => sort == 1 ? e.waiting : sort == 2 ? e.rating : sort == 3 ? (e.station?.GetType().Name ?? "TruckStop") + e.name : (IComparable)e.name, current.Descending);
            stationList.Draw(rows, e => e.station != null ? e.station.Whole : e.stop,
                e => DrawStationRow(e.name, e.waiting, e.station, e.stop), current.Scroll.y, Screen.height / uiScale);
            if (rows.Count == 0) GUILayout.Label(T("- None -"));
        }

        /// <summary>
        /// A station in a line, as in OpenTTD's list: its name, what waits there, and a bar for
        /// each cargo that shows how it is rated.
        /// </summary>
        private void DrawStationRow(string name, int waiting, Station station, TruckStop stop)
        {
            var tile = station != null ? station.Tile : stop.Tile;
            var cargo = CargoAt(station, stop);
            var kinds = new List<(string name, int waiting, int rating)>();
            if (station != null && station.Served) kinds.Add((T("Passengers"), station.Waiting, station.Rating * 100 / StationRating.Maximum));
            if (cargo != null)
            {
                foreach (var id in cargo.ServedCargo) kinds.Add((T(simulation.Cargo.Content.Cargo(id).name), cargo.Waiting(id), cargo.Rating(id) * 100 / StationRating.Maximum));
            }
            var tip = new System.Text.StringBuilder(T("Click to go there; with Ctrl, in a view of its own"));
            foreach (var kind in kinds) tip.Append($"\n{kind.name}: {kind.waiting:N0} ({kind.rating}%)");
            bool clicked = ClickLine(name, TownColour, $"  ({waiting:N0} {T("waiting")})", tip.ToString());
            var line = GUILayoutUtility.GetLastRect();
            if (Event.current.type == EventType.Repaint)
            {
                var was = GUI.color;
                float x = line.xMax - 8f * kinds.Count - 2f;
                foreach (var kind in kinds)
                {
                    GUI.color = new Color(0f, 0f, 0f, 0.5f);
                    GUI.DrawTexture(new Rect(x, line.y + 2f, 6f, 12f), Texture2D.whiteTexture);
                    float tall = Mathf.Max(1f, 12f * kind.rating / 100f);
                    GUI.color = kind.rating < 30 ? StoppedColour : kind.rating < 60 ? ValueColour : new Color(0.3f, 0.75f, 0.25f);
                    GUI.DrawTexture(new Rect(x, line.y + 14f - tall, 6f, tall), Texture2D.whiteTexture);
                    x += 8f;
                }
                GUI.color = was;
            }
            if (clicked) GoTo(station != null ? Subject.Station : Subject.TruckStop, tile);
        }

        private static readonly (Facilities Kind, string Name)[] FacilityNames =
            { (Facilities.Train, "Train"), (Facilities.TruckStop, "Truck"), (Facilities.BusStop, "Bus"), (Facilities.Airport, "Air"), (Facilities.Dock, "Ship") };

        /// <summary>The buttons for each kind of station, and the cargoes to tick, as in OpenTTD.</summary>
        private void DrawStationFilter()
        {
            var filter = current.Stations ?? (current.Stations = new StationFilter());
            GUILayout.BeginHorizontal();
            foreach (var (kind, name) in FacilityNames)
            {
                bool on = (filter.Facilities & kind) != 0;
                if (GUILayout.Toggle(on, T(name), GUI.skin.button) == on) continue;
                // As in OpenTTD, a click picks that one alone, and with Ctrl adds it or takes it away.
                bool more = Event.current.control || Event.current.command;
                filter.Facilities = more ? filter.Facilities ^ kind : kind;
            }
            if (Small("All")) filter.Facilities = Facilities.All;
            GUILayout.EndHorizontal();

            var content = simulation.Cargo.Content.cargo;
            bool all = filter.Without.Count == 0 && filter.Unrated;
            if (GUILayout.Button($"{T("Cargo")}: {T(all ? "all" : "some")}")) current.Cargoes = !current.Cargoes;
            if (!current.Cargoes) return;

            var ids = new List<(string id, string name)> { (StationFilter.People, "People") };
            foreach (var type in content) ids.Add((type.id, type.name));
            GUILayout.BeginHorizontal();
            if (Small("Select all"))
            {
                filter.Without.Clear();
                filter.Unrated = true;
            }
            if (Small("Select none"))
            {
                foreach (var (id, _) in ids) filter.Without.Add(id);
                filter.Unrated = false;
            }
            GUILayout.EndHorizontal();
            filter.Unrated = GUILayout.Toggle(filter.Unrated, T("No cargo rating yet"));
            for (int i = 0; i < ids.Count; i++)
            {
                if (i % 3 == 0) GUILayout.BeginHorizontal();
                var (id, name) = ids[i];
                bool wanted = !filter.Without.Contains(id);
                if (GUILayout.Toggle(wanted, T(name), GUILayout.Width(120f)) != wanted)
                {
                    if (wanted) filter.Without.Add(id);
                    else filter.Without.Remove(id);
                }
                if (i % 3 == 2 || i == ids.Count - 1) GUILayout.EndHorizontal();
            }
        }

        private void DrawStation(Station station) =>
            DrawStationView(station.Tile, station, null, simulation.StationName(station));

        private void DrawTruckStop(TruckStop truckStop) =>
            DrawStationView(truckStop.Tile, null, truckStop, simulation.TruckStopName(truckStop));

        private bool showRatings;

        /// <summary>
        /// A station's window, as in OpenTTD: what waits there, a cargo to a line, or how each is
        /// rated, and what it accepts along the bottom.
        /// </summary>
        private void DrawStationView(TileCoord tile, Station station, TruckStop stop, string name)
        {
            var cargo = CargoAt(station, stop);
            bool people = station != null;
            GUILayout.Label(T(showRatings ? "Local rating of transport service:" : "Waiting:"));
            bool any = false;
            if (people)
            {
                any = true;
                if (showRatings)
                    FigureRow(T("Passengers"), station.Served ? RatingText(station.Rating) : T("not visited"));
                else
                {
                    FigureRow(T("Passengers"), station.Waiting.ToString("N0"));
                    DrawBoundFor("People", simulation.PassengersBoundFor(station));
                }
            }
            if (cargo != null)
            {
                foreach (var id in cargo.ServedCargo)
                {
                    any = true;
                    var type = simulation.Cargo.Content.Cargo(id).name;
                    if (showRatings) FigureRow(T(type), RatingText(cargo.Rating(id)));
                    else
                    {
                        FigureRow(T(type), cargo.Waiting(id).ToString("N0"));
                        DrawBoundFor(type, simulation.CargoBoundFor(cargo, id));
                    }
                }
            }
            if (!any) GUILayout.Label(T("- None -"));

            GUILayout.Space(8f);
            DrawExclusiveRights(tile, station != null ? station.Owner : stop.Owner);
            DrawAccepts(tile);
            GUILayout.BeginHorizontal();
            showRatings = GUILayout.Toggle(showRatings, T("Ratings"), GUI.skin.button, GUILayout.ExpandWidth(false));
            DrawHistoryButton(stop != null ? Subject.TruckStop : Subject.Station, tile);
            if (Small("Show")) Look(tile);
            DrawRenameButton(tile, name);
            GUILayout.EndHorizontal();
            DrawRenameField(tile);
        }

        /// <summary>How a cargo is rated, in a word and a share of the best, as OpenTTD shows it.</summary>
        private string RatingText(int rating) => $"{T(CargoRatingWords[Mathf.Clamp(rating >> 5, 0, CargoRatingWords.Length - 1)])} ({rating * 100 / StationRating.Maximum}%)";

        private static readonly string[] CargoRatingWords =
            { "Appalling", "Very poor", "Poor", "Mediocre", "Good", "Very good", "Excellent", "Outstanding" };

        private void DrawExclusiveRights(TileCoord tile, int owner)
        {
            var town = simulation.RightsTownAt(tile);
            if (town == null || town.ExclusiveMonths == 0) return;
            GUILayout.Label(town.ExclusiveCompany == owner ? T("This station has exclusive transport rights in this town.")
                : $"{simulation.Companies[town.ExclusiveCompany].Name} {T("bought exclusive transport rights in this town.")}");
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

        private int townsListed;

        private readonly LongList stationList = new LongList(), townList = new LongList();

        /// <summary>
        /// The town directory, laid out as OpenTTD's: a line a town with how its council sees you,
        /// its name, its people and a mark for a city.
        /// </summary>
        private void DrawTowns()
        {
            long people = 0;
            foreach (var town in simulation.Towns) people += town.Population;
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label($"{T("World population")}: {people:N0}", GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            DrawSortAndFilter("Name", "Houses", "Rating", "Population");
            bool cities = GUILayout.Toggle(current.Cities, T("Cities only"));
            current.Cities = cities;
            var order = new List<int>();
            for (int t = 0; t < simulation.Towns.Count; t++) if (!cities || simulation.Towns[t].City) order.Add(t);
            int sort = current.Sort;
            var rows = Listing.Apply(order, t => simulation.Towns[t].Name, current.Filter,
                t => sort == 3 ? simulation.Towns[t].Population : sort == 1 ? simulation.Towns[t].Houses : sort == 2 ? simulation.Towns[t].RatingOf(localCompany) : (IComparable)simulation.Towns[t].Name,
                current.Descending);
            if (Event.current.type == EventType.Layout) townsListed = rows.Count;
            townList.Draw(rows, t => simulation.Towns[t], DrawTownRow, current.Scroll.y, Screen.height / uiScale);
            if (rows.Count == 0) GUILayout.Label(T("- None -"));


            if (!simulation.Settings.foundingTowns) return;
            DrawFounding();
        }

        private static readonly Color TownColour = new Color(1f, 0.6f, 0.15f);

        private void DrawTownRow(int t)
        {
            var town = simulation.Towns[t];
            var line = GUILayoutUtility.GetRect(100f, 18f, GUILayout.ExpandWidth(true));
            var tip = $"{T("Council")}: {T(Town.NameOfRating(town.RatingOf(localCompany)))}. {T("Click to go there; with Ctrl, in a view of its own")}";
            if (GUI.Button(line, new GUIContent("", tip), shopRow))
            {
                // Looking with Ctrl opens a view, as in OpenTTD.
                bool view = Event.current.control || Event.current.command;
                Look(town.Centre);
                if (!view) OpenInfo(Subject.Town, default, t);
            }
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(line.x + 2f, line.y + 3f, 11f, 11f), TownFace(town.RatingOf(localCompany)));
            float x = line.x + 18f;
            var name = new GUIContent(town.Name);
            float width = oneLine.CalcSize(name).x;
            Shadowed(new Rect(x, line.y, width, line.height), town.Name, TownColour, oneLine, false);
            x += width + 2f;
            var count = new GUIContent($"({town.Population:N0})");
            width = oneLine.CalcSize(count).x;
            GUI.Label(new Rect(x, line.y, width, line.height), count, oneLine);
            if (town.City && Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(x + width + 4f, line.y + 3f, 11f, 11f), CityMark);
        }

        private Texture2D[] townFaces;
        private Texture2D cityMark;

        /// <summary>
        /// A face for a council's view of you, with OpenTTD's bounds: none while it has yet to
        /// change its mind, red, yellow, or green above 400.
        /// </summary>
        private Texture2D TownFace(int rating)
        {
            if (townFaces == null)
            {
                var colours = new[]
                {
                    new Color32(168, 168, 168, 255), new Color32(228, 60, 48, 255),
                    new Color32(240, 200, 40, 255), new Color32(80, 190, 60, 255),
                };
                townFaces = new Texture2D[colours.Length];
                for (int i = 0; i < colours.Length; i++)
                {
                    var face = colours[i];
                    int mood = i;
                    townFaces[i] = Picture(11, 11, (x, y) =>
                    {
                        int dx = x - 5, dy = y - 5, from = dx * dx + dy * dy;
                        if (from > 30) return new Color32(0, 0, 0, 0);
                        bool eye = y == 3 && (x == 3 || x == 7);
                        // A mouth turned down, straight or up.
                        int bend = Mathf.Abs(dx) == 3 ? 1 : 0;
                        bool mouth = Mathf.Abs(dx) <= 3 && y == (mood == 1 ? 7 + bend : mood == 3 ? 8 - bend : 7);
                        return from > 22 || eye || mouth ? Ink : face;
                    });
                }
            }
            return townFaces[rating == Town.InitialRating ? 0 : rating > 400 ? 3 : rating > -200 ? 2 : 1];
        }

        /// <summary>Two tall buildings, drawn beside a city's name.</summary>
        private Texture2D CityMark => cityMark != null ? cityMark : cityMark = Picture(11, 11, (x, y) =>
        {
            bool tall = x >= 1 && x <= 5 && y >= 1, low = x >= 6 && x <= 9 && y >= 5;
            if (!tall && !low) return new Color32(0, 0, 0, 0);
            bool window = y % 2 == 0 && y < 10 && (x == 2 || x == 4 || x == 7);
            return window ? Ink : new Color32(255, 220, 60, 255);
        });

        private static readonly string[] TownSizes = { "Small", "Large", "Random" };
        private static readonly string[] TownStreets = { "As set", "Original", "Better roads", "2x2 grid", "3x3 grid" };
        private string foundName = "";
        private int foundSize, foundLayout;

        private void DrawFounding()
        {
            GUILayout.Label(T("Found a town, then click its centre:"));
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("Name"), GUILayout.ExpandWidth(false));
            foundName = TextBox("text found", foundName, 30);
            GUILayout.EndHorizontal();
            foundSize = GUILayout.SelectionGrid(foundSize, Translated(TownSizes), 3);
            foundLayout = GUILayout.SelectionGrid(foundLayout, Translated(TownStreets), 3);
            // A random one may turn out large, so the dearer price has to be there.
            bool dear = foundSize != 0;
            GUI.enabled = MyCompany.Money >= simulation.FoundTownCost(dear);
            string cost = Money(simulation.Price(simulation.FoundTownCost(false)));
            if (foundSize == 1) cost = Money(simulation.Price(simulation.FoundTownCost(true)));
            else if (foundSize == 2) cost += $" - {Money(simulation.Price(simulation.FoundTownCost(true)))}";
            if (GUILayout.Button($"{T("Found town")}: {cost}"))
            {
                bool large = foundSize == 1 || foundSize == 2 && UnityEngine.Random.value < 0.5f;
                placing = tile => new FoundTownCommand(tile, large, foundName, foundLayout);
                message = "Click where the new town should be. Choose a tool to cancel.";
            }
            GUI.enabled = true;
        }

        private Town acceptingTown;
        private StationAcceptance townAccepts;
        private float townAcceptsAt;

        /// <summary>What the town takes as a whole; a station there takes what its own reach does.</summary>
        private void DrawTownAccepts(Town town)
        {
            // Looking at every house takes a while on a large town, so it is not done for every event.
            if (Event.current.type == EventType.Layout && (acceptingTown != town || Time.unscaledTime - townAcceptsAt > 3f))
            {
                townAccepts = simulation.AcceptedInTown(town);
                acceptingTown = town;
                townAcceptsAt = Time.unscaledTime;
            }
            if (townAccepts != null && acceptingTown == town) FigureRow(T("Accepts"), CargoList(townAccepts));
        }

        private void DrawTownZone(int t)
        {
            if (Small(shownZone == t ? "Hide area" : "Show area")) shownZone = shownZone == t ? -1 : t;
        }

        /// <summary>A large map has thousands of industries, too many to list.</summary>
        private const int MostListed = 100;
        /// <summary>A town's own window.</summary>
        private void DrawTown(int t)
        {
            var town = simulation.Towns[t];
            FigureRow(T("Population"), $"{town.Population:N0}{(town.City ? $" ({T("city")})" : "")}");
            FigureRow(T("Houses"), town.Houses.ToString("N0"));
            FigureRow(T("Council"), T(Town.NameOfRating(town.RatingOf(localCompany))) + (town.HasStatue(localCompany) ? $". {T("Has your statue")}" : ""));
            DrawTownAccepts(town);
            DrawTownFigures(t);
            if (town.ExclusiveMonths > 0) GUILayout.Label($"{simulation.Companies[town.ExclusiveCompany].Name} has exclusive transport rights for {town.ExclusiveMonths} more months.");
            if (town.RoadWorkMonths > 0) GUILayout.Label($"Road works for {town.RoadWorkMonths} more months.");
            if (Small("Local Authority")) Open(Window.Authority, Subject.Town, default, t);
        }

        /// <summary>
        /// A town's council, in its own window as in OpenTTD: what it thinks of each company and
        /// what can be bought from it.
        /// </summary>
        private void DrawAuthority(int t)
        {
            if (t >= simulation.Towns.Count) return;
            var town = simulation.Towns[t];
            DrawTownZone(t);
            GUILayout.Label(T("Transport company ratings:"));
            foreach (var company in simulation.Companies)
            {
                if (company.Closed) continue;
                FigureRow(company.Name, T(Town.NameOfRating(town.RatingOf(company.Id))) + (town.HasStatue(company.Id) ? $". {T("Has a statue here")}" : ""));
            }
            GUILayout.Space(8f);
            GUILayout.Label(T("Actions available:"));
            foreach (var action in ActionOrder)
            {
                GUI.enabled = simulation.Offers(town, action, localCompany).Ok && MyCompany.Money >= Simulation.CostOf(action);
                if (GUILayout.Button($"{T(ActionNames[(int)action])}: {Money(simulation.Price(Simulation.CostOf(action)))}"))
                {
                    Do(new TownActionCommand(t, action), r => Report(r, "Done."));
                }
                GUI.enabled = true;
            }
            if (town.UnwantedMonths(localCompany) > 0) GUILayout.Label($"They will not deal with you for {town.UnwantedMonths(localCompany)} months.");
        }

        /// <summary>Lists the industries that make no cargo, in the directory's filters.</summary>
        private const string NoCargo = "-";

        /// <summary>How many industries the directory lists, and how many there are, for its title.</summary>
        private int industriesListed;

        private static int MadeLast(Industry industry, int output) =>
            industry.Figures.Months == 0 ? 0 : industry.Figures.Last(output == 0 ? Industry.Made : Industry.MadeAlso);

        private static int CarriedShare(Industry industry, int output)
        {
            int made = MadeLast(industry, output);
            return made == 0 ? 0 : Mathf.Min(100, industry.Figures.Last(output == 0 ? Industry.Carried : Industry.CarriedAlso) * 100 / made);
        }

        private static List<string> Made(Industry industry) => industry.Type.Outputs.Where(id => !string.IsNullOrEmpty(id)).ToList();

        private static bool FitsFilter(IReadOnlyList<string> cargoes, string filter) =>
            filter == "" || (filter == NoCargo ? cargoes.Count == 0 : cargoes.Contains(filter));

        private string FilterWords(string id) => id == NoCargo ? T("None") : id == "" ? T("All cargo types") : ListCargo(id);

        /// <summary>A button that drops a list of the cargoes to narrow the directory to.</summary>
        private void DrawIndustryFilter(string name, string now, Action<string> pick)
        {
            bool pressed = GUILayout.Button($"{T(name)}: {FilterWords(now)}", GUILayout.ExpandWidth(false));
            if (Event.current.type == EventType.Repaint) filterButtons[name] = GUILayoutUtility.GetLastRect();
            if (!pressed || !filterButtons.TryGetValue(name, out var under)) return;
            var ids = new List<string> { "", NoCargo };
            ids.AddRange(simulation.Cargo.Content.cargo.Select(c => c.id));
            DropHere(name, under, ids.Select(id => Item(FilterWords(id), () => pick(id), id == now)).ToArray());
        }

        private readonly Dictionary<string, Rect> filterButtons = new Dictionary<string, Rect>();

        private void DrawIndustries()
        {
            DrawSortAndFilter("Name", "Type", "Production", "Transported");
            var shownIn = current;
            GUILayout.BeginHorizontal();
            DrawIndustryFilter("Accepted cargo", current.Accepted, id => shownIn.Accepted = id);
            DrawIndustryFilter("Produced cargo", current.Cargo, id => shownIn.Cargo = id);
            GUILayout.EndHorizontal();

            int sort = current.Sort;
            string produced = current.Cargo;
            string Words(Industry industry)
            {
                var words = IndustryName(industry);
                foreach (var id in Made(industry)) words += " " + simulation.Cargo.Content.Cargo(id).name;
                foreach (var id in industry.Type.accepts ?? new string[0]) words += " " + simulation.Cargo.Content.Cargo(id).name;
                return words;
            }
            IComparable Key(Industry industry)
            {
                if (sort == 1) return T(industry.Type.name);
                if (sort == 0) return IndustryName(industry);
                var made = Made(industry);
                int most = 0;
                for (int i = 0; i < made.Count; i++)
                {
                    // By production, only the cargo picked counts, as in OpenTTD.
                    if (sort == 2 && produced != "" && made[i] != produced) continue;
                    most = sort == 2 ? most + MadeLast(industry, i) : Math.Max(most, CarriedShare(industry, i));
                }
                return most;
            }
            List<Industry> Shown(IEnumerable<Industry> from) => Listing.Apply(from, Words, current.Filter, Key, current.Descending).ToList();
            var listed = Shown(simulation.Cargo.Industries.Where(i => FitsFilter(i.Type.accepts ?? new string[0], current.Accepted)
                && FitsFilter(Made(i), produced)));
            if (Event.current.type == EventType.Layout) industriesListed = listed.Count;
            var orbit = Camera.main != null ? Camera.main.GetComponent<OrbitCamera>() : null;
            if (listed.Count > MostListed && orbit != null)
            {
                var here = new TileCoord((int)orbit.Target.x, (int)orbit.Target.z);
                GUILayout.Label($"The {MostListed} nearest to where you are looking, of {listed.Count}:");
                listed = Shown(listed.OrderBy(i => i.Tile.ManhattanDistance(here)).Take(MostListed).ToList());
            }
            // As in OpenTTD's directory: a line each, with what it made and how much was taken away.
            foreach (var industry in listed)
            {
                string line = "";
                if (industry.Figures.Months > 0)
                {
                    var made = Made(industry);
                    // The cargo picked comes first, then the most made.
                    foreach (int i in Enumerable.Range(0, made.Count).OrderByDescending(i => made[i] == produced)
                        .ThenByDescending(i => MadeLast(industry, i)).ThenByDescending(i => CarriedShare(industry, i)))
                        line += $"  ({MadeLast(industry, i):N0} {CargoWord(made[i])}, {CarriedShare(industry, i)}%)";
                }
                if (ClickLine(IndustryName(industry), TownColour, line)) GoTo(Subject.Industry, industry.Tile);
            }
            if (listed.Count == 0) GUILayout.Label(T("- None -"));

            GUILayout.Space(8f);
            GUILayout.Label(T("Pay for a new one:"));
            foreach (var type in simulation.Cargo.Content.industries)
            {
                bool prospected = Simulation.IsProspected(type);
                if (prospected && !simulation.Settings.prospecting) continue;
                GUI.enabled = MyCompany.Money >= Simulation.FundingCost(type);
                if (GUILayout.Button($"{(prospected ? "Prospect for" : "Build")} {type.name.ToLowerInvariant()}: {Money(simulation.Price(Simulation.FundingCost(type)))}"))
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

        /// <summary>
        /// A line of a list that is clicked as a whole: a name in its colour and what goes with it.
        /// </summary>
        private bool ClickLine(string name, Color colour, string rest, string tip = null)
        {
            var line = GUILayoutUtility.GetRect(100f, 17f, GUILayout.ExpandWidth(true));
            bool clicked = GUI.Button(line, new GUIContent("", tip ?? T("Click to go there; with Ctrl, in a view of its own")), shopRow);
            float width = Mathf.Min(oneLine.CalcSize(new GUIContent(name)).x, line.width);
            Shadowed(new Rect(line.x, line.y, width, line.height), name, colour, oneLine, false);
            GUI.Label(new Rect(line.x + width, line.y, Mathf.Max(0f, line.width - width), line.height), rest, oneLine);
            return clicked;
        }

        /// <summary>Looks at what a list's line is about and opens its window; with Ctrl, only a view.</summary>
        private void GoTo(Subject about, TileCoord tile)
        {
            bool view = Event.current.control || Event.current.command;
            Look(tile);
            if (!view) OpenInfo(about, tile);
        }

        /// <summary>The offers and the routes already paid for, as OpenTTD's subsidy window sets them apart.</summary>
        private void DrawSubsidies()
        {
            if (simulation.Settings.subsidyYears == 0)
            {
                GUILayout.Label(T("Subsidies are turned off."));
                return;
            }
            foreach (bool awarded in new[] { false, true })
            {
                if (awarded) GUILayout.Space(8f);
                GUILayout.Label(T(awarded ? "Services already subsidised:" : "Subsidies on offer:"));
                bool any = false;
                foreach (var subsidy in simulation.Subsidies)
                {
                    if (subsidy.Awarded != awarded) continue;
                    any = true;
                    string by = !awarded ? "" : subsidy.Winner == localCompany ? T("Yours") + ": " : simulation.Companies[subsidy.Winner].Name + ": ";
                    var tip = T("Click for where it starts; with Ctrl, for where it ends");
                    if (ClickLine(by + simulation.SubsidyText(subsidy), TownColour, $"  ({subsidy.MonthsLeft} {T("months left")}, {simulation.SubsidyMultiplier}x)", tip))
                        Look(simulation.PlaceTile(Event.current.control || Event.current.command ? subsidy.To : subsidy.From));
                }
                if (!any) GUILayout.Label(T("- None -"));
            }
        }

        /// <summary>News the player has thrown away. It is each player's own, so it is not saved.</summary>
        private readonly HashSet<NewsItem> binned = new HashSet<NewsItem>();

        private void DrawNews()
        {
            GUILayout.BeginHorizontal();
            if (Small("Show last message again")) ShowLastNewsAgain();
            if (Small("Delete all messages"))
            {
                binned.UnionWith(simulation.News);
                papers.Clear();
            }
            GUILayout.EndHorizontal();
            for (int i = simulation.News.Count - 1; i >= 0; i--)
            {
                var item = simulation.News[i];
                if (!Shows(item)) continue;
                // The whole line goes there, as in OpenTTD's message history.
                var words = new GUIContent($"{item.Date:d MMM yyyy}   {Units.Sums(item.Text, currency)}", item.Tile.HasValue ? T("Click to go there") : "");
                var line = GUILayoutUtility.GetRect(words, GUI.skin.label, GUILayout.ExpandWidth(true));
                if (item.Tile.HasValue && GUI.Button(line, new GUIContent("", words.tooltip), shopRow)) Look(item.Tile.Value);
                GUI.Label(line, words.text);
            }
        }

        private bool Shows(NewsItem item) =>
            (item.Company == Simulation.Nobody || item.Company == localCompany) && playerOptions.Shows(item.Kind) && !binned.Contains(item);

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
