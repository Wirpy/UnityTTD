using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// One vehicle's window, as in OpenTTD: a view that goes along with it, buttons down the side
    /// and a bar along the bottom that says what it does and starts or stops it. Its figures and
    /// what else can be changed are in a window of their own.
    /// </summary>
    public partial class GameRunner
    {
        private Vector3? PlaceOf(int id)
        {
            var vehicle = VehicleOf(id);
            return vehicle == null ? null : world.PositionOf(vehicle);
        }

        /// <summary>Where the depot is that a vehicle stands in, for its window to look at.</summary>
        private Vector3? DepotPlaceOf(int id)
        {
            var vehicle = VehicleOf(id);
            TileCoord tile;
            if (vehicle is Train train && train.State == TrainState.InDepot) tile = train.Depot;
            else if (vehicle is Craft craft && craft.State == CraftState.InDepot) tile = craft.Depot;
            else if (vehicle is RoadVehicle road && road.IsInDepot)
            {
                road.GetSegment(out var from, out var to, out var fraction);
                tile = fraction < 0.5f ? from : to;
            }
            else return null;
            var centre = new Vector3(tile.X + 0.5f, 0f, tile.Y + 0.5f);
            centre.y = world.GroundHeight(centre);
            return centre;
        }

        /// <summary>
        /// How far a vehicle's window stands from it, in tiles: near enough to see it well, and
        /// further from ships and aircraft, which are larger.
        /// </summary>
        private static float ViewFrom(IVehicle vehicle) => vehicle is Ship || vehicle is Aircraft ? 4.5f : 2.4f;

        /// <summary>Moves the cameras of the vehicle windows. Called each frame.</summary>
        private void UpdateVehicleViews()
        {
            foreach (var open in windows)
            {
                if (open.View == null || open.Kind == Window.ExtraView) continue;
                if (open.Kind == Window.Info) continue;
                open.View.Fit((int)(ViewRoom(open).width * uiScale), (int)(ViewRoom(open).height * uiScale));
                open.View.Watch(open.Closed || open.Rolled ? null : PlaceOf(open.Id) ?? DepotPlaceOf(open.Id), ViewFrom(VehicleOf(open.Id)));
            }
            UpdatePlaceViews();
            CollectPapers();
            UpdateExtraViews();
        }

        private static Rect ViewRoom(GameWindow open) =>
            new Rect(4f, CaptionHeight + 4f, open.Area.width - 8f - SideButton - 2f, open.Area.height - CaptionHeight - FootHeight - 10f);

        private void DrawVehicleView()
        {
            var vehicle = SubjectVehicle();
            var view = ViewRoom(current);
            if (vehicle == null)
            {
                GUI.Label(view, T("That vehicle is gone."));
                return;
            }
            if (current.View == null)
            {
                current.View = new VehicleView(transform);
                current.View.Watch(world.PositionOf(vehicle), ViewFrom(vehicle));
            }
            GUI.Box(view, GUIContent.none);
            var inner = new Rect(view.x + 1f, view.y + 1f, view.width - 2f, view.height - 2f);
            if (world.PositionOf(vehicle).HasValue || DepotPlaceOf(IdOf(vehicle)).HasValue) GUI.DrawTexture(inner, current.View.Picture);
            else DrawVehicleStrip(new Rect(inner.x + 8f, inner.center.y - 20f, inner.width - 16f, 40f), vehicle);
            if (renaming == vehicle) DrawVehicleNaming(vehicle, new Rect(inner.x, inner.y, inner.width, FootHeight - 2f));

            var bound = OrdersOf(vehicle).Current;
            if (bound != null && bound.Kind != OrderKind.Conditional && !bound.Nearest
                && GUI.Button(new Rect(view.xMax - 26f, view.y + 2f, 24f, 20f), new GUIContent("»", T("Show where it is heading")))) Look(bound.Tile);

            bool mine = vehicle.Owner == localCompany;
            var side = new Rect(view.xMax + 2f, view.y, SideButton, Mathf.Min(SideButton, Mathf.Floor(view.height / 6f)));
            var style = barButtons[(int)Tint.Grey];
            int id = IdOf(vehicle);
            bool Pressed(string icon, string name, bool on = false, bool can = true)
            {
                var was = GUI.enabled;
                GUI.enabled = was && can;
                bool pressed = IconButtonAt(side, icon, T(name), on, style);
                GUI.enabled = was;
                side.y += side.height;
                return pressed;
            }

            var orbit = Orbit();
            if (Pressed("locate", "Show on the map; with Ctrl, follow it"))
            {
                if (orbit != null && (Event.current.control || Event.current.command)) orbit.Follow(() => PlaceOf(id));
                else ShowVehicle(vehicle);
            }
            if (mine) DrawVehicleButtons(vehicle, Pressed);
            if (Pressed("details", "Details")) Open(Window.Details, id: id);

            var foot = new Rect(4f, view.yMax + 2f, current.Area.width - 8f - GripSize, FootHeight);
            string doing = DoingNow(vehicle);
            if (!mine)
            {
                GUI.Box(foot, $"{simulation.Companies[vehicle.Owner].Name}: {doing}", style);
                return;
            }
            if (GUI.Button(foot, new GUIContent("", T(Runs(vehicle) ? "Click to stop it" : "Click to start it")), style)) StartOrStop(vehicle);
            DrawFlag(new Rect(foot.x + 4f, foot.y, 16f, foot.height), Runs(vehicle));
            // In the middle of the bar, and red while it is stopped, as in OpenTTD.
            var words = new Rect(foot.x + 24f, foot.y + 3f, foot.width - 28f, foot.height - 3f);
            var centred = new GUIStyle(oneLine) { alignment = TextAnchor.UpperCenter };
            if (Runs(vehicle)) GUI.Label(words, doing, centred);
            else Shadowed(words, doing, StoppedColour, centred, false);
        }

        private delegate bool SideButtonDrawn(string icon, string name, bool on = false, bool can = true);

        private void DrawVehicleButtons(IVehicle vehicle, SideButtonDrawn pressed)
        {
            int id = IdOf(vehicle);
            bool inside = Inside(vehicle);
            var home = vehicle is Train ? "to_rail_depot" : vehicle is Ship ? "to_ship_depot" : vehicle is Aircraft ? "to_hangar" : "to_road_depot";
            // In a depot there is no need to be sent to one, so the button buys another instead.
            if (inside)
            {
                if (pressed("clone_" + IconEnd(vehicle.Kind), "Buy another like it; with Ctrl it shares the orders"))
                {
                    Do(new CloneVehicleCommand(vehicle, Event.current.control || Event.current.command), r => Report(r, "Cloned."));
                }
            }
            else if (pressed(home, "Send to a depot; with Ctrl, only for servicing", vehicle is RoadVehicle going && going.StoppingAtDepot)) SendHome(vehicle);

            if (vehicle is Train train)
            {
                if (!inside && pressed("turn", "Turn round")) Do(new TurnTrainCommand(id), r => Report(r, ""));
                if (pressed("ignore_signal", "Pass the signal it waits at", false, train.State == TrainState.Waiting))
                {
                    Do(new IgnoreSignalCommand(id), r => Report(r, "Going on regardless."));
                }
            }
            else if (vehicle is RoadVehicle road && !inside)
            {
                if (pressed("turn", "Turn round")) Do(new TurnRoadVehicleCommand(road), r => Report(r, ""));
            }
            if ((vehicle is Truck || inside) && pressed("refit", "Refit for another cargo")) Open(Window.Refit, id: id);
            if (pressed("orders", "Orders")) OpenOrders(vehicle);
        }

        /// <summary>What it is doing, in a few words.</summary>
        private string DoingNow(IVehicle vehicle)
        {
            if (vehicle is Aircraft { Crashed: true } || vehicle is Train { State: TrainState.Crashed }) return T("Crashed!");
            if (Inside(vehicle)) return T(Runs(vehicle) ? "Leaving the depot" : "Stopped in depot");
            if (!Runs(vehicle)) return T("Stopped");
            bool broken = vehicle is Train train ? train.BrokenDown : vehicle is Craft craft ? craft.BrokenDown : ((RoadVehicle)vehicle).BrokenDown;
            if (broken) return T("Broken down");
            if (vehicle is Train { State: TrainState.Waiting }) return T("Waiting for a free path");
            if (vehicle is Craft { State: CraftState.Lost }) return T("Lost");
            bool loading = vehicle is Train { State: TrainState.Loading } || vehicle is Craft { State: CraftState.AtStation }
                || vehicle is RoadVehicle { AtStop: true };
            if (loading) return T("Loading and unloading");
            bool home = vehicle is Train { OnWayToDepot: true } || vehicle is Craft { HeadingToDepot: { } }
                || vehicle is RoadVehicle road && (road.StoppingAtDepot || road.GoingToDepot);
            if (home) return T("Heading for a depot");
            var order = OrdersOf(vehicle).Current;
            if (order == null) return T("No orders");
            return order.Kind == OrderKind.Conditional ? T("On its way") : $"{T("Heading for")} {PlaceName(vehicle, order)}";
        }

        /// <summary>The figures of a vehicle, and whatever is changed too seldom for a button of its own.</summary>
        private void DrawDetails()
        {
            var vehicle = SubjectVehicle();
            if (vehicle == null)
            {
                GUILayout.Label(T("That vehicle is gone."));
                return;
            }
            var facts = simulation.FactsOf(vehicle);
            DrawVehicleStrip(GUILayoutUtility.GetRect(10f, 40f, GUILayout.ExpandWidth(true)), vehicle);
            if (facts.Model != "") GUILayout.Label(ModelName(facts.Model));
            Figure("Age", $"{facts.AgeYears} {T("years")}");
            Figure("Reliability", $"{facts.Reliability}%");
            Figure("Top speed", Units.Speed(facts.TopSpeedKmh, playerOptions.speedUnit));
            if (vehicle is Train)
            {
                Figure("Power", Units.Power(facts.Horsepower, playerOptions.speedUnit));
                Figure("Weight", Units.Weight(facts.Weight, playerOptions.weightUnit));
            }
            Figure("Aboard", $"{facts.Load} / {facts.Capacity}");
            Figure("Running cost a year", Money(facts.RunningCostPerYear));
            Figure("Value", Money(facts.Value));
            Figure("Profit this year", Money(vehicle.ProfitThisYear));
            Figure("Profit last year", Money(vehicle.ProfitLastYear));
            if (vehicle is Train loaded) DrawLoads(loaded);
            if (Small("Sound horn")) Honk(vehicle);
            // Another company's vehicle can be looked at, and no more.
            if (vehicle.Owner != localCompany) return;

            DrawNameAndService(vehicle);
            var group = simulation.Group(vehicle.GroupId);
            GUILayout.BeginHorizontal();
            if (Small("Move to next group")) Do(new SetGroupCommand(vehicle, NextGroup(vehicle)), r => Report(r, "Moved."));
            GUILayout.Label(group != null ? group.Name : T("In no group"));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (Small("Clone")) Do(new CloneVehicleCommand(vehicle), r => Report(r, "Cloned."));
            if (Small("Clone sharing orders")) Do(new CloneVehicleCommand(vehicle, true), r => Report(r, "Cloned."));
            if (Small("Sell")) Do(new SellVehicleCommand(vehicle), r => Report(r, "Sold, or on its way to be."));
            GUILayout.EndHorizontal();
        }

        private void DrawRefitWindow()
        {
            var vehicle = SubjectVehicle();
            if (vehicle == null || vehicle.Owner != localCompany) GUILayout.Label(T("That vehicle is gone."));
            else if (vehicle is Train train) DrawTrainRefit(train);
            else DrawRefit(vehicle);
        }

        private void Figure(string name, string value) => FigureRow(T(name), value);

        /// <summary>The name field over the view while a vehicle is being renamed from its title.</summary>
        private void DrawVehicleNaming(IVehicle vehicle, Rect area)
        {
            const float button = 62f;
            newName = TextBoxAt(new Rect(area.x, area.y, area.width - 2f * button - 4f, area.height), "text vehicle " + current.Serial,
                newName, Simulation.MaxVehicleName);
            var style = barButtons[(int)Tint.Grey];
            if (GUI.Button(new Rect(area.xMax - 2f * button - 2f, area.y, button, area.height), T("Save name"), style))
            {
                Do(new RenameVehicleCommand(vehicle, newName), r => Report(r, "Renamed."));
                renaming = null;
            }
            if (GUI.Button(new Rect(area.xMax - button, area.y, button, area.height), T("Cancel"), style)) renaming = null;
        }

        private static OrbitCamera Orbit()
        {
            var view = Camera.main;
            return view != null ? view.GetComponent<OrbitCamera>() : null;
        }
    }
}
