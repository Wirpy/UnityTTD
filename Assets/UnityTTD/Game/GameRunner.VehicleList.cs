using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The lists of a company's vehicles, as in OpenTTD: a picture of each with its profits, how
    /// they are sorted and grouped above, and what to do with all of them below.
    /// </summary>
    public partial class GameRunner
    {
        private static readonly string[] VehicleSorts = { "Number", "Profit this year", "Profit last year", "Age", "Reliability", "Value", "Top speed", "Name", "Capacity", "Aboard", "Running cost", "Shared orders", "Model", "Remaining lifetime", "Timetable delay", "Length" };

        private const int LengthSort = 15;

        /// <summary>The id of the group being given another name, or 0.</summary>
        private int renamingGroup;

        /// <summary>The road vehicles share a window; every other kind has its own.</summary>
        private static int ListId(VehicleKind kind) => IsRoad(kind) ? 0 : (int)kind + 1;

        private void ShowVehicleList(VehicleKind kind)
        {
            // Buses stand for all road vehicles.
            if (IsRoad(kind)) kind = VehicleKind.Bus;
            Open(Window.Vehicles, id: ListId(kind));
            var list = Find(Window.Vehicles, id: ListId(kind));
            if (list == null || list.ListKind == kind) return;
            list.ListKind = kind;
            list.ListGroup = 0;
            list.Listed = null;
        }

        private void DrawVehicles()
        {
            var list = current;
            var style = barButtons[(int)Tint.Grey];
            float left = 4f, width = list.Area.width - 8f, y = CaptionHeight + 4f;
            const float line = 22f;
            var group = listGroup <= 0 ? null : simulation.Group(listGroup);
            if (group == null && listGroup > 0) listGroup = 0;
            var order = new Rect(left, y, 24f, line);
            if (GUI.Button(order, list.Descending ? "▼" : "▲", style)) list.Descending = !list.Descending;
            var sorts = new Rect(order.xMax, y, (width - 24f) / 3f, line);
            if (GUI.Button(sorts, T(VehicleSorts[Mathf.Clamp(list.Sort, 0, VehicleSorts.Length - 1)]), style))
            {
                var items = new List<Choosable>();
                for (int i = 0; i < VehicleSorts.Length; i++)
                {
                    // Only trains differ in length.
                    if (i == LengthSort && list.ListKind != VehicleKind.Train) continue;
                    int which = i;
                    items.Add(Item(VehicleSorts[i], () => list.Sort = which, list.Sort == i));
                }
                DropHere("sort", sorts, items.ToArray());
            }
            var cargoes = new Rect(sorts.xMax, y, sorts.width, line);
            if (GUI.Button(cargoes, ListCargo(list.Cargo), style))
            {
                var items = new List<Choosable>();
                foreach (var id in CargoChoices())
                {
                    var which = id;
                    items.Add(Item(ListCargo(which), () => list.Cargo = which, list.Cargo == which));
                }
                DropHere("cargo", cargoes, items.ToArray());
            }
            var groups = new Rect(cargoes.xMax, y, left + width - cargoes.xMax, line);
            if (GUI.Button(groups, group != null ? group.Name : T(listGroup < 0 ? "Ungrouped" : "All groups"), style))
            {
                var items = new List<Choosable>
                {
                    Item("All groups", () => list.ListGroup = 0, list.ListGroup == 0),
                    Item("Ungrouped", () => list.ListGroup = -1, list.ListGroup < 0),
                };
                AddGroupItems(items, list, 0, "");
                DropHere("groups", groups, items.ToArray());
            }
            y += line;

            if (group != null && renamingGroup == group.Id)
            {
                bool enter = EnterIn("text group");
                groupName = TextBoxAt(new Rect(left, y + 1f, width - 90f, line - 2f), "text group", groupName, 30);
                if (GUI.Button(new Rect(left + width - 90f, y, 90f, line), T("Save name"), style) | enter)
                {
                    Do(new RenameGroupCommand(group.Id, groupName), r => Report(r, "Renamed."));
                    renamingGroup = 0;
                }
            }
            else
            {
                GUI.Label(new Rect(left + 2f, y + 2f, 44f, line), T("Filter"));
                list.Filter = TextBoxAt(new Rect(left + 46f, y + 1f, width - 46f, line - 2f), "text filter " + list.Serial, list.Filter, 30);
            }
            y += line;
            if (list.Listed != null)
            {
                double now = 0, before = 0;
                foreach (var one in list.Listed)
                {
                    now += one.ProfitThisYear;
                    before += one.ProfitLastYear;
                }
                GUI.Label(new Rect(left + 2f, y, width - 4f, line), $"{list.Listed.Count}: {T("Profit this year")} {Money(now)} ({T("last year")}: {Money(before)})", oneLine);
            }
            y += line;

            if (Event.current.type == EventType.Layout || list.Listed == null) list.Listed = VehiclesListed();
            var view = new Rect(left, y, width, list.Area.height - y - FootHeight - 6f);
            DrawVehicleRows(list.Listed, view);
            DrawVehicleListFoot(list, new Rect(left, view.yMax + 2f, width - GripSize, FootHeight));
        }

        /// <summary>The groups inside this one, each followed by its own, set further in.</summary>
        private void AddGroupItems(List<Choosable> items, GameWindow list, int parent, string indent)
        {
            foreach (var one in simulation.Groups)
            {
                if (!Simulation.SameFleet(one.Kind, list.ListKind) || one.Owner != localCompany || one.ParentId != parent) continue;
                int id = one.Id;
                items.Add(Item(indent + one.Name, () => list.ListGroup = id, id == list.ListGroup));
                AddGroupItems(items, list, id, indent + "    ");
            }
        }

        /// <summary>The vehicles that the group and filter leave, in order.</summary>
        private List<IVehicle> VehiclesListed()
        {
            var listed = new List<IVehicle>();
            foreach (var vehicle in simulation.Vehicles)
            {
                if (vehicle.Owner == localCompany && Simulation.SameFleet(vehicle.Kind, listKind) && (listGroup == 0 || (listGroup < 0 ? vehicle.GroupId == 0 : simulation.InGroup(vehicle, listGroup)))
                    && (current.Cargo == "" || Carries(vehicle, current.Cargo))
                    && (current.CallingAt == null || CallsAt(vehicle, current.CallingAt.Value))) listed.Add(vehicle);
            }
            int sort = current.Sort;
            return Listing.Apply(listed, v => $"{T(v.Kind.ToString())} {v.Number} {v.Name} {Describe(v)}", current.Filter, v =>
            {
                switch (sort)
                {
                    case 1: return v.ProfitThisYear;
                    case 2: return v.ProfitLastYear;
                    case 3: return simulation.FactsOf(v).AgeYears;
                    case 4: return simulation.FactsOf(v).Reliability;
                    case 5: return simulation.FactsOf(v).Value;
                    case 6: return simulation.FactsOf(v).TopSpeedKmh;
                    case 7: return Titled(v);
                    case 8: return simulation.FactsOf(v).Capacity;
                    case 9: return simulation.FactsOf(v).Load;
                    case 10: return simulation.FactsOf(v).RunningCostPerYear;
                    case 11: return SharedWith(v);
                    case 12: return simulation.FactsOf(v).Model;
                    case 13: return simulation.LifeDaysLeft(v);
                    case 14: return OrdersOf(v).LateSeconds;
                    case LengthSort: return v is Train train ? train.Length : 0f;
                    default: return v.Number;
                }
            }, current.Descending);
        }

        private void DrawVehicleRows(List<IVehicle> listed, Rect view)
        {
            GUI.Box(view, GUIContent.none);
            if (listed.Count == 0)
            {
                GUI.Label(new Rect(view.x + 6f, view.y + 4f, view.width - 12f, 24f), T("None yet."));
                return;
            }
            float picture = listKind == VehicleKind.Aircraft ? 36f : listKind == VehicleKind.Ship ? 28f : 20f;
            float row = picture + 34f, across = view.width - 18f;
            DragToGroup(listed, view, row);
            current.Scroll = GUI.BeginScrollView(view, current.Scroll, new Rect(0f, 0f, across, listed.Count * row));
            // Only those in sight are drawn, as there can be thousands.
            int first = Mathf.Max(0, (int)(current.Scroll.y / row)), last = Mathf.Min(listed.Count - 1, (int)((current.Scroll.y + view.height) / row));
            for (int i = first; i <= last; i++)
            {
                var vehicle = listed[i];
                var area = new Rect(0f, i * row, across, row);
                var flag = new Rect(2f, area.y + 2f, 18f, 20f);
                // The flag starts and stops it, and lies over the row that opens it.
                if (GUI.Button(flag, new GUIContent("", T("Start or stop")), GUIStyle.none)) StartOrStop(vehicle);
                if (GUI.Button(area, GUIContent.none, shopRow)) ClickVehicle(vehicle);
                if (Event.current.type != EventType.Repaint) continue;
                DrawFlag(flag, Runs(vehicle));
                // As in OpenTTD, the number is blue in a depot and red in the last year of its life.
                var number = new Rect(22f, area.y + 2f, 40f, 20f);
                if (Inside(vehicle)) Shadowed(number, vehicle.Number.ToString(), new Color(0.45f, 0.65f, 1f), oneLine, false);
                else if (simulation.LifeDaysLeft(vehicle) < 366f) Shadowed(number, vehicle.Number.ToString(), StoppedColour, oneLine, false);
                else GUI.Label(number, vehicle.Number.ToString(), oneLine);
                var strip = new Rect(62f, area.y + 2f, across - 66f, picture);
                DrawVehicleStrip(strip, vehicle);
                // Held down, Ctrl and Shift show what each part carries.
                if (Event.current.shift && CtrlHeld) DrawCargoOverlay(strip, vehicle);
                // A vehicle with no name of its own shows its group's, as in OpenTTD.
                var member = vehicle.Name == null && vehicle.GroupId != 0 ? simulation.Group(vehicle.GroupId) : null;
                string name = vehicle.Name != null ? vehicle.Name + ", " : member != null ? member.Name + ", " : "";
                if (current.Sort == 11 && SharedWith(vehicle) != IdOf(vehicle)) name = $"{T("Shares orders")}, {name}";
                GUI.Label(new Rect(22f, area.y + picture + 2f, across - 24f, 18f), name + Describe(vehicle), oneLine);
                GUI.Label(new Rect(22f, area.y + picture + 16f, across - 24f, 18f),
                    $"{T("Profit this year")}: {Money(vehicle.ProfitThisYear)} ({T("last year")}: {Money(vehicle.ProfitLastYear)})", oneLine);
            }
            GUI.EndScrollView();
            DrawGroupTargets(view);
        }

        /// <summary>The picture of each part's cargo, over that part.</summary>
        private void DrawCargoOverlay(Rect strip, IVehicle vehicle)
        {
            if (!HasIcons) return;
            var pictures = PicturesOf(vehicle);
            float x = strip.x;
            for (int i = 0; i < pictures.Count && x < strip.xMax; i++)
            {
                float width = PictureSize(pictures[i]).x;
                string cargo = CargoOfPart(vehicle, i);
                if (cargo != null) DrawIcon(new Rect(x + width / 2f - 9f, strip.center.y - 8f, 18f, 16f), "cargo_" + cargo);
                x += width + 1f;
            }
        }

        private static string CargoOfPart(IVehicle vehicle, int part)
        {
            if (vehicle is Truck truck) return truck.CargoId;
            if (vehicle is Craft craft) return craft.CargoId ?? PeopleCargo;
            if (!(vehicle is Train train)) return PeopleCargo;
            // The first picture is the leading engine's.
            if (part == 0 || train.Wagons[part - 1].IsEngine) return null;
            var wagon = train.Wagons[part - 1];
            return wagon.IsCarriage ? PeopleCargo : wagon.CargoId;
        }

        private void DrawVehicleListFoot(GameWindow list, Rect area)
        {
            var style = barButtons[(int)Tint.Grey];
            const float flag = 24f;
            float part = Mathf.Floor((area.width - 2f * flag) / 2f);
            if (GUI.Button(new Rect(area.x, area.y, part, area.height), T("Available vehicles"), style))
            {
                OpenShop(listKind == VehicleKind.Train ? DepotKind.Rail : listKind == VehicleKind.Tram ? DepotKind.Tram : listKind == VehicleKind.Ship ? DepotKind.Ship
                    : listKind == VehicleKind.Aircraft ? DepotKind.Hangar : DepotKind.Road, null);
            }
            var manage = new Rect(area.x + part, area.y, part, area.height);
            if (GUI.Button(manage, T("Manage list"), style)) DropHere("manage", manage, ManageItems(list).ToArray());
            var stop = new Rect(manage.xMax, area.y, flag, area.height);
            if (IconButtonAt(stop, "stopped", T("Stop all"), false, style)) SetRunning(list.Listed, false);
            var start = new Rect(stop.xMax, area.y, flag, area.height);
            if (IconButtonAt(start, "running", T("Start all"), false, style)) SetRunning(list.Listed, true);
        }

        private List<Choosable> ManageItems(GameWindow list)
        {
            var kind = list.ListKind;
            var listed = list.Listed;
            var items = new List<Choosable>();
            // A station's list takes orders for those in it, but is no fleet or group to change.
            bool station = list.CallingAt.HasValue;
            if (kind != VehicleKind.Tram && !station) items.Add(Item("Replace vehicles", () => OpenReplace(kind, list.ListGroup)));
            items.Add(Item("All to depot", () => SendAllHome(listed)));
            items.Add(Item("All for servicing", () =>
            {
                foreach (var vehicle in listed)
                {
                    if (!Inside(vehicle)) Do(new SendToServiceCommand(Simulation.VehicleId(vehicle)), r => Report(r, "On their way."));
                }
            }));
            if (station) return items;
            items.Add(Item("Renew old vehicles", () => Do(new SetRuleCommand(GameRule.Autorenew, MyCompany.Autorenew ? 0 : 1)), MyCompany.Autorenew));
            items.Add(Item("New group", () => Do(new CreateGroupCommand(kind), r => Report(r, "Group made."))));
            int group = list.ListGroup;
            foreach (var one in simulation.Groups)
            {
                if (!Simulation.SameFleet(one.Kind, kind) || one.Owner != localCompany || one.Id == group) continue;
                int to = one.Id;
                items.Add(Item($"{T("Put all listed in")} {one.Name}", () =>
                {
                    foreach (var vehicle in listed) Do(new SetGroupCommand(vehicle, to), r => Report(r, "Moved."));
                }));
            }
            if (group == 0) return items;
            items.Add(Item("New group inside", () => Do(new CreateGroupCommand(kind, null, group), r => Report(r, "Group made."))));
            items.Add(Item("Rename group", () =>
            {
                renamingGroup = group;
                groupName = simulation.Group(group)?.Name ?? "";
            }));
            items.Add(Item("Delete group", () =>
            {
                Do(new DeleteGroupCommand(group), r => Report(r, "Group deleted."));
                list.ListGroup = 0;
            }));
            return items;
        }

        private void SendAllHome(List<IVehicle> listed)
        {
            foreach (var vehicle in listed)
            {
                if (Inside(vehicle)) continue;
                // Asked again, a road vehicle on its way there would turn back to its orders.
                if (vehicle is RoadVehicle road && (road.StoppingAtDepot || road.GoingToDepot)) continue;
                if (vehicle is Train train) Do(new SendToDepotCommand(train.Id), r => Report(r, "On their way."));
                else if (vehicle is Craft craft) Do(new SendCraftToDepotCommand(craft.Id), r => Report(r, "On their way."));
                else Do(new SendRoadVehicleToDepotCommand((RoadVehicle)vehicle), r => Report(r, "On their way."));
            }
        }

        private void SetRunning(List<IVehicle> listed, bool running)
        {
            foreach (var vehicle in listed)
            {
                if (Runs(vehicle) == running || (vehicle is RoadVehicle road && road.GoingToDepot)) continue;
                Command command = vehicle is Train train ? new StartStopTrainCommand(train.Id)
                    : vehicle is Craft craft ? new StartStopCraftCommand(craft.Id) : (Command)new StartStopRoadVehicleCommand((RoadVehicle)vehicle);
                Do(command, r => Report(r, running ? "Started." : "Stopped."));
            }
        }
    }
}
