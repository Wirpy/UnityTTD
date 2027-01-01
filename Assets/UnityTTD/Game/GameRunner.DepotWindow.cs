using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// A depot's window, as in OpenTTD: what stands in it is shown as pictures. A click opens a
    /// vehicle; dragging moves engines and wagons between trains, or onto the button that sells.
    /// </summary>
    public partial class GameRunner
    {
        /// <summary>Something in the window that can be pressed or dropped on.</summary>
        private struct Spot
        {
            public Rect Area;
            /// <summary>The vehicle's id, or 0 for the carriages and wagons of no train.</summary>
            public int Vehicle;
            /// <summary>Its place in the train; <see cref="FlagSpot"/> or <see cref="RowSpot"/> for the rest of its row.</summary>
            public int Index;
            public int Picture;
            public VehicleKind Kind;
        }

        private const int FlagSpot = -1, RowSpot = -2;
        private const float RowHead = 62f, SideButton = 28f, FootHeight = 24f;

        /// <summary>What is being dragged about a depot.</summary>
        private sealed class Carried
        {
            public int Serial;
            public Spot What;
            public Vector2 From;
            public bool Moved, Chain;
        }

        private Carried carried;
        /// <summary>The depot that the next vehicle clicked is copied into, or null.</summary>
        private TileCoord? cloning;

        private readonly List<Spot> spots = new List<Spot>();

        /// <summary>Opens a vehicle's window, or copies it if a depot is waiting for one to copy.</summary>
        private void ClickVehicle(IVehicle vehicle)
        {
            if (TakeOrdersFrom(vehicle)) return;
            if (!cloning.HasValue)
            {
                OpenInfo(Subject.Vehicle, default, IdOf(vehicle));
                return;
            }
            bool share = Event.current != null && (Event.current.control || Event.current.command);
            Do(new CloneVehicleCommand(vehicle, share, cloning.Value), r => Report(r, share ? "Copied, sharing its orders." : "Copied, with its orders."));
        }

        private IVehicle VehicleOf(int id)
        {
            foreach (var vehicle in simulation.Vehicles)
            {
                if (IdOf(vehicle) == id) return vehicle;
            }
            return null;
        }

        private static float RowHeight(DepotKind kind) => kind == DepotKind.Ship ? 34f : kind == DepotKind.Hangar ? 42f : 26f;

        /// <summary>Works out where everything in the depot is, and how much room it takes.</summary>
        private Vector2 PlaceSpots(TileCoord tile, DepotKind kind, float width)
        {
            spots.Clear();
            float height = RowHeight(kind), y = 2f, widest = width;
            // Trains have a row each; other vehicles stand in a grid, as in OpenTTD.
            int columns = DepotColumns(kind, width), placed = 0;
            float cell = columns > 1 ? Mathf.Floor(width / columns) : 10000f;
            foreach (var vehicle in simulation.VehiclesInDepot(tile))
            {
                if (vehicle.Owner != localCompany) continue;
                int id = IdOf(vehicle);
                float left = columns > 1 ? placed % columns * cell : 0f, top = 2f + placed / columns * height;
                placed++;
                spots.Add(new Spot { Area = new Rect(left + 2f, top, 16f, height), Vehicle = id, Index = FlagSpot, Kind = vehicle.Kind });
                float x = left + (kind == DepotKind.Rail ? RowHead : CellHead);
                int index = 0;
                foreach (int picture in PicturesOf(vehicle))
                {
                    var size = PictureSize(picture);
                    spots.Add(new Spot { Area = new Rect(x, top + height - 4f - size.y, size.x, size.y), Vehicle = id, Index = index++, Picture = picture, Kind = vehicle.Kind });
                    x += size.x + 1f;
                }
                // Room past the end of a train for its length.
                if (kind == DepotKind.Rail) widest = Mathf.Max(widest, x + LengthRoom);
                spots.Add(new Spot { Area = new Rect(left, top, cell, height), Vehicle = id, Index = RowSpot, Kind = vehicle.Kind });
                y = top + height;
            }
            if (kind == DepotKind.Rail)
            {
                // What belongs to no train stands below, on as many lines as it takes.
                var loose = simulation.LooseWagons(tile);
                float x = RowHead;
                for (int i = 0; i < loose.Count; i++)
                {
                    int picture = PictureOf(loose[i]);
                    var size = PictureSize(picture);
                    if (x > RowHead && x + size.x > width)
                    {
                        x = RowHead;
                        y += height;
                    }
                    spots.Add(new Spot { Area = new Rect(x, y + height - 4f - size.y, size.x, size.y), Index = i, Picture = picture, Kind = VehicleKind.Train });
                    x += size.x + 1f;
                }
                if (loose.Count > 0) y += height;
            }
            return new Vector2(widest, y + 2f);
        }

        private const float CellHead = 46f;

        private static int DepotColumns(DepotKind kind, float width) =>
            kind == DepotKind.Rail ? 1 : Mathf.Max(1, (int)(width / (kind == DepotKind.Road || kind == DepotKind.Tram ? 96f : 140f)));

        /// <summary>The lines between the places of a depot, over all of it, empty or not.</summary>
        private void DrawDepotGrid(DepotKind kind, float width, float tall)
        {
            if (Event.current.type != EventType.Repaint) return;
            float height = RowHeight(kind);
            for (float y = 2f + height; y < tall; y += height) GUI.Box(new Rect(0f, y - 1f, width, 2f), GUIContent.none);
            int columns = DepotColumns(kind, width);
            for (int i = 1; i < columns; i++) GUI.Box(new Rect(i * Mathf.Floor(width / columns) - 1f, 0f, 2f, tall), GUIContent.none);
        }

        private void DrawDepotWindow()
        {
            var tile = current.Tile;
            var area = current.Area;
            var found = simulation.DepotKindAt(tile);
            var inner = new Rect(4f, CaptionHeight + 4f, area.width - 8f, area.height - CaptionHeight - 8f);
            if (!found.HasValue)
            {
                GUI.Label(inner, T("That depot is gone."));
                return;
            }
            int owner = simulation.DepotOwner(tile);
            if (owner != localCompany)
            {
                GUI.Label(inner, $"Belongs to {simulation.Companies[owner].Name}.");
                return;
            }

            var kind = found.Value;
            if (renamingPlace.HasValue && renamingPlace.Value.Equals(tile))
            {
                DrawDepotNaming(tile, new Rect(inner.x, inner.y, inner.width, FootHeight - 2f));
                inner.yMin += FootHeight;
            }
            // A hangar's window has one more button, to close its airport.
            float closing = kind == DepotKind.Hangar ? FootHeight : 0f;
            var view = new Rect(inner.x, inner.y, inner.width - SideButton - 2f, inner.height - FootHeight - closing - 2f);
            GUI.Box(view, GUIContent.none);
            var whole = PlaceSpots(tile, kind, view.width - 18f);
            current.Scroll = GUI.BeginScrollView(view, current.Scroll, new Rect(0f, 0f, whole.x, whole.y));
            DrawDepotGrid(kind, view.width - 18f, Mathf.Max(whole.y, current.Scroll.y + view.height));
            DrawDepotRows(kind);
            if (kind == DepotKind.Rail) DrawTrainLengths(Mathf.Max(whole.x, view.width - 18f));
            GUI.EndScrollView();
            if (spots.Count == 0) GUI.Label(new Rect(view.x + 6f, view.y + 4f, view.width - 12f, 40f), T("Empty. Buy something with New vehicles."));

            var bin = DrawDepotSide(tile, kind, new Rect(view.xMax + 2f, view.y, SideButton, view.height));
            if (closing > 0f) DrawAirportClosureAt(new Rect(inner.x, view.yMax + 2f, inner.width, closing), simulation.AirportAt(tile));
            DrawDepotFoot(tile, kind, new Rect(inner.x, view.yMax + closing + 2f, inner.width - GripSize, FootHeight));
            HandleDepotMouse(tile, kind, view, bin);
        }

        private void DrawDepotRows(DepotKind kind)
        {
            if (Event.current.type != EventType.Repaint) return;
            float height = RowHeight(kind);
            foreach (var spot in spots)
            {
                if (spot.Index == RowSpot)
                {
                    var vehicle = VehicleOf(spot.Vehicle);
                    if (vehicle != null) GUI.Label(new Rect(spot.Area.x + 18f, spot.Area.y + (height - 18f) / 2f, CellHead - 18f, 20f), vehicle.Number.ToString(), oneLine);
                }
                else if (spot.Index == FlagSpot)
                {
                    var vehicle = VehicleOf(spot.Vehicle);
                    if (vehicle != null) DrawFlag(spot.Area, Runs(vehicle));
                }
                else
                {
                    bool lifted = carried != null && carried.Moved && carried.Serial == current.Serial && carried.What.Vehicle == spot.Vehicle
                        && (carried.What.Index == spot.Index || (carried.Chain && spot.Index > carried.What.Index));
                    var was = GUI.color;
                    if (lifted) GUI.color = new Color(1f, 1f, 1f, 0.35f);
                    DrawVehiclePicture(spot.Area.x, spot.Area.yMax, spot.Picture, LiveryOf(localCompany, spot.Kind), Turned(VehicleOf(spot.Vehicle), spot.Index));
                    GUI.color = was;
                }
            }
        }

        private const float LengthRoom = 34f;

        /// <summary>How many tiles each train takes, at the right of its row, as in OpenTTD.</summary>
        private void DrawTrainLengths(float width)
        {
            foreach (var spot in spots)
            {
                if (spot.Index != RowSpot || !(VehicleOf(spot.Vehicle) is Train train)) continue;
                // Rounded up to tenths, so that a train said to fit a platform does.
                float length = Mathf.Ceil(train.Length * 10f - 0.001f) / 10f;
                GUI.Label(new Rect(width - LengthRoom, spot.Area.center.y - 9f, LengthRoom - 2f, 18f),
                    new GUIContent(length.ToString("0.0"), T("Length in tiles")), oneLine);
            }
        }

        /// <summary>The buttons down the side. Returns where a vehicle is dropped to be sold.</summary>
        private Rect DrawDepotSide(TileCoord tile, DepotKind kind, Rect area)
        {
            var style = barButtons[(int)Tint.Grey];
            string end = kind == DepotKind.Rail ? "train" : kind == DepotKind.Ship ? "ship" : kind == DepotKind.Hangar ? "aircraft" : "road";
            var bin = new Rect(area.x, area.y, SideButton, SideButton);
            if (IconButtonAt(bin, "sell_" + end, T("Drag a vehicle here to sell it"), false, style)) message = T("Drag a vehicle here to sell it");
            var all = new Rect(area.x, bin.yMax, SideButton, SideButton);
            if (IconButtonAt(all, "sell_all_" + end, T("Sell everything in the depot"), false, style))
            {
                double value = simulation.ValueInDepot(tile, localCompany);
                DropHere("sell all", all, Item($"{T("Sell everything for")} {Money(value)}", () => Do(new SellDepotCommand(tile), r => Report(r, "Sold."))), Item("Cancel", () => { }));
            }
            var replace = new Rect(area.x, all.yMax, SideButton, SideButton);
            if (IconButtonAt(replace, "replace_" + end, T("Replace vehicles"), false, style))
            {
                if (kind == DepotKind.Road) OpenReplace(VehicleKind.Bus);
                else if (kind != DepotKind.Tram) OpenReplace(kind == DepotKind.Rail ? VehicleKind.Train : kind == DepotKind.Ship ? VehicleKind.Ship : VehicleKind.Aircraft);
            }
            // In the column, so that it covers no vehicle.
            var calling = new Rect(area.x, replace.yMax, SideButton, SideButton);
            if (GUI.Button(calling, new GUIContent("≡", T("Vehicles calling here")), style)) DropCallers(tile, calling);
            return bin;
        }

        /// <summary>The name field along the top while the depot is being renamed.</summary>
        private void DrawDepotNaming(TileCoord tile, Rect area)
        {
            const float button = 62f;
            placeText = TextBoxAt(new Rect(area.x, area.y, area.width - 2f * button - 4f, area.height), "text depot " + current.Serial,
                placeText, Simulation.MaxPlaceNameLength);
            var style = barButtons[(int)Tint.Grey];
            if (GUI.Button(new Rect(area.xMax - 2f * button - 2f, area.y, button, area.height), T("Save name"), style))
            {
                // An empty name goes back to the usual one.
                Do(new RenamePlaceCommand(tile, placeText), r => Report(r, "Renamed."));
                renamingPlace = null;
            }
            if (GUI.Button(new Rect(area.xMax - button, area.y, button, area.height), T("Cancel"), style)) renamingPlace = null;
        }

        private void OpenReplace(VehicleKind kind, int group = 0)
        {
            // One window for all road vehicles.
            if (IsRoad(kind)) kind = VehicleKind.Bus;
            Open(Window.Replace, id: (int)kind);
            var opened = Find(Window.Replace, id: (int)kind);
            if (opened == null) return;
            opened.ListKind = kind;
            opened.ListGroup = group;
        }

        private void DrawDepotFoot(TileCoord tile, DepotKind kind, Rect area)
        {
            var style = barButtons[(int)Tint.Grey];
            const float flag = 24f;
            float width = Mathf.Floor((area.width - 2f * flag) / 2f);
            if (GUI.Button(new Rect(area.x, area.y, width, area.height), T("New vehicles"), style)) OpenShop(kind, tile);
            bool copying = cloning.HasValue && cloning.Value.Equals(tile);
            var words = new GUIContent(T("Clone"), T("Then click a vehicle to buy one like it; with Ctrl it shares the orders"));
            if (GUI.Toggle(new Rect(area.x + width, area.y, width, area.height), copying, words, style) != copying)
            {
                cloning = copying ? (TileCoord?)null : tile;
                if (cloning.HasValue)
                {
                    PickTool(Tool.Look);
                    message = T("Click the vehicle to copy, here, in a list or on the map.");
                }
            }
            var stop = new Rect(area.x + 2f * width, area.y, flag, area.height);
            if (IconButtonAt(stop, "stopped", T("Stop all in the depot"), false, style)) Do(new StartStopDepotCommand(tile, false), r => Report(r, "Stopped."));
            var start = new Rect(stop.xMax, area.y, flag, area.height);
            if (IconButtonAt(start, "running", T("Start all in the depot"), false, style)) Do(new StartStopDepotCommand(tile, true), r => Report(r, "Started."));
        }

        private bool SpotAt(Vector2 at, bool pieces, out Spot found)
        {
            foreach (var spot in spots)
            {
                if (!spot.Area.Contains(at) || (pieces && spot.Index < 0)) continue;
                found = spot;
                return true;
            }
            found = default;
            return false;
        }

        private void HandleDepotMouse(TileCoord tile, DepotKind kind, Rect view, Rect bin)
        {
            var e = Event.current;
            int control = GUIUtility.GetControlID(FocusType.Passive);
            // Where the mouse is among the rows.
            var at = e.mousePosition - view.position + current.Scroll;
            bool over = view.Contains(e.mousePosition);
            if (e.type == EventType.MouseDown && e.button == 0 && over && SpotAt(at, false, out var pressed))
            {
                carried = new Carried { Serial = current.Serial, What = pressed, From = e.mousePosition, Chain = e.control || e.command };
                GUIUtility.hotControl = control;
                e.Use();
                return;
            }
            if (carried == null || carried.Serial != current.Serial || GUIUtility.hotControl != control) return;

            if (e.type == EventType.MouseDrag)
            {
                carried.Moved |= carried.What.Index >= 0 && (e.mousePosition - carried.From).magnitude > 4f;
                e.Use();
            }
            else if (e.type == EventType.Repaint && carried.Moved)
            {
                DrawVehiclePicture(e.mousePosition.x - carried.What.Area.width / 2f, e.mousePosition.y + carried.What.Area.height / 2f, carried.What.Picture,
                    LiveryOf(localCompany, carried.What.Kind));
            }
            else if (e.rawType == EventType.MouseUp)
            {
                var done = carried;
                carried = null;
                GUIUtility.hotControl = 0;
                if (!done.Moved) PressSpot(done.What, done.Chain);
                else if (bin.Contains(e.mousePosition)) SellSpot(tile, done);
                else if (kind == DepotKind.Rail && over) DropTrainPart(tile, done, at);
                GUI.changed = true;
                e.Use();
            }
        }

        private void PressSpot(Spot spot, bool control)
        {
            var vehicle = spot.Vehicle == 0 ? null : VehicleOf(spot.Vehicle);
            if (vehicle == null) return;
            if (spot.Index == FlagSpot) StartOrStop(vehicle);
            // As in OpenTTD, Ctrl+click turns one vehicle of a train to face the other way.
            else if (control && !cloning.HasValue && vehicle is Train && spot.Index >= 0)
            {
                Do(new FlipVehicleCommand(spot.Vehicle, spot.Index), r => Report(r, "Turned."));
            }
            else ClickVehicle(vehicle);
        }

        private void SellSpot(TileCoord tile, Carried sold)
        {
            var what = sold.What;
            Command command;
            if (what.Kind != VehicleKind.Train)
            {
                var vehicle = VehicleOf(what.Vehicle);
                if (vehicle == null) return;
                command = new SellVehicleCommand(vehicle);
            }
            else if (what.Vehicle == 0) command = new SellLooseCommand(tile, what.Index);
            else command = new SellVehiclesOfTrainCommand(what.Vehicle, what.Index, sold.Chain);
            Do(command, r => Report(r, "Sold."));
        }

        private void DropTrainPart(TileCoord tile, Carried moved, Vector2 at)
        {
            var what = moved.What;
            int to = 0, place = 0;
            // Dropped on a vehicle it goes in there, further along the row on the end of the train.
            if (SpotAt(at, true, out var on))
            {
                to = on.Vehicle;
                place = on.Index;
                // Past the middle of one, it goes behind it.
                if (at.x > on.Area.center.x && (to != what.Vehicle || place < what.Index)) place++;
                else if (to == what.Vehicle && place > what.Index && at.x < on.Area.center.x) place--;
            }
            else if (SpotAt(at, false, out var row))
            {
                to = row.Vehicle;
                place = 1000;
            }
            if (to == what.Vehicle && (to == 0 || place == what.Index || moved.Chain)) return;
            Do(new TransferVehiclesCommand(tile, what.Vehicle, what.Index, moved.Chain, to, place), r => Report(r, ""));
        }
    }
}
