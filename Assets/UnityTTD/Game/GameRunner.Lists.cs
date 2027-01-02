using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// What vehicle lists and order windows can do besides: which vehicles call somewhere, cargoes,
    /// dragging, shared orders, looking into a rival, and pictures of places.
    /// </summary>
    public partial class GameRunner
    {
        // Which vehicles call at a place.

        private bool CallsAt(IVehicle vehicle, TileCoord tile)
        {
            var station = simulation.StationAt(tile);
            var stop = simulation.TruckStopAt(tile);
            var place = simulation.PlaceNameAt(tile);
            foreach (var order in OrdersOf(vehicle).All)
            {
                if (order.Kind == OrderKind.Conditional || order.Nearest) continue;
                if (order.Tile.Equals(tile)) return true;
                if (station != null && !(vehicle is Truck) && simulation.StationAt(order.Tile) == station) return true;
                if (stop != null && vehicle is Truck && simulation.TruckStopAt(order.Tile) == stop) return true;
                if (place != null && simulation.PlaceNameAt(order.Tile) == place) return true;
            }
            return false;
        }

        private List<IVehicle> Callers(TileCoord tile) => simulation.Vehicles.Where(v => v.Owner == localCompany && CallsAt(v, tile)).ToList();

        private void DrawCallers(TileCoord tile)
        {
            bool open = current.Callers;
            if (Small(open ? "Hide vehicles" : "Vehicles calling here")) current.Callers = !open;
            if (!open) return;
            var calling = Callers(tile);
            if (calling.Count == 0) GUILayout.Label(T("None yet."));
            foreach (var vehicle in calling)
            {
                if (GUILayout.Button($"{Titled(vehicle)}: {DoingNow(vehicle)}")) ClickVehicle(vehicle);
            }
        }

        /// <summary>
        /// A button for each kind of vehicle a station can take, which lists those with it in their
        /// orders, as in OpenTTD.
        /// </summary>
        private void DrawCallerButtons(TileCoord tile, int owner)
        {
            if (owner != localCompany) return;
            var has = simulation.StationOffers(tile).Has;
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("Vehicles calling here"), GUILayout.ExpandWidth(false));
            if ((has & Facilities.Train) != 0 && Small("Trains")) ShowCallerList(VehicleKind.Train, tile);
            if ((has & (Facilities.BusStop | Facilities.TruckStop)) != 0 && Small("Road vehicles")) ShowCallerList(VehicleKind.Bus, tile);
            if ((has & Facilities.Dock) != 0 && Small("Ships")) ShowCallerList(VehicleKind.Ship, tile);
            if ((has & Facilities.Airport) != 0 && Small("Aircraft")) ShowCallerList(VehicleKind.Aircraft, tile);
            GUILayout.EndHorizontal();
        }

        private void ShowCallerList(VehicleKind kind, TileCoord tile)
        {
            Open(Window.Vehicles, tile: tile, id: ListId(kind));
            var list = Find(Window.Vehicles, tile: tile, id: ListId(kind));
            if (list == null || list.CallingAt.HasValue) return;
            list.CallingAt = tile;
            list.ListKind = kind;
        }

        /// <summary>Whose vehicles a list is of: a station's callers, or the company's.</summary>
        private string ListOwner(GameWindow list)
        {
            if (!list.CallingAt.HasValue) return MyCompany.Name;
            var tile = list.CallingAt.Value;
            var station = simulation.StationAt(tile);
            if (station != null) return simulation.StationName(station);
            var stop = simulation.TruckStopAt(tile);
            return stop != null ? simulation.TruckStopName(stop) : MyCompany.Name;
        }

        private void DropCallers(TileCoord tile, Rect under)
        {
            var items = Callers(tile).Take(30).Select(v => Item(Titled(v), () => OpenInfo(Subject.Vehicle, default, IdOf(v)))).ToList();
            if (items.Count == 0) items.Add(Item("None yet.", () => { }));
            DropHere("callers", under, items.ToArray());
        }

        private void DrawSharers(IHasOrders follower)
        {
            bool open = current.Callers;
            if (Small(open ? "Hide vehicles" : "Vehicles sharing these orders")) current.Callers = !open;
            if (!open) return;
            foreach (var one in simulation.Sharing(follower))
            {
                var vehicle = (IVehicle)one;
                if (GUILayout.Button($"{Titled(vehicle)}: {DoingNow(vehicle)}")) ClickVehicle(vehicle);
            }
        }

        /// <summary>The lowest id among those sharing its orders, which puts them side by side in a list.</summary>
        private int SharedWith(IVehicle vehicle)
        {
            int lowest = IdOf(vehicle);
            foreach (var other in simulation.Sharing((IHasOrders)vehicle)) lowest = Math.Min(lowest, IdOf((IVehicle)other));
            return lowest;
        }

        // Cargo.

        private const string PeopleCargo = "passengers";

        private bool Carries(IVehicle vehicle, string cargoId)
        {
            bool people = cargoId == PeopleCargo;
            if (vehicle is Truck truck) return truck.CargoId == cargoId;
            if (vehicle is Craft craft) return people ? craft.CargoId == null : craft.CargoId == cargoId;
            if (vehicle is Train train) return train.Wagons.Any(w => people ? w.IsCarriage : !w.IsEngine && w.CargoId == cargoId);
            return people;
        }

        private IEnumerable<string> CargoChoices()
        {
            yield return "";
            yield return PeopleCargo;
            foreach (var type in simulation.Cargo.Content.cargo)
            {
                if (type.id != PeopleCargo) yield return type.id;
            }
        }

        private string ListCargo(string id) => id == "" ? T("All cargo") : id == PeopleCargo ? T("Passengers")
            : T(simulation.Cargo.Content.Cargo(id)?.name ?? id);

        /// <summary>A button that steps through the cargoes a list can be narrowed to.</summary>
        private void DrawCargoFilter()
        {
            if (!GUILayout.Button($"{T("Cargo")}: {ListCargo(current.Cargo)}", GUILayout.ExpandWidth(false))) return;
            var all = CargoChoices().ToList();
            current.Cargo = all[(all.IndexOf(current.Cargo) + 1) % all.Count];
        }

        private static CargoStation CargoAt(Station station, TruckStop stop) =>
            stop != null ? stop.Cargo : station is RailStation rail ? rail.Cargo : (station as HubStation)?.Cargo;

        // Dragging a vehicle onto a group.

        private IVehicle pressedRow, draggedRow;
        private Vector2 pressedAt;

        private List<(int Id, string Name)> GroupTargets()
        {
            var targets = new List<(int, string)> { (0, T("Ungrouped")) };
            foreach (var one in simulation.Groups)
            {
                if (Simulation.SameFleet(one.Kind, current.ListKind) && one.Owner == localCompany) targets.Add((one.Id, one.Name));
            }
            return targets;
        }

        /// <summary>Takes the mouse from the rows once it has moved far enough to be a drag.</summary>
        private void DragToGroup(List<IVehicle> listed, Rect view, float row)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && view.Contains(e.mousePosition))
            {
                int i = Mathf.FloorToInt((e.mousePosition.y - view.y + current.Scroll.y) / row);
                pressedRow = i >= 0 && i < listed.Count && e.mousePosition.x < view.xMax - 18f ? listed[i] : null;
                pressedAt = e.mousePosition;
            }
            else if (e.type == EventType.MouseDrag && pressedRow != null && Vector2.Distance(e.mousePosition, pressedAt) > 8f && GroupTargets().Count > 1)
            {
                draggedRow = pressedRow;
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp)
            {
                if (draggedRow != null)
                {
                    var targets = GroupTargets();
                    int i = Mathf.FloorToInt((e.mousePosition.y - view.y) / 22f);
                    if (view.Contains(e.mousePosition) && i >= 0 && i < targets.Count)
                    {
                        Do(new SetGroupCommand(draggedRow, targets[i].Id), r => Report(r, "Moved."));
                    }
                    GUIUtility.hotControl = 0;
                    e.Use();
                }
                pressedRow = draggedRow = null;
            }
        }

        private void DrawGroupTargets(Rect view)
        {
            if (draggedRow == null || Event.current.type != EventType.Repaint) return;
            var targets = GroupTargets();
            for (int i = 0; i < targets.Count && i * 22f < view.height; i++)
            {
                var area = new Rect(view.x, view.y + i * 22f, view.width, 22f);
                GUI.Box(area, (area.Contains(Event.current.mousePosition) ? "> " : "") + targets[i].Name);
            }
        }

        // Orders.

        private int draggedOrder = -1, draggedOrderOf;

        /// <summary>
        /// A click picks an order, and a second one shows where it is; dragging it onto another
        /// moves it there.
        /// </summary>
        private Command DragOrder(int vehicle, int i, Order order, Rect row)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && row.Contains(e.mousePosition))
            {
                draggedOrder = i;
                draggedOrderOf = vehicle;
                e.Use();
            }
            else if (e.type == EventType.MouseUp && draggedOrderOf == vehicle && draggedOrder >= 0 && row.Contains(e.mousePosition))
            {
                int from = draggedOrder;
                draggedOrder = -1;
                if (from != i)
                {
                    current.Picked = i;
                    return new MoveOrderCommand(vehicle, from, i);
                }
                if (current.Picked == i && order.Kind != OrderKind.Conditional && !order.Nearest) Look(order.Tile);
                current.Picked = i;
            }
            return null;
        }

        /// <summary>While places are being added, a click on another vehicle takes its orders.</summary>
        private bool TakeOrdersFrom(IVehicle other)
        {
            if (placing == null || !(placing(default) is AddOrderCommand adding)) return false;
            var mine = simulation.Vehicles.FirstOrDefault(v => v.Owner == localCompany && IdOf(v) == adding.Vehicle);
            if (mine == null || mine == other || other.Owner != localCompany || other.Kind != mine.Kind) return false;
            bool share = Event.current.control || Event.current.command;
            // A vehicle standing at a stop must not get in the way of adding that stop.
            if (!share && OrdersOf(mine).All.Count > 0) return false;
            Command take = share ? new ShareOrdersCommand((IHasOrders)mine, (IHasOrders)other) : (Command)new CopyOrdersCommand((IHasOrders)mine, (IHasOrders)other);
            Do(take, r => Report(r, share ? "Now sharing its orders." : "Orders copied."));
            placing = null;
            return true;
        }

        private int DaysBox(string name, int days)
        {
            var typed = TextBox(name, days.ToString(), 4, GUILayout.Width(40f));
            return typed.Length == 0 ? 0 : int.TryParse(typed, out int number) ? Math.Max(0, number) : days;
        }

        private void DrawTimetableTools(IHasOrders follower)
        {
            var orders = follower.Orders.All;
            GUILayout.BeginHorizontal();
            if (Small("Clear timetable"))
            {
                for (int i = 0; i < orders.Count; i++)
                {
                    if (orders[i].Kind == OrderKind.Conditional) continue;
                    Do(new SetTimetableCommand(follower, i, 0, 0), r => message = r.Error ?? "");
                    if (orders[i].SpeedLimit > 0) Do(new SetOrderSpeedLimitCommand(IdOf((IVehicle)follower), i, 0), r => message = r.Error ?? "");
                }
            }
            var sharing = simulation.Sharing(follower).Select(one => IdOf((IVehicle)one)).ToList();
            int round = orders.Sum(o => o.WaitDays + o.TravelDays);
            if (sharing.Count > 1 && round > 0 && Small("Space them evenly"))
            {
                for (int n = 0; n < sharing.Count; n++)
                {
                    Do(new SetTimetableStartCommand(sharing[n], 1 + round * n / sharing.Count), r => message = r.Error ?? "");
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Label(T("Ctrl with - or + changes every order."));
        }

        // A rival.

        private int lookedInto = -1, rivalShown = -1, rivalPage;
        private static readonly string[] RivalPages = { "Finances", "Vehicles", "Stations" };

        private void DrawRival()
        {
            if (Event.current.type == EventType.Layout) rivalShown = lookedInto;
            if (rivalShown < 0 || rivalShown >= simulation.Companies.Count || rivalShown == localCompany) return;
            var rival = simulation.Companies[rivalShown];
            if (rival.Closed) return;
            GUILayout.Space(8f);
            GUILayout.Label(rival.Name);
            rivalPage = GUILayout.Toolbar(rivalPage, Translated(RivalPages));
            if (rivalPage == 0)
            {
                FinancePanel.Draw(simulation, rival, _ => { }, Money, T, () => Open(Window.Infrastructure, id: rival.Id), loans: false);
            }
            else if (rivalPage == 1)
            {
                foreach (var vehicle in simulation.Vehicles.Where(v => v.Owner == rivalShown).Take(MostListed))
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{T(vehicle.Kind.ToString())} {vehicle.Number}: {Money(vehicle.ProfitThisYear)} ({T("last year")}: {Money(vehicle.ProfitLastYear)})");
                    if (Small("Show")) ShowVehicle(vehicle);
                    if (Small("Open")) OpenInfo(Subject.Vehicle, default, IdOf(vehicle));
                    GUILayout.EndHorizontal();
                }
            }
            else
            {
                var names = simulation.NameStations();
                var theirs = simulation.Stations.Where(s => s.Owner == rivalShown).Select(s => (Name: names.Of(s), s.Tile, What: Subject.Station))
                    .Concat(simulation.TruckStops.Where(s => s.Owner == rivalShown).Select(s => (Name: names.Of(s), s.Tile, What: Subject.TruckStop)));
                foreach (var (name, tile, what) in theirs.Take(MostListed).ToList())
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(name);
                    if (Small("Show")) Look(tile);
                    if (Small("Open")) OpenInfo(what, tile);
                    GUILayout.EndHorizontal();
                }
            }
        }

        // Pictures of places.

        /// <summary>The tile an information window has a picture of, or null.</summary>
        private TileCoord? PlacePictured(GameWindow open)
        {
            if (open == null || open.Kind != Window.Info) return null;
            if (open.Subject == Subject.Town) return open.Id >= 0 && open.Id < simulation.Towns.Count ? simulation.Towns[open.Id].Centre : (TileCoord?)null;
            return open.Subject == Subject.Industry || open.Subject == Subject.Place ? open.Tile : (TileCoord?)null;
        }

        private void DrawPlacePicture()
        {
            var room = GUILayoutUtility.GetRect(10f, PlacePictureHeight, GUILayout.ExpandWidth(true));
            if (current.View == null) current.View = new VehicleView(transform);
            GUI.Box(room, GUIContent.none);
            if (Event.current.type == EventType.Repaint)
            {
                current.Pictured = new Vector2(room.width - 2f, room.height - 2f);
                GUI.DrawTexture(new Rect(room.x + 1f, room.y + 1f, room.width - 2f, room.height - 2f), current.View.Picture);
            }
            if (GUI.Button(room, new GUIContent("", T("Show")), GUIStyle.none)) Look(PlacePictured(current).Value);
        }

        private const float PlacePictureHeight = 170f;

        private void UpdatePlaceViews()
        {
            foreach (var open in windows)
            {
                var tile = open.View == null ? null : PlacePictured(open);
                if (!tile.HasValue) continue;
                var size = open.Pictured == Vector2.zero ? new Vector2(open.Area.width - 30f, PlacePictureHeight) : open.Pictured;
                open.View.Fit((int)(size.x * uiScale), (int)(size.y * uiScale));
                Frame(open, tile.Value, out var centre, out float from);
                open.View.Watch(open.Closed || open.Rolled ? (Vector3?)null : centre, from);
            }
        }

        /// <summary>
        /// Where a window's view looks and from how far: the middle of the whole of an industry,
        /// near enough that it fills the picture.
        /// </summary>
        private void Frame(GameWindow open, TileCoord tile, out Vector3 centre, out float from)
        {
            centre = new Vector3(tile.X + 0.5f, 0f, tile.Y + 0.5f);
            from = open.Subject == Subject.Town ? 9f : 4f;
            // By its corner, which in an irregular industry such as a forest it may not stand on.
            Industry industry = null;
            if (open.Subject == Subject.Industry)
            {
                foreach (var each in simulation.Cargo.Industries)
                {
                    if (each.Tile.Equals(tile)) industry = each;
                }
            }
            if (industry != null)
            {
                var low = new Vector2(float.MaxValue, float.MaxValue);
                var high = new Vector2(float.MinValue, float.MinValue);
                foreach (var cell in industry.Cells)
                {
                    low = Vector2.Min(low, new Vector2(cell.X, cell.Y));
                    high = Vector2.Max(high, new Vector2(cell.X + 1, cell.Y + 1));
                }
                centre = new Vector3((low.x + high.x) / 2f, 0f, (low.y + high.y) / 2f);
                from = 2f + (high - low).magnitude;
            }
            // A little above the ground, where the buildings are.
            centre.y = world.GroundHeight(centre) + 0.3f;
        }

        // A town's area.

        private int shownZone = -1;

        /// <summary>The box around a town's centre that its council looks after, wider the larger it is.</summary>
        private void ZoneOf(Town town, out TileCoord low, out TileCoord high)
        {
            var map = simulation.Map;
            int reach = 6 + (int)Math.Sqrt(town.Houses);
            low = new TileCoord(Math.Max(0, town.Centre.X - reach), Math.Max(0, town.Centre.Y - reach));
            high = new TileCoord(Math.Min(map.Width - 1, town.Centre.X + reach), Math.Min(map.Height - 1, town.Centre.Y + reach));
        }

        // Keys.

        private void CentreOnPointer()
        {
            if (TileUnder(Event.current.mousePosition, out var tile)) Look(tile);
        }

        private void SoundHorn()
        {
            var open = windows.FindLast(w => !w.Closed && w.Kind == Window.Vehicle);
            var vehicle = open == null ? null : VehicleOf(open.Id);
            if (vehicle != null) Honk(vehicle);
        }

        private void Honk(IVehicle vehicle) => sounds.Play(vehicle is Ship ? SoundId.CargoShipHorn : vehicle is Aircraft ? SoundId.PropellerTakeoff
            : vehicle is Train ? SoundId.SteamDeparture : vehicle is Truck ? SoundId.TruckDeparture : SoundId.BusDeparture);

        private void ShowLastNewsAgain()
        {
            for (int i = simulation.News.Count - 1; i >= 0; i--)
            {
                if (!Shows(simulation.News[i])) continue;
                papers.Clear();
                papers.Add(simulation.News[i]);
                return;
            }
        }
    }
}
