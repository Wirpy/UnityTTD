using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>The window for depots, trains and their orders, shown with the Train tool.</summary>
    public partial class GameRunner
    {
        private static readonly Rect TrainPanel = new Rect(320, 10, 340, 560);
        private TileCoord? depot;
        private Train train;
        private int engine;
        private int carriages = 2;
        private bool addingOrders;

        private bool OverUi(Vector2 point) => Panel.Contains(point)
            || (showFinances && FinancePanel.Area.Contains(point))
            || (tool == Tool.Train && !showFinances && TrainPanel.Contains(point))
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
            DrawDepot();

            var trains = simulation.Trains;
            var names = new string[trains.Count];
            int selected = -1;
            for (int i = 0; i < trains.Count; i++)
            {
                names[i] = $"Train {i + 1}";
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

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-") && carriages > 1) carriages--;
            GUILayout.Label($"{carriages} carriages");
            if (GUILayout.Button("+") && carriages < simulation.Settings.maxCarriages) carriages++;
            GUILayout.EndHorizontal();

            var choice = engines[Mathf.Min(engine, engines.Length - 1)];
            if (GUILayout.Button($"Buy for {simulation.TrainPrice(choice, carriages):N0}"))
            {
                var result = simulation.BuyTrain(depot.Value, choice, carriages);
                message = result.Error ?? "Give the train orders, then start it.";
                if (result.Ok) train = simulation.Trains[simulation.Trains.Count - 1];
            }
        }

        private void DrawTrain()
        {
            GUILayout.Label($"{train.Engine.name}, {train.State}, {train.Passengers} aboard");

            var orders = train.Orders.All;
            int remove = -1;
            for (int i = 0; i < orders.Count; i++)
            {
                var order = orders[i];
                var station = simulation.RailStationAt(order.Tile);
                string place = order.IsDepot ? "Depot" : station != null ? station.Town.Name : "(removed)";
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{(i == train.Orders.Index ? "> " : "")}{i + 1}. {place} {order.Tile}");
                if (!order.IsDepot && GUILayout.Button(order.FullLoad ? "Full load" : "Load")) order.FullLoad = !order.FullLoad;
                if (GUILayout.Button("x")) remove = i;
                GUILayout.EndHorizontal();
            }
            train.Orders.Remove(remove);

            if (GUILayout.Button(addingOrders ? "Done adding orders" : "Add orders"))
            {
                addingOrders = !addingOrders;
                message = addingOrders ? "Click stations or depots in order." : "";
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(train.Started ? "Stop" : "Start")) message = simulation.StartStopTrain(train).Error ?? "";
            if (GUILayout.Button("Go to depot")) message = simulation.SendToDepot(train).Error ?? "On its way.";
            if (GUILayout.Button("Sell"))
            {
                var result = simulation.SellTrain(train);
                message = result.Error ?? "Train sold.";
                if (result.Ok) train = null;
            }
            GUILayout.EndHorizontal();
        }

        private void ClickWithTrainTool(TileCoord tile)
        {
            if (addingOrders && train != null)
            {
                message = simulation.AddOrder(train, tile).Error ?? "Order added.";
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
