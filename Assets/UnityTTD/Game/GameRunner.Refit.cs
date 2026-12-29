using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Fitting a vehicle for another cargo.</summary>
    public partial class GameRunner
    {
        private void DrawRefit(IVehicle vehicle)
        {
            if (!(vehicle is Truck truck)) return;
            int shown = 0;
            foreach (var cargo in simulation.RefitOptions(truck))
            {
                if (shown == 0) GUILayout.Label($"Refitting costs {Money(simulation.TruckRefitPrice)}, paid at the depot.");
                // Three to a row.
                if (shown % 3 == 0)
                {
                    if (shown > 0) GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
                shown++;
                var name = simulation.Cargo.Content.Cargo(cargo).name.ToLowerInvariant();
                if (Small($"Refit to {name}")) Do(new RefitTruckCommand(truck, cargo), r => Report(r, "It will change at the depot."));
            }
            if (shown > 0) GUILayout.EndHorizontal();
        }
    }
}
