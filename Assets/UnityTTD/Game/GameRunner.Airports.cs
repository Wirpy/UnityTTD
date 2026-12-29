using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Closing an airport to incoming aircraft, from its station or hangar window.</summary>
    public partial class GameRunner
    {
        private void DrawAirportClosure(Station station)
        {
            if (!(station is Airport airport) || airport.Owner != localCompany) return;
            if (airport.Closed) GUILayout.Label("Closed: aircraft coming here circle until it opens.");
            if (Small(airport.Closed ? "Open airport" : "Close airport")) ToggleClosed(airport);
        }

        /// <summary>The same button for the hangar window, which is laid out by hand.</summary>
        private void DrawAirportClosureAt(Rect area, Airport airport)
        {
            string words = airport.Closed ? "Open airport (now closed to landing)" : "Close airport";
            if (GUI.Button(area, T(words), barButtons[(int)Tint.Grey])) ToggleClosed(airport);
        }

        private void ToggleClosed(Airport airport) =>
            Do(new SetAirportClosedCommand(airport.Corner, !airport.Closed), r => Report(r, ""));
    }
}
