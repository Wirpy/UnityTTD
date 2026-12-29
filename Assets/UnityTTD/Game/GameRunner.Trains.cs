using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The window for depots, trains and their orders, shown with the Train tool.</summary>
    public partial class GameRunner
    {
        private static readonly Rect TrainPanel = new Rect(320, 10, 340, 700);
        private TileCoord? depot;
        private Train train;
        private int engine;
        /// <summary>The cargo of each carriage and wagon to be bought; an empty name is passengers.</summary>
        private readonly List<string> consist = new List<string> { "", "" };
        private Vector2 trainScroll;
        private bool addingOrders;

        private bool OverUi(Vector2 point) => Panel.Contains(point) || OverWindows(point)
            || (showFinances && FinancePanel.Area.Contains(point))
            || (showLeague && LeaguePanel.Contains(point))
            || (!showFinances && (tool == Tool.Train || tool == Tool.Orders || ShowsTransportPanel) && TrainPanel.Contains(point))
            || (!showFinances && HasBuildOptions && BuildOptions.Contains(point))
            || (ToolPanelShown && ToolPanel.Contains(point))
            || (ChatShown && ChatArea.Contains(point));

        private void ResetTrainPanel()
        {
            depot = null;
            train = null;
            addingOrders = false;
        }

        private void DrawTrainPanel()
        {
            if (tool != Tool.Train || showFinances) return;
            GUILayout.BeginArea(TrainPanel, GUI.skin.box);
            trainScroll = GUILayout.BeginScrollView(trainScroll);
            DrawDepot();

            var trains = new List<Train>();
            foreach (var other in simulation.Trains)
            {
                if (other.Owner == localCompany) trains.Add(other);
            }
            // Sold, perhaps by another player of the same company.
            if (train != null && !trains.Contains(train)) train = null;
            var names = new string[trains.Count];
            int selected = -1;
            for (int i = 0; i < trains.Count; i++)
            {
                names[i] = $"Train {trains[i].Number}";
                if (trains[i] == train) selected = i;
            }
            if (trains.Count > 0)
            {
                int picked = GUILayout.SelectionGrid(selected, names, 4);
                if (picked >= 0 && picked != selected)
                {
                    train = trains[picked];
                    addingOrders = false;
                    if (train.State == TrainState.InDepot) depot = train.Depot;
                }
            }
            if (train != null) DrawTrain();
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            foreach (var (command, done) in waiting) Do(command, done);
            waiting.Clear();
        }

        /// <summary>
        /// Changes to what the panel lists, made once it has been drawn: a list that changes
        /// halfway through upsets Unity's layout.
        /// </summary>
        private readonly List<(Command, System.Action<CommandResult>)> waiting = new List<(Command, System.Action<CommandResult>)>();

        private void Later(Command command, System.Action<CommandResult> done) => waiting.Add((command, done));

        private void DrawDepot()
        {
            if (!depot.HasValue || !simulation.IsDepot(depot.Value))
            {
                GUILayout.Label("Click a depot to buy a train.");
                return;
            }

            GUILayout.Label($"Depot, year {simulation.Calendar.Date.Year}");
            var engines = simulation.Settings.engines;
            var rail = simulation.Map.RailTypeAt(depot.Value);
            bool Fits(int i) => simulation.CanBuy(engines[i], localCompany) && RailTypes.Runs(engines[i].railType, rail);
            // The engine picked before may not run on this depot's rail.
            if (engine >= engines.Length || !Fits(engine))
            {
                engine = 0;
                while (engine < engines.Length - 1 && !Fits(engine)) engine++;
            }
            var order = new List<int>();
            for (int i = 0; i < engines.Length; i++) order.Add(i);
            order.Sort((a, b) => engines[a].year != engines[b].year ? engines[a].year - engines[b].year : a - b);
            foreach (int i in order)
            {
                if (!Fits(i)) continue;
                string mark = i == engine ? "> " : "";
                if (GUILayout.Button($"{mark}{engines[i].name}: {Money(simulation.Price(engines[i].price))}")) engine = i;
            }

            DrawConsist();

            var choice = engines[engine];
            if (GUILayout.Button($"Buy new train for {Money(simulation.TrainPrice(choice, consist))}"))
            {
                Do(new BuyTrainCommand(depot.Value, choice.name, consist), result =>
                {
                    message = result.Error ?? "Give the train orders, then start it.";
                    if (result.Ok) train = simulation.Trains[simulation.Trains.Count - 1];
                });
            }
            if (consist.Count > 0 && GUILayout.Button("Buy only these wagons"))
            {
                foreach (var id in consist) Later(new BuyWagonCommand(depot.Value, id), r => message = r.Error ?? "Left in the depot.");
            }
            DrawLooseWagons();
        }

        /// <summary>Whether a whole tail is taken off or sold, not just one vehicle.</summary>
        private bool wholeTail;

        /// <summary>The selected train, if it is one that can be changed here.</summary>
        private Train TrainHere => train != null && depot.HasValue && simulation.CanRearrange(train) && train.Depot.Equals(depot.Value) ? train : null;

        private void DrawLooseWagons()
        {
            var loose = simulation.LooseWagons(depot.Value);
            if (loose.Count == 0) return;
            var tile = depot.Value;
            var here = TrainHere;
            GUILayout.Label("Left in the depot:");
            for (int i = 0; i < loose.Count; i++)
            {
                int index = i;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{WagonName(loose[i].CargoId)}, worth {Money(simulation.LooseValue(loose[i]))}");
                if (here != null && GUILayout.Button("Add", GUILayout.Width(50))) Later(new AttachLooseCommand(here.Id, index), r => message = r.Error ?? "");
                if (GUILayout.Button("Sell", GUILayout.Width(50))) Later(new SellLooseCommand(tile, index), r => message = r.Error ?? "Sold.");
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            if (here != null && GUILayout.Button("Add all")) Later(new AttachLooseCommand(here.Id, 0, true), r => message = r.Error ?? "");
            if (GUILayout.Button("Sell all")) Later(new SellLooseCommand(tile, 0, true), r => message = r.Error ?? "Sold.");
            GUILayout.EndHorizontal();
        }

        /// <summary>The selected train's vehicles from the front, to move, take off, sell and add to.</summary>
        private void DrawArrange()
        {
            var shown = train;
            int id = shown.Id;
            GUILayout.Label($"Vehicles ({shown.Cars} of {simulation.MaxVehicles}), front first:");
            for (int i = 0; i < shown.Cars; i++)
            {
                int index = i;
                var wagon = i == 0 ? null : shown.Wagons[i - 1];
                string name = i == 0 ? shown.Engine.name : wagon.IsEngine ? wagon.Engine.name : WagonName(wagon.CargoId);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{i + 1}. {name}");
                if (GUILayout.Button("Up", GUILayout.Width(32)) && index > 0) Later(new MoveVehicleCommand(id, index, index - 1), r => message = r.Error ?? "");
                if (GUILayout.Button("Down", GUILayout.Width(48)) && index < shown.Cars - 1) Later(new MoveVehicleCommand(id, index, index + 1), r => message = r.Error ?? "");
                if (GUILayout.Button("Off", GUILayout.Width(36))) Later(new DetachVehiclesCommand(id, index, wholeTail), r => message = r.Error ?? "");
                if (GUILayout.Button("Sell", GUILayout.Width(40))) Later(new SellVehiclesOfTrainCommand(id, index, wholeTail), r => message = r.Error ?? "Sold.");
                GUILayout.EndHorizontal();
            }
            wholeTail = GUILayout.Toggle(wholeTail, "Off and Sell take all behind too");

            var kinds = new List<string> { "" };
            foreach (var type in simulation.Cargo.Content.cargo) kinds.Add(type.id);
            var names = new string[kinds.Count];
            for (int i = 0; i < kinds.Count; i++) names[i] = "+ " + WagonName(kinds[i]);
            GUILayout.Label("Buy onto this train:");
            int added = GUILayout.SelectionGrid(-1, names, 3);
            if (added >= 0) Later(new BuyWagonCommand(shown.Depot, kinds[added], id), r => message = r.Error ?? "");

            // The engine picked in the depot list above.
            var engines = simulation.Settings.engines;
            if (depot.HasValue && shown.Depot.Equals(depot.Value) && engine < engines.Length
                && GUILayout.Button($"+ {engines[engine].name}: {Money(simulation.Price(engines[engine].price))}"))
            {
                Later(new BuyExtraEngineCommand(id, engines[engine].name), r => message = r.Error ?? "");
            }

            foreach (var other in simulation.Trains)
            {
                if (other == shown || other.Owner != localCompany || !simulation.CanRearrange(other) || !other.Depot.Equals(shown.Depot)) continue;
                if (GUILayout.Button($"Join Train {other.Number} onto the end")) Later(new JoinTrainsCommand(id, other.Id), r => message = r.Error ?? "Joined.");
            }
        }

        private void DrawConsist()
        {
            var kinds = new List<string> { "" };
            foreach (var type in simulation.Cargo.Content.cargo) kinds.Add(type.id);
            // A game loaded from a save may not have every cargo that was picked before.
            consist.RemoveAll(id => !kinds.Contains(id));

            GUILayout.Label($"Add carriages and wagons ({consist.Count} of {simulation.Settings.maxCarriages}):");
            var names = new string[kinds.Count];
            for (int i = 0; i < kinds.Count; i++) names[i] = "+ " + WagonName(kinds[i]);
            int added = GUILayout.SelectionGrid(-1, names, 3);
            if (added >= 0 && consist.Count < simulation.Settings.maxCarriages) consist.Add(kinds[added]);

            GUILayout.Label(consist.Count == 0 ? "None yet." : Summary(consist));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Remove last") && consist.Count > 0) consist.RemoveAt(consist.Count - 1);
            if (GUILayout.Button("Clear")) consist.Clear();
            GUILayout.EndHorizontal();
        }

        private string WagonName(string cargoId) =>
            string.IsNullOrEmpty(cargoId) ? "Passengers" : simulation.Cargo.Content.Cargo(cargoId).name;

        /// <summary>For example "2 Passengers, 3 Coal".</summary>
        private string Summary(List<string> wagons)
        {
            var parts = new List<string>();
            foreach (var id in new List<string>(new HashSet<string>(wagons)))
            {
                parts.Add($"{wagons.FindAll(w => w == id).Count} {WagonName(id)}");
            }
            return string.Join(", ", parts);
        }

        /// <summary>What a train has aboard, one line for each kind of carriage or wagon.</summary>
        private void DrawLoads(Train train)
        {
            int seats = simulation.Seats(train);
            if (seats > 0) GUILayout.Label($"Passengers: {train.Passengers} of {seats}");
            foreach (var type in simulation.Cargo.Content.cargo)
            {
                int load = type.id == "mail" ? train.EngineMailLoad : 0, room = type.id == "mail" ? train.EngineMailRoom : 0;
                foreach (var wagon in train.Wagons)
                {
                    if (wagon.CargoId != type.id) continue;
                    load += wagon.Load;
                    room += simulation.WagonCapacity(wagon, train.RailType);
                }
                if (room > 0) GUILayout.Label($"{type.name}: {load} of {room}");
            }
        }

        /// <summary>The cargo that refitted cars will carry; an empty name is passengers.</summary>
        private string refitInto = "";

        private void DrawRefit()
        {
            var kinds = new List<string> { "" };
            foreach (var type in simulation.Cargo.Content.cargo) kinds.Add(type.id);
            var names = new string[kinds.Count];
            for (int i = 0; i < kinds.Count; i++) names[i] = WagonName(kinds[i]);
            GUILayout.Label("Refit into:");
            refitInto = kinds[GUILayout.SelectionGrid(Mathf.Max(0, kinds.IndexOf(refitInto)), names, 3)];

            var aboard = new List<string>();
            foreach (var wagon in train.Wagons)
            {
                if (!wagon.IsEngine && wagon.CargoId != refitInto && !aboard.Contains(wagon.CargoId)) aboard.Add(wagon.CargoId);
            }
            foreach (var from in aboard)
            {
                var wanted = new List<string>();
                foreach (var wagon in train.Wagons) wanted.Add(!wagon.IsEngine && wagon.CargoId == from ? refitInto : wagon.CargoId);
                if (GUILayout.Button($"Refit {WagonName(from)} cars for {Money(simulation.Price(simulation.TrainRefitPrice(train, wanted)))}"))
                {
                    Do(new RefitTrainCommand(train, wanted), r => message = r.Error ?? "Refitted.");
                }
            }
        }

        private void DrawTrain()
        {
            int more = -1;
            foreach (var _ in train.Engines) more++;
            string others = more > 0 ? $" and {more} more" : "";
            GUILayout.Label($"{train.Engine.name}{others}, {(train.BrokenDown ? "Broken down" : train.State.ToString())}, reliability {train.ReliabilityPercent}%");
            DrawLoads(train);
            if (simulation.CanRearrange(train)) DrawArrange();
            else GUILayout.Label("Stop it in a depot to change its engines and wagons.");
            if (train.State == TrainState.InDepot) DrawRefit();

            DrawOrderList(train, false);
            if (GUILayout.Button(addingOrders ? "Done adding orders" : "Add orders"))
            {
                addingOrders = !addingOrders;
                message = addingOrders ? "Click stations, rail depots or rail waypoints in order." : "";
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(train.Started ? "Stop" : "Start")) Do(new StartStopTrainCommand(train.Id), r => message = r.Error ?? "");
            if (GUILayout.Button("Go to depot")) Do(new SendToDepotCommand(train.Id), r => message = r.Error ?? "On its way.");
            if (GUILayout.Button("Sell")) Do(new SellTrainCommand(train.Id), r => message = r.Error ?? "Train sold.");
            GUILayout.EndHorizontal();
            if (train.State == TrainState.Waiting && GUILayout.Button("Ignore the signal"))
            {
                Do(new IgnoreSignalCommand(train.Id), r => message = r.Error ?? "Going on regardless.");
            }
        }

        private void ClickWithTrainTool(TileCoord tile)
        {
            if (addingOrders && train != null)
            {
                Do(new AddOrderCommand(train.Id, tile), r => message = r.Error ?? "Order added.");
                return;
            }
            if (simulation.IsDepot(tile)) depot = tile;
            foreach (var other in simulation.Trains)
            {
                if (other.State != TrainState.InDepot && other.Uses(tile)) train = other;
            }
        }
    }
}
