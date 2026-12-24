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
            || (ToolPanelShown && ToolPanel.Contains(point));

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
                }
            }
            if (train != null) DrawTrain();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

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
            bool Fits(int i) => simulation.CanBuy(engines[i]) && RailTypes.Runs(engines[i].railType, rail);
            // The engine picked before may not run on this depot's rail.
            if (engine >= engines.Length || !Fits(engine))
            {
                engine = 0;
                while (engine < engines.Length - 1 && !Fits(engine)) engine++;
            }
            // Some climates have no engine for a kind of rail until years into the game.
            if (!Fits(engine))
            {
                GUILayout.Label("No engine is sold for this rail yet.");
                return;
            }

            for (int i = 0; i < engines.Length; i++)
            {
                if (!Fits(i)) continue;
                string mark = i == engine ? "> " : "";
                if (GUILayout.Button($"{mark}{engines[i].name}: {engines[i].price:N0}")) engine = i;
            }

            DrawConsist();

            var choice = engines[engine];
            if (GUILayout.Button($"Buy for {simulation.TrainPrice(choice, consist):N0}"))
            {
                Do(new BuyTrainCommand(depot.Value, choice.name, consist), result =>
                {
                    message = result.Error ?? "Give the train orders, then start it.";
                    if (result.Ok) train = simulation.Trains[simulation.Trains.Count - 1];
                });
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
        private void DrawLoads()
        {
            if (train.PassengerCarriages > 0)
            {
                GUILayout.Label($"Passengers: {train.Passengers} of {train.PassengerCarriages * simulation.Settings.carriageCapacity}");
            }
            foreach (var type in simulation.Cargo.Content.cargo)
            {
                int load = 0, room = 0;
                foreach (var wagon in train.Wagons)
                {
                    if (wagon.CargoId != type.id) continue;
                    load += wagon.Load;
                    room += simulation.WagonCapacity(wagon);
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
                if (wagon.CargoId != refitInto && !aboard.Contains(wagon.CargoId)) aboard.Add(wagon.CargoId);
            }
            foreach (var from in aboard)
            {
                var wanted = new List<string>();
                foreach (var wagon in train.Wagons) wanted.Add(wagon.CargoId == from ? refitInto : wagon.CargoId);
                if (GUILayout.Button($"Refit {WagonName(from)} cars for {simulation.TrainRefitPrice(train, wanted):N0}"))
                {
                    Do(new RefitTrainCommand(train, wanted), r => message = r.Error ?? "Refitted.");
                }
            }
        }

        private void DrawTrain()
        {
            GUILayout.Label($"{train.Engine.name}, {(train.BrokenDown ? "Broken down" : train.State.ToString())}, reliability {train.ReliabilityPercent}%");
            DrawLoads();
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
