using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// One vehicle's window, as in OpenTTD: a view that goes along with it, buttons down the side
    /// and a bar along the bottom that says what it does and starts or stops it. Its figures and
    /// what else can be changed are in a window of their own.
    /// </summary>
    public partial class GameRunner
    {
        private Vector3? PlaceOf(int id)
        {
            var vehicle = VehicleOf(id);
            return vehicle == null ? null : world.PositionOf(vehicle);
        }

        /// <summary>Where the depot is that a vehicle stands in, for its window to look at.</summary>
        private Vector3? DepotPlaceOf(int id)
        {
            var vehicle = VehicleOf(id);
            TileCoord tile;
            if (vehicle is Train train && train.State == TrainState.InDepot) tile = train.Depot;
            else if (vehicle is Craft craft && craft.State == CraftState.InDepot) tile = craft.Depot;
            else if (vehicle is RoadVehicle road && road.IsInDepot)
            {
                road.GetSegment(out var from, out var to, out var fraction);
                tile = fraction < 0.5f ? from : to;
            }
            else return null;
            var centre = new Vector3(tile.X + 0.5f, 0f, tile.Y + 0.5f);
            centre.y = world.GroundHeight(centre);
            return centre;
        }

        /// <summary>
        /// How far a vehicle's window stands from it, in tiles: near enough to see it well, and
        /// further from ships and aircraft, which are larger.
        /// </summary>
        private static float ViewFrom(IVehicle vehicle) => vehicle is Ship || vehicle is Aircraft ? 4.5f : 2.4f;

        /// <summary>Moves the cameras of the vehicle windows. Called each frame.</summary>
        private void UpdateVehicleViews()
        {
            foreach (var open in windows)
            {
                if (open.View == null || open.Kind == Window.ExtraView) continue;
                if (open.Kind == Window.Info) continue;
                open.View.Fit((int)(ViewRoom(open).width * uiScale), (int)(ViewRoom(open).height * uiScale));
                open.View.Watch(open.Closed || open.Rolled ? null : PlaceOf(open.Id) ?? DepotPlaceOf(open.Id), ViewFrom(VehicleOf(open.Id)));
            }
            UpdatePlaceViews();
            CollectPapers();
            UpdateExtraViews();
        }

        private static Rect ViewRoom(GameWindow open) =>
            new Rect(4f, CaptionHeight + 4f, open.Area.width - 8f - SideButton - 2f, open.Area.height - CaptionHeight - FootHeight - 10f);

        private void DrawVehicleView()
        {
            var vehicle = SubjectVehicle();
            var view = ViewRoom(current);
            if (vehicle == null)
            {
                GUI.Label(view, T("That vehicle is gone."));
                return;
            }
            if (current.View == null)
            {
                current.View = new VehicleView(transform);
                current.View.Watch(world.PositionOf(vehicle), ViewFrom(vehicle));
            }
            GUI.Box(view, GUIContent.none);
            var inner = new Rect(view.x + 1f, view.y + 1f, view.width - 2f, view.height - 2f);
            if (world.PositionOf(vehicle).HasValue || DepotPlaceOf(IdOf(vehicle)).HasValue) GUI.DrawTexture(inner, current.View.Picture);
            else DrawVehicleStrip(new Rect(inner.x + 8f, inner.center.y - 20f, inner.width - 16f, 40f), vehicle);
            if (renaming == vehicle) DrawVehicleNaming(vehicle, new Rect(inner.x, inner.y, inner.width, FootHeight - 2f));

            var bound = OrdersOf(vehicle).Current;
            if (bound != null && bound.Kind != OrderKind.Conditional && !bound.Nearest
                && GUI.Button(new Rect(view.xMax - 26f, view.y + 2f, 24f, 20f), new GUIContent("»", T("Show where it is heading")))) Look(bound.Tile);

            bool mine = vehicle.Owner == localCompany;
            var side = new Rect(view.xMax + 2f, view.y, SideButton, Mathf.Min(SideButton, Mathf.Floor(view.height / 6f)));
            var style = barButtons[(int)Tint.Grey];
            int id = IdOf(vehicle);
            bool Pressed(string icon, string name, bool on = false, bool can = true)
            {
                var was = GUI.enabled;
                GUI.enabled = was && can;
                bool pressed = IconButtonAt(side, icon, T(name), on, style);
                GUI.enabled = was;
                side.y += side.height;
                return pressed;
            }

            var orbit = Orbit();
            if (Pressed("locate", "Show on the map; with Ctrl, follow it"))
            {
                if (orbit != null && (Event.current.control || Event.current.command)) orbit.Follow(() => PlaceOf(id));
                else ShowVehicle(vehicle);
            }
            if (mine) DrawVehicleButtons(vehicle, Pressed);
            if (Pressed("details", "Details")) Open(Window.Details, id: id);

            // What is aboard, without opening the details.
            int room = simulation.CapacityOf(vehicle);
            if (room > 0 && renaming != vehicle)
            {
                var strip = new Rect(inner.x + 3f, inner.yMax - 17f, inner.width - 6f, 16f);
                Shadowed(strip, $"{T("Cargo")}: {CargoAboard(vehicle)}", Color.white, oneLine, false);
            }

            var foot = new Rect(4f, view.yMax + 2f, current.Area.width - 8f - GripSize, FootHeight);
            string doing = DoingNow(vehicle);
            // As in OpenTTD, a vehicle under way says how fast it goes.
            if (Runs(vehicle) && !Inside(vehicle)) doing = $"{Units.Speed(simulation.SpeedKmhOf(vehicle), playerOptions.speedUnit)} - {doing}";
            if (!mine)
            {
                GUI.Box(foot, $"{simulation.Companies[vehicle.Owner].Name}: {doing}", style);
                return;
            }
            if (GUI.Button(foot, new GUIContent("", T(Runs(vehicle) ? "Click to stop it" : "Click to start it")), style)) StartOrStop(vehicle);
            DrawFlag(new Rect(foot.x + 4f, foot.y, 16f, foot.height), Runs(vehicle));
            // In the middle of the bar, and red while it is stopped, as in OpenTTD.
            var words = new Rect(foot.x + 24f, foot.y + 3f, foot.width - 28f, foot.height - 3f);
            var centred = new GUIStyle(oneLine) { alignment = TextAnchor.UpperCenter };
            if (Runs(vehicle)) GUI.Label(words, doing, centred);
            else Shadowed(words, doing, StoppedColour, centred, false);
        }

        private delegate bool SideButtonDrawn(string icon, string name, bool on = false, bool can = true);

        private void DrawVehicleButtons(IVehicle vehicle, SideButtonDrawn pressed)
        {
            int id = IdOf(vehicle);
            bool inside = Inside(vehicle);
            var home = vehicle is Train ? "to_rail_depot" : vehicle is Ship ? "to_ship_depot" : vehicle is Aircraft ? "to_hangar" : "to_road_depot";
            // In a depot there is no need to be sent to one, so the button buys another instead.
            if (inside)
            {
                if (pressed("clone_" + IconEnd(vehicle.Kind), "Buy another like it; with Ctrl it shares the orders"))
                {
                    Do(new CloneVehicleCommand(vehicle, Event.current.control || Event.current.command), r => Report(r, "Cloned."));
                }
            }
            else if (pressed(home, "Send to a depot; with Ctrl, only for servicing", vehicle is RoadVehicle going && going.StoppingAtDepot)) SendHome(vehicle);

            if (vehicle is Train train)
            {
                if (!inside && pressed("turn", "Turn round")) Do(new TurnTrainCommand(id), r => Report(r, ""));
                if (pressed("ignore_signal", "Pass the signal it waits at", false, train.State == TrainState.Waiting))
                {
                    Do(new IgnoreSignalCommand(id), r => Report(r, "Going on regardless."));
                }
            }
            else if (vehicle is RoadVehicle road && !inside)
            {
                if (pressed("turn", "Turn round")) Do(new TurnRoadVehicleCommand(road), r => Report(r, ""));
            }
            if ((vehicle is Truck || inside) && pressed("refit", "Refit for another cargo")) Open(Window.Refit, id: id);
            if (pressed("orders", "Orders")) OpenOrders(vehicle);
        }

        /// <summary>What it is doing, in a few words.</summary>
        private string DoingNow(IVehicle vehicle)
        {
            if (vehicle is Aircraft { Crashed: true } || vehicle is Train { State: TrainState.Crashed }) return T("Crashed!");
            if (Inside(vehicle))
            {
                if (vehicle is Train { HeldInDepot: true }) return T("Waiting for a free path");
                return T(Runs(vehicle) ? "Leaving the depot" : "Stopped in depot");
            }
            if (!Runs(vehicle)) return T("Stopped");
            bool broken = vehicle is Train train ? train.BrokenDown : vehicle is Craft craft ? craft.BrokenDown : ((RoadVehicle)vehicle).BrokenDown;
            if (broken) return T("Broken down");
            if (vehicle is Train { State: TrainState.Waiting }) return T("Waiting for a free path");
            if (vehicle is Craft { State: CraftState.Lost }) return T("Lost");
            bool loading = vehicle is Train { State: TrainState.Loading } || vehicle is Craft { State: CraftState.AtStation }
                || vehicle is RoadVehicle { AtStop: true };
            if (loading) return T("Loading and unloading");
            bool home = vehicle is Train { OnWayToDepot: true } || vehicle is Craft { HeadingToDepot: { } }
                || vehicle is RoadVehicle road && (road.StoppingAtDepot || road.GoingToDepot);
            if (home) return T("Heading for a depot");
            var order = OrdersOf(vehicle).Current;
            if (order == null) return T("No orders");
            return order.Kind == OrderKind.Conditional ? T("On its way") : $"{T("Heading for")} {PlaceName(vehicle, order)}";
        }

        /// <summary>The load over the room for each cargo a vehicle can carry, in a few words.</summary>
        private string CargoAboard(IVehicle vehicle)
        {
            var parts = new List<string>();
            foreach (var (cargo, load, room) in Holds(vehicle))
            {
                parts.Add($"{load}/{room} {cargo}");
            }
            return string.Join(", ", parts);
        }

        /// <summary>What a vehicle has aboard and has room for, a cargo at a time.</summary>
        private List<(string cargo, int load, int room)> Holds(IVehicle vehicle)
        {
            var holds = new List<(string, int, int)>();
            var people = T("Passengers").ToLowerInvariant();
            if (vehicle is Train train)
            {
                int seats = simulation.Seats(train);
                if (seats > 0) holds.Add((people, train.Passengers, seats));
                foreach (var type in simulation.Cargo.Content.cargo)
                {
                    int load = type.id == "mail" ? train.EngineMailLoad : 0, room = type.id == "mail" ? train.EngineMailRoom : 0;
                    foreach (var wagon in train.Wagons)
                    {
                        if (wagon.IsCarriage || wagon.CargoId != type.id) continue;
                        load += wagon.Load;
                        room += simulation.WagonCapacity(wagon, train.RailType);
                    }
                    if (room > 0) holds.Add((CargoWord(type.id), load, room));
                }
                return holds;
            }
            var facts = simulation.FactsOf(vehicle);
            if (vehicle is Truck truck) holds.Add((CargoWord(truck.CargoId), truck.Load, facts.Capacity));
            else if (vehicle is Craft craft)
            {
                holds.Add((craft.CargoId == null ? people : CargoWord(craft.CargoId), craft.Load, craft.Capacity));
                if (craft.MailCapacity > 0) holds.Add((CargoWord("mail"), craft.MailLoad, craft.MailCapacity));
            }
            else holds.Add((people, facts.Load, facts.Capacity));
            return holds;
        }

        /// <summary>
        /// The figures of a vehicle, laid out as OpenTTD's details window: a few close lines on
        /// top, then each part of a train with what it carries, and the servicing at the foot.
        /// </summary>
        private void DrawDetails()
        {
            var vehicle = SubjectVehicle();
            if (vehicle == null)
            {
                GUILayout.Label(T("That vehicle is gone."));
                return;
            }
            var facts = simulation.FactsOf(vehicle);
            var train = vehicle as Train;
            // The lines at the top are those of OpenTTD's window.
            int life = simulation.LifeYearsOf(vehicle);
            // Red in its last year and after, as in OpenTTD.
            var age = $"{facts.AgeYears} {T("years")} ({T("lifetime")}: {life} {T("years")})";
            AgeFigures(age, facts.AgeYears + 1 >= life, $"{Money(facts.RunningCostPerYear)}/{T("year")}");
            if (train != null)
            {
                Figures(("Weight", Units.Weight(facts.Weight, playerOptions.weightUnit)), ("Power", Units.Power(facts.Horsepower, playerOptions.speedUnit)),
                    ("Max. speed", Units.Speed(facts.TopSpeedKmh, playerOptions.speedUnit)));
                if (facts.TractiveEffort > 0f) PullFigures(train, facts.TractiveEffort);
            }
            else Figures(("Max. speed", Units.Speed(facts.TopSpeedKmh, playerOptions.speedUnit)));
            Figures(("Profit this year", $"{Money(vehicle.ProfitThisYear)} ({T("last year")}: {Money(vehicle.ProfitLastYear)})"));
            if (train != null) Figures(("Min. performance", $"{simulation.MinPerformanceOf(train):0.0} hp/t"));
            var reliability = $"{facts.Reliability}% ({T("max")}: {simulation.BestReliabilityOf(vehicle)}%)";
            // A single vehicle's value stands with the year it was built, below.
            Figures(("Reliability", reliability));
            Figures(("Breakdowns since last service", facts.BreakdownsSinceService.ToString()));
            if (train != null) Figures(("Value", Money(facts.Value)));
            GUILayout.Space(4f);

            if (train == null)
            {
                // Trams have no model to name.
                var built = ("Built", simulation.BuiltYearOf(vehicle).ToString());
                var worth = ("Value", Money(facts.Value));
                if (facts.Model != "") Figures((ModelName(facts.Model), ""), built, worth);
                else Figures(built, worth);
                DrawVehicleStrip(GUILayoutUtility.GetRect(10f, 30f, GUILayout.ExpandWidth(true)), vehicle);
                var names = simulation.NameStations();
                bool second = false;
                foreach (var (cargo, load, room) in Holds(vehicle))
                {
                    Figures(("Capacity", $"{room} {cargo}"));
                    var from = load == 0 ? null : Simulation.SourceOf(vehicle, second);
                    Figures(("Cargo", load == 0 ? T("Nothing") : $"{load} {cargo}{From(names, from)}"));
                    // A craft's second hold is its mail.
                    second = true;
                }
                Figures(("Transfer credits", Money(simulation.TransferCreditsOf(vehicle))));
            }
            else
            {
                // As in OpenTTD, the engine and its wagons fill the window down to the servicing.
                current.Scroll = GUILayout.BeginScrollView(current.Scroll, GUI.skin.box, GUILayout.ExpandHeight(true));
                DrawTrainParts(train);
                GUILayout.Space(4f);
                Figures(("Length", $"{Mathf.Ceil(train.Length * 10f) / 10f:0.0} {T("tiles")}"), ("Transfer credits", Money(simulation.TransferCreditsOf(train))));
                var holds = Holds(train);
                if (holds.Count > 0) GUILayout.Label(T("Total cargo capacity of this train:"));
                foreach (var (cargo, load, room) in holds) Figures((cargo, $"{load} / {room}"));
                GUILayout.EndScrollView();
            }

            // Another company's vehicle can be looked at, and no more.
            if (vehicle.Owner != localCompany) return;
            GUILayout.Space(4f);
            DrawNameAndService(vehicle);
            var group = simulation.Group(vehicle.GroupId);
            GUILayout.BeginHorizontal();
            if (Small("Move to next group")) Do(new SetGroupCommand(vehicle, NextGroup(vehicle)), r => Report(r, "Moved."));
            GUILayout.Label(group != null ? group.Name : T("In no group"));
            if (Small("Sell")) Do(new SellVehicleCommand(vehicle), r => Report(r, "Sold, or on its way to be."));
            GUILayout.EndHorizontal();
        }

        /// <summary>" from" the station a load began at, or nothing where that is not known.</summary>
        private string From(Simulation.StationNames names, TileCoord? source)
        {
            if (!source.HasValue) return "";
            var station = simulation.StationAt(source.Value);
            var stop = simulation.TruckStopAt(source.Value);
            var name = station != null ? names.Of(station) : stop != null ? names.Of(stop) : simulation.PlaceNameAt(source.Value);
            return string.IsNullOrEmpty(name) ? "" : $" {T("from")} {name}";
        }

        /// <summary>The first line: the age, in red when it is near the end of its life, and the running cost.</summary>
        private void AgeFigures(string age, bool old, string running)
        {
            var line = GUILayoutUtility.GetRect(100f, 16f, GUILayout.ExpandWidth(true));
            var label = $"{T("Age")}: ";
            GUI.Label(line, label, oneLine);
            float x = line.x + oneLine.CalcSize(new GUIContent(label)).x - oneLine.padding.right;
            float wide = oneLine.CalcSize(new GUIContent(age)).x;
            Shadowed(new Rect(x, line.y, Mathf.Max(0f, Mathf.Min(wide, line.xMax - x)), line.height), age,
                old ? new Color(1f, 0.3f, 0.25f) : ValueColour, oneLine, false);
            x += wide + 10f;
            Figure(new Rect(x, line.y, Mathf.Max(0f, line.xMax - x), line.height), T("Running cost"), running);
        }

        /// <summary>A line of figures side by side, their names in black and they in colour.</summary>
        private void Figures(params (string name, string value)[] figures)
        {
            var line = GUILayoutUtility.GetRect(100f, 16f, GUILayout.ExpandWidth(true));
            float x = line.x;
            foreach (var (name, value) in figures)
            {
                var label = T(name);
                float wide = oneLine.CalcSize(new GUIContent($"{label}: {value}")).x + 10f;
                var area = new Rect(x, line.y, Mathf.Max(0f, Mathf.Min(wide, line.xMax - x)), line.height);
                // A figure with nothing to it is only a name.
                if (value.Length == 0) GUI.Label(area, label, oneLine);
                else Figure(area, label, value);
                x += wide;
            }
        }

        /// <summary>
        /// The pull in plain words, as the weight it can take up a hill, with OpenTTD's tractive
        /// effort under the pointer.
        /// </summary>
        private void PullFigures(Train train, float effort)
        {
            float most = Simulation.HeaviestUpHill(effort), weight = simulation.LoadedWeight(train);
            var line = GUILayoutUtility.GetRect(100f, 16f, GUILayout.ExpandWidth(true));
            var label = $"{T("Can pull up a hill")}: ";
            var words = $"{T("up to")} {Units.Weight(most, playerOptions.weightUnit)} ({T("this train")}: {Units.Weight(weight, playerOptions.weightUnit)})";
            GUI.Label(line, label, oneLine);
            float x = line.x + oneLine.CalcSize(new GUIContent(label)).x - oneLine.padding.right;
            // Red when it is too heavy, and would crawl.
            Shadowed(new Rect(x, line.y, Mathf.Max(0f, line.xMax - x), line.height), words,
                weight > most ? new Color(1f, 0.3f, 0.25f) : ValueColour, oneLine, false);
            GUI.Label(line, new GUIContent("", $"{T("Max. T.E.")}: {Units.Force(effort, playerOptions.speedUnit)}. {T("A heavier train than this crawls uphill; more engines pull more.")}"));
        }

        /// <summary>
        /// For each engine and wagon its picture, its model, year and value, and under those what
        /// it carries and from where.
        /// </summary>
        private void DrawTrainParts(Train train)
        {
            var pictures = new List<int>(PicturesOf(train));
            var livery = LiveryOf(train.Owner, train.Kind);
            var names = simulation.NameStations();
            for (int i = 0; i < train.Cars; i++)
            {
                var wagon = i == 0 ? null : train.Wagons[i - 1];
                var engine = i == 0 ? train.Engine : wagon.Engine;
                // An engine carries nothing to tell of, so it takes one line.
                var line = GUILayoutUtility.GetRect(100f, engine != null ? 20f : 36f, GUILayout.ExpandWidth(true));
                if (Event.current.type == EventType.Repaint && i < pictures.Count)
                    DrawVehiclePicture(line.x, line.y + 18f, pictures[i], livery, Turned(train, i));
                var words = new Rect(line.x + 46f, line.y + 2f, line.width - 46f, 18f);

                double value = wagon == null ? simulation.EngineValueOf(train) : simulation.ValueOf(train, wagon);
                string built = engine == null ? "" : $"   {T("Built")}: {(wagon == null ? simulation.BuiltYearOf(train) : simulation.BuiltYearOf(wagon))}";
                string model = engine != null ? ModelName(engine.name) : T(WagonName(wagon.CargoId));
                string text = $"{model}{built}   {T("Value")}: {Money(value)}";
                GUI.Label(words, new GUIContent(text, text), oneLine);
                if (Event.current.type == EventType.Repaint) GUI.Box(new Rect(line.x, line.yMax - 1f, line.width, 2f), GUIContent.none);
                if (engine != null) continue;

                if (wagon.IsCarriage) text = T("Passengers");
                else if (wagon.Load == 0) text = $"{T("Empty")} ({CargoWord(wagon.CargoId)}) {T("capacity")} {simulation.WagonCapacity(wagon, train.RailType)}";
                else text = $"{wagon.Load}/{simulation.WagonCapacity(wagon, train.RailType)} {CargoWord(wagon.CargoId)}{From(names, Simulation.SourceOf(wagon))}";
                words.y += 16f;
                GUI.Label(words, new GUIContent(text, text), oneLine);
            }
        }

        private void DrawRefitWindow()
        {
            var vehicle = SubjectVehicle();
            if (vehicle == null || vehicle.Owner != localCompany) GUILayout.Label(T("That vehicle is gone."));
            else if (vehicle is Train train) DrawTrainRefit(train);
            else DrawRefit(vehicle);
        }

        private void Figure(string name, string value) => FigureRow(T(name), value);

        /// <summary>The name field over the view while a vehicle is being renamed from its title.</summary>
        private void DrawVehicleNaming(IVehicle vehicle, Rect area)
        {
            const float button = 62f;
            bool enter = EnterIn("text vehicle " + current.Serial);
            newName = TextBoxAt(new Rect(area.x, area.y, area.width - 2f * button - 4f, area.height), "text vehicle " + current.Serial,
                newName, Simulation.MaxVehicleName);
            var style = barButtons[(int)Tint.Grey];
            if (GUI.Button(new Rect(area.xMax - 2f * button - 2f, area.y, button, area.height), T("Save name"), style) | enter)
            {
                Do(new RenameVehicleCommand(vehicle, newName), r => Report(r, "Renamed."));
                renaming = null;
            }
            if (GUI.Button(new Rect(area.xMax - button, area.y, button, area.height), T("Cancel"), style)) renaming = null;
        }

        private static OrbitCamera Orbit()
        {
            var view = Camera.main;
            return view != null ? view.GetComponent<OrbitCamera>() : null;
        }
    }
}
