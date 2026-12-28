using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Fitting a vehicle for another cargo.</summary>
    public partial class GameRunner
    {
        private void DrawRefit(IVehicle vehicle)
        {
            if (vehicle is Craft craft) DrawCraftRefit(craft);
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

        /// <summary>A ship or aircraft is refitted while it stands in its depot or hangar.</summary>
        private void DrawCraftRefit(Craft craft)
        {
            if (craft.State != CraftState.InDepot) return;
            int shown = 0;
            foreach (var cargo in simulation.RefitOptions(craft))
            {
                // Three to a row.
                if (shown % 3 == 0)
                {
                    if (shown > 0) GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
                shown++;
                var name = cargo.Length == 0 ? "passengers" : simulation.Cargo.Content.Cargo(cargo).name.ToLowerInvariant();
                if (Small($"Refit to {name}")) Do(new RefitCraftCommand(craft.Id, cargo), r => Report(r, "Refitted."));
            }
            if (shown > 0) GUILayout.EndHorizontal();
        }
    }
}
