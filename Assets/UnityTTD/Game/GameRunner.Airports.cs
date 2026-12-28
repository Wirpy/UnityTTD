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
            if (Small(airport.Closed ? "Open airport" : "Close airport"))
            {
                Do(new SetAirportClosedCommand(airport.Corner, !airport.Closed), r => Report(r, ""));
            }
        }
    }
}
