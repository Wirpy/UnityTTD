using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>One vehicle's window: a view of it, its figures, and what it can be told to do.</summary>
    public partial class GameRunner
    {
        private Vector3? PlaceOf(int id)
        {
            foreach (var vehicle in simulation.Vehicles)
            {
                if (IdOf(vehicle) == id) return world.PositionOf(vehicle);
            }
            return null;
        }

        /// <summary>Moves the cameras of the vehicle windows. Called each frame.</summary>
        private void UpdateVehicleViews()
        {
            foreach (var open in windows)
            {
                open.View?.Watch(open.Closed ? null : PlaceOf(open.Id));
            }
        }

        private void DrawVehicleInfo()
        {
            var vehicle = SubjectVehicle();
            if (vehicle == null)
            {
                GUILayout.Label(T("That vehicle is gone."));
                return;
            }
            bool mine = vehicle.Owner == localCompany;
            if (!mine) DrawOwner(vehicle.Owner);

            if (current.View == null)
            {
                current.View = new VehicleView(transform);
                current.View.Watch(world.PositionOf(vehicle));
            }
            var picture = GUILayoutUtility.GetRect(384f, 216f, GUILayout.ExpandWidth(false));
            if (world.PositionOf(vehicle).HasValue) GUI.DrawTexture(picture, current.View.Picture);
            else GUI.Box(picture, T("Out of sight in a depot"));

            GUILayout.BeginHorizontal();
            if (Small("Show")) ShowVehicle(vehicle);
            if (Small("Follow"))
            {
                var orbit = Orbit();
                int id = IdOf(vehicle);
                if (orbit != null) orbit.Follow(() => PlaceOf(id));
            }
            GUILayout.EndHorizontal();

            var facts = simulation.FactsOf(vehicle);
            if (facts.Model != "") GUILayout.Label(facts.Model);
            GUILayout.Label(Describe(vehicle));
            Figure("Age", $"{facts.AgeYears} {T("years")}");
            Figure("Reliability", $"{facts.Reliability}%");
            Figure("Top speed", Units.Speed(facts.TopSpeedKmh, playerOptions.speedUnit));
            if (vehicle is Train)
            {
                Figure("Power", Units.Power(facts.Horsepower, playerOptions.speedUnit));
                Figure("Weight", $"{facts.Weight} t");
            }
            Figure("Aboard", $"{facts.Load} / {facts.Capacity}");
            Figure("Running cost a year", Money(facts.RunningCostPerYear));
            Figure("Value", Money(facts.Value));
            Figure("Profit this year", Money(vehicle.ProfitThisYear));
            Figure("Profit last year", Money(vehicle.ProfitLastYear));
            if (vehicle is Train loaded) DrawLoads(loaded);
            // Another company's vehicle can be looked at, and no more.
            if (!mine) return;

            DrawVehicle(vehicle);
            if (vehicle is Train train)
            {
                GUILayout.BeginHorizontal();
                if (Small(train.Started ? "Stop" : "Start")) Do(new StartStopTrainCommand(train.Id), r => Report(r, ""));
                if (train.State != TrainState.InDepot && Small("Go to depot")) Do(new SendToDepotCommand(train.Id), r => Report(r, "On its way."));
                GUILayout.EndHorizontal();
            }
            else if (vehicle is Craft craft)
            {
                if (craft.State != CraftState.InDepot && Small("Go to depot")) Do(new SendCraftToDepotCommand(craft.Id), r => Report(r, "On its way."));
            }
            else if (vehicle is RoadVehicle road && road.Parked && Small("Start")) Do(new StartVehicleCommand(road.Id), r => Report(r, ""));
        }

        private void Figure(string name, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(T(name), GUILayout.Width(170f));
            GUILayout.Label(value);
            GUILayout.EndHorizontal();
        }

        private static OrbitCamera Orbit()
        {
            var view = Camera.main;
            return view != null ? view.GetComponent<OrbitCamera>() : null;
        }
    }
}
