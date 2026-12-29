using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>What trains have aboard, and refitting them.</summary>
    public partial class GameRunner
    {
        private bool OverUi(Vector2 point) => OverBars(point) || OverWindows(point) || OverPaper(point) || (ChatShown && ChatArea.Contains(point));

        private void SendWaiting()
        {
            foreach (var (command, done) in waiting) Do(command, done);
            waiting.Clear();
        }

        /// <summary>
        /// Changes to what the panel lists, made once it has been drawn: a list that changes
        /// halfway through upsets Unity's layout.
        /// </summary>
        private readonly List<(Command, System.Action<CommandResult>)> waiting = new List<(Command, System.Action<CommandResult>)>();

        private void Later(Command command, System.Action<CommandResult> done) => waiting.Add((command, done));

        private string WagonName(string cargoId) =>
            string.IsNullOrEmpty(cargoId) ? "Passengers" : simulation.Cargo.Content.Cargo(cargoId).name;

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

        private void DrawTrainRefit(Train train)
        {
            if (train.State != TrainState.InDepot)
            {
                GUILayout.Label(T("A train is refitted in a depot."));
                return;
            }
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
    }
}
