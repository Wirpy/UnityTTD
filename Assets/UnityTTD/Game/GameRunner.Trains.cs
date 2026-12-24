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
            || (tool == Tool.Train && !showFinances && TrainPanel.Contains(point));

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
            for (int i = 0; i < engines.Length; i++)
            {
                if (!simulation.CanBuy(engines[i])) continue;
                string mark = i == engine ? "> " : "";
                if (GUILayout.Button($"{mark}{engines[i].name}: {engines[i].price:N0}")) engine = i;
            }

            DrawConsist();

            var choice = engines[Mathf.Min(engine, engines.Length - 1)];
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

        private void DrawTrain()
        {
            GUILayout.Label($"{train.Engine.name}, {train.State}");
            DrawLoads();

            var orders = train.Orders.All;
            int remove = -1;
            for (int i = 0; i < orders.Count; i++)
            {
                var order = orders[i];
                var station = simulation.RailStationAt(order.Tile);
                string place = order.IsDepot ? "Depot" : station != null ? station.Town.Name : "(removed)";
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{(i == train.Orders.Index ? "> " : "")}{i + 1}. {place} {order.Tile}");
                if (!order.IsDepot && GUILayout.Button(order.FullLoad ? "Full load" : "Load")) Do(new SetOrderLoadCommand(train.Id, i, order.FullLoad ? LoadChoice.IfPossible : LoadChoice.Full));
                if (GUILayout.Button("x")) remove = i;
                GUILayout.EndHorizontal();
            }
            if (remove >= 0) Do(new RemoveOrderCommand(train.Id, remove));

            if (GUILayout.Button(addingOrders ? "Done adding orders" : "Add orders"))
            {
                addingOrders = !addingOrders;
                message = addingOrders ? "Click stations or depots in order." : "";
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(train.Started ? "Stop" : "Start")) Do(new StartStopTrainCommand(train.Id), r => message = r.Error ?? "");
            if (GUILayout.Button("Go to depot")) Do(new SendToDepotCommand(train.Id), r => message = r.Error ?? "On its way.");
            if (GUILayout.Button("Sell")) Do(new SellTrainCommand(train.Id), r => message = r.Error ?? "Train sold.");
            GUILayout.EndHorizontal();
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
