using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Draws tramway, water works, airports, and the trams, ships and aircraft.</summary>
    public partial class WorldView
    {
        // Models made by tools/models/transport.py.
        private const int TramModel = 300001, HangarModel = 300010, TerminalModel = 300011, TowerModel = 300012,
            HelipadModel = 300013, QuayModel = 300014, ShipDepotModel = 300015, TramDepotModel = 300016,
            LockModel = 300017, BuoyModel = 300018;

        private static readonly Color Asphalt = new Color(0.28f, 0.28f, 0.3f), QuayStone = new Color(0.6f, 0.6f, 0.58f),
            Masonry = new Color(0.52f, 0.5f, 0.46f), RailSteel = new Color(0.7f, 0.7f, 0.74f);

        private readonly Dictionary<Tram, Transform> trams = new Dictionary<Tram, Transform>();
        private readonly Dictionary<Ship, Transform> ships = new Dictionary<Ship, Transform>();
        private readonly Dictionary<Aircraft, Transform> planes = new Dictionary<Aircraft, Transform>();
        private HashSet<object> built = new HashSet<object>();

        /// <summary>Puts a model on the tile, turned so that its front faces the given way.</summary>
        private bool Scenery(int number, Vector3 at, Vector3 facing)
        {
            if (models == null || !models.Has(number)) return false;
            var model = models.Add(number, parent, at);
            // The models face south.
            model.RotateAround(model.position, Vector3.up, Quaternion.LookRotation(facing).eulerAngles.y - 180f);
            return true;
        }

        private static Vector3 Toward(TileCoord from, TileCoord to) => new Vector3(to.X - from.X, 0f, to.Y - from.Y);

        /// <summary>What stands on a tile, drawn at sea level and then settled on the ground.</summary>
        private void DrawTransport(TileCoord tile, Vector3 at)
        {
            var map = simulation.Map;
            var type = map[tile];
            // Rails on the end of a bridge or tunnel are drawn with it, at its height.
            if (map.HasTram(tile) && map.SpanAt(tile) == null) DrawTramway(tile, at, type == TileType.Tramway);

            int before = parent.childCount;
            if (type == TileType.TramDepot)
            {
                var facing = simulation.TramDepotEntrance(tile, out var rails) ? Toward(tile, rails) : Vector3.back;
                if (!Scenery(TramDepotModel, at, facing))
                    Shape(PrimitiveType.Cube, at + Vector3.up * 0.25f, new Vector3(0.8f, 0.5f, 0.8f), new Color(0.6f, 0.25f, 0.18f));
            }
            else if (type == TileType.Dock)
            {
                var dock = simulation.DockAt(tile);
                if (dock != null && !Scenery(QuayModel, at, Toward(tile, dock.Berth)))
                    Shape(PrimitiveType.Cube, at + Vector3.up * 0.05f, new Vector3(0.9f, 0.1f, 0.9f), QuayStone);
            }
            else if (type == TileType.ShipDepot)
            {
                bool eastWest = simulation.ShipCanEnter(tile.Offset(1, 0)) || simulation.ShipCanEnter(tile.Offset(-1, 0));
                if (!Scenery(ShipDepotModel, at, eastWest ? Vector3.right : Vector3.back))
                    Shape(PrimitiveType.Cube, at + Vector3.up * 0.3f, new Vector3(0.8f, 0.1f, 0.8f), new Color(0.2f, 0.4f, 0.7f));
            }
            else if (type == TileType.Water && map.IsCanal(tile))
            {
                foreach (var next in map.Neighbours(tile))
                {
                    if (simulation.ShipCanEnter(next) || map[next] == TileType.Water) continue;
                    var side = Toward(tile, next);
                    Bar(at + side * 0.46f + Vector3.up * 0.01f, Vector3.Cross(Vector3.up, side), new Vector3(0.08f, 0.08f, 1f), Masonry);
                }
            }
            else if (type == TileType.Airport) DrawAirportTile(tile, at);
            if (type == TileType.TramDepot || type == TileType.Dock || type == TileType.ShipDepot) Mark(parent, before, SeeKind.Buildings);

            foreach (var buoy in simulation.Buoys)
            {
                if (buoy.Equals(tile) && !Scenery(BuoyModel, at, Vector3.back))
                    Shape(PrimitiveType.Cylinder, at + Vector3.up * 0.12f, new Vector3(0.14f, 0.12f, 0.14f), Color.red);
            }
        }

        /// <summary>A lock has a level floor of water at the lower end, with walls up to the upper.</summary>
        private void DrawLock(TileCoord tile)
        {
            var map = simulation.Map;
            bool alongX = map.SlopeAt(tile) == Slope.AlongX;
            int rise = alongX
                ? map.CornerHeight(tile.X + 1, tile.Y) - map.CornerHeight(tile.X, tile.Y)
                : map.CornerHeight(tile.X, tile.Y + 1) - map.CornerHeight(tile.X, tile.Y);
            var uphill = (alongX ? Vector3.right : Vector3.forward) * rise;
            var at = Centre(tile) + Vector3.up * (map.TileHeight(tile) * LevelHeight);
            // The tile's holder has been tipped to lie on the slope; the lock stands level in it.
            var holder = new GameObject("Lock").transform;
            holder.SetParent(parent, true);
            parent = holder;
            Shape(PrimitiveType.Cube, at + Vector3.down * 0.08f, new Vector3(1f, 0.08f, 1f), new Color(0.2f, 0.45f, 0.75f));
            if (Scenery(LockModel, at, uphill)) return;
            var across = Vector3.Cross(Vector3.up, uphill);
            foreach (float side in new[] { -0.4f, 0.4f })
                Bar(at + across * side + Vector3.up * 0.15f, uphill, new Vector3(0.15f, 0.4f, 1f), Masonry);
        }

        /// <summary>Tram rails in the road on a bridge or through a tunnel, from one point to another.</summary>
        private void TramRails(Vector3 start, Vector3 end)
        {
            var along = end - start;
            if (HasModel(TramRailsModel))
            {
                Put(TramRailsModel, Vector3.Lerp(start, end, 0.5f) + Vector3.up * OnDeck, along, along.magnitude);
                return;
            }
            var across = Vector3.Cross(Vector3.up, along.normalized);
            var middle = Vector3.Lerp(start, end, 0.5f) + Vector3.up * (OnDeck + 0.02f);
            foreach (float offset in new[] { -0.07f, 0.07f })
                Bar(middle + across * offset, along, new Vector3(0.022f, 0.012f, along.magnitude), RailSteel);
        }

        /// <summary>Two rails towards each neighbour the tramway leads to.</summary>
        private void DrawTramway(TileCoord tile, Vector3 at, bool alone)
        {
            var ways = new List<Vector3>();
            foreach (var next in simulation.Map.TramLinks(tile)) ways.Add(Toward(tile, next));
            // A dead end or a lone tile still shows which way it lies.
            if (ways.Count == 0) ways.Add(Vector3.right);
            if (ways.Count == 1) ways.Add(-ways[0]);
            foreach (var way in ways)
            {
                if (HasModel(TramArm))
                {
                    if (alone) Put(TramBed, at, way, way.magnitude);
                    Put(TramArm, at, way, way.magnitude);
                    continue;
                }
                var across = Vector3.Cross(Vector3.up, way);
                if (alone) Bar(at + way * 0.22f + Vector3.up * 0.004f, way, new Vector3(0.34f, 0.008f, 0.56f), Masonry);
                foreach (float offset in new[] { -0.07f, 0.07f })
                    Bar(at + way * 0.26f + across * offset + Vector3.up * 0.02f, way, new Vector3(0.022f, 0.012f, 0.52f), RailSteel);
            }
        }

        private void DrawAirportTile(TileCoord tile, Vector3 at)
        {
            var airport = simulation.AirportAt(tile);
            if (airport == null) return;
            if (airport.ClosedDays > 0 && tile.Equals(airport.Corner)) DrawZeppelinWreck(at);
            var cell = new TileCoord(tile.X - airport.Corner.X, tile.Y - airport.Corner.Y);
            var hangar = airport.HangarCell;
            if (airport.Type.HelicoptersOnly)
            {
                bool pad = System.Array.IndexOf(airport.Pads, cell) >= 0;
                bool mends = airport.Type.HasHangar && cell.Equals(hangar);
                if (pad && Scenery(HelipadModel, at, Vector3.back)) return;
                if (mends && Scenery(HangarModel, at, Vector3.back)) return;
                Shape(PrimitiveType.Cube, at + Vector3.up * 0.02f, new Vector3(0.9f, 0.04f, 0.9f), QuayStone);
                if (mends) Shape(PrimitiveType.Cube, at + Vector3.up * 0.2f, new Vector3(0.8f, 0.4f, 0.8f), RailSteel);
                else if (pad) Shape(PrimitiveType.Cylinder, at + Vector3.up * 0.045f, new Vector3(0.5f, 0.004f, 0.5f), Color.white);
                return;
            }

            if (!DrawAirportGround(airport, cell, at))
            {
                bool runway = airport.IsRunway(cell.Y);
                Shape(PrimitiveType.Cube, at + Vector3.up * 0.002f, new Vector3(1f, 0.008f, 1f), runway ? Asphalt : QuayStone);
                if (runway) Shape(PrimitiveType.Cube, at + Vector3.up * 0.008f, new Vector3(0.5f, 0.004f, 0.06f), Color.white);
            }
            // The buildings stand in a row with the hangar.
            if (cell.Y != hangar.Y) return;
            int before = parent.childCount;
            DrawAirportBuilding(airport, cell, at);
            Mark(parent, before, SeeKind.Buildings);
        }

        private void DrawAirportBuilding(Airport airport, TileCoord cell, Vector3 at)
        {
            var hangar = airport.HangarCell;
            // How tall the terminal and the tower stand tells the kinds of airport apart.
            float terminal = 1f, tower = 1f;
            switch (airport.Type.Id)
            {
                case "small": terminal = 0.65f; tower = 0f; break;
                case "commuter": terminal = 0.8f; tower = 0.75f; break;
                case "metropolitan": terminal = 1.35f; tower = 1.15f; break;
                case "international": terminal = 1.7f; tower = 1.45f; break;
                case "intercontinental": terminal = 2.1f; tower = 1.8f; break;
            }
            int before = parent.childCount;
            float tall = 1f;
            if (cell.X == hangar.X)
            {
                if (!Scenery(HangarModel, at, Vector3.back))
                    Shape(PrimitiveType.Cube, at + Vector3.up * 0.2f, new Vector3(0.8f, 0.4f, 0.8f), RailSteel);
            }
            else if (cell.X == airport.Width - 1)
            {
                tall = tower;
                if (tower <= 0f)
                {
                    // A small airfield makes do with a windsock.
                    Shape(PrimitiveType.Cube, at + Vector3.up * 0.2f, new Vector3(0.025f, 0.4f, 0.025f), Color.white);
                    Shape(PrimitiveType.Cube, at + new Vector3(0.09f, 0.38f, 0f), new Vector3(0.18f, 0.06f, 0.06f), new Color(0.95f, 0.45f, 0.1f));
                    return;
                }
                if (!Scenery(TowerModel, at, Vector3.back))
                    Shape(PrimitiveType.Cylinder, at + Vector3.up * 0.4f, new Vector3(0.2f, 0.4f, 0.2f), Color.white);
            }
            else
            {
                tall = terminal;
                if (!Scenery(TerminalModel, at, Vector3.back))
                    Shape(PrimitiveType.Cube, at + Vector3.up * 0.18f, new Vector3(0.9f, 0.36f, 0.7f), Color.white);
            }
            if (parent.childCount == before + 1)
            {
                var made = parent.GetChild(before);
                made.localScale = Vector3.Scale(made.localScale, new Vector3(1f, tall, 1f));
            }
        }

        /// <summary>Redraws where docks, airports and buoys have come or gone, however that happened.</summary>
        private void RefreshBuildings()
        {
            var now = new HashSet<object>(simulation.Docks);
            foreach (var airport in simulation.Airports) now.Add(airport);
            foreach (var buoy in simulation.Buoys) now.Add(buoy);
            if (now.SetEquals(built)) return;

            var changed = new HashSet<object>(now);
            changed.SymmetricExceptWith(built);
            built = now;
            foreach (var thing in changed)
            {
                if (thing is HubStation station)
                {
                    foreach (var tile in station.Tiles) DrawTile(tile);
                }
                else DrawTile((TileCoord)thing);
            }
        }

        /// <summary>Keeps one shape for each vehicle, making and destroying them as they come and go.</summary>
        private void Follow<T>(IReadOnlyList<T> vehicles, Dictionary<T, Transform> shapes, Func<T, Transform> make, Action<T, Transform> place)
        {
            var owned = new HashSet<T>(vehicles);
            foreach (var gone in new List<T>(shapes.Keys))
            {
                if (owned.Contains(gone)) continue;
                Destroy(shapes[gone].gameObject);
                shapes.Remove(gone);
            }
            foreach (var vehicle in vehicles)
            {
                if (!shapes.TryGetValue(vehicle, out var shape))
                {
                    parent = transform;
                    shapes.Add(vehicle, shape = make(vehicle));
                }
                place(vehicle, shape);
            }
        }

        private Transform Rotored(Transform craft, int number)
        {
            if (craft == null) return null;
            var was = parent;
            parent = craft;
            // The mast is a little ahead of the middle, as in tools/models/craft.py.
            AddMoving(number, Vector3.zero, new Vector3(0f, 0f, 0.011f), Motion.Rotor);
            parent = was;
            return craft;
        }

        private void RefreshTransport()
        {
            RefreshBuildings();
            Follow(simulation.Trams, trams,
                tram => VehicleModel(TramModel, 0.16f)
                    ?? Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(0.28f, 0.3f, 0.75f), new Color(0.15f, 0.35f, 0.75f)),
                (tram, shape) => Place(shape, tram));
            Follow(simulation.Ships, ships,
                ship => VehicleModel(ship.Type.model, 0f)
                    ?? Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(0.28f, 0.2f, 0.7f), Color.white),
                PlaceShip);
            Follow(simulation.Aircraft, planes,
                plane => Rotored(VehicleModel(plane.Type.model, 0f), plane.Type.model)
                    ?? Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(0.6f, 0.15f, 0.5f), Color.white),
                PlacePlane);
        }

        /// <summary>The height of the water on a tile; in a lock, the lower end.</summary>
        private float WaterHeight(TileCoord tile) =>
            (simulation.Map[tile] == TileType.Aqueduct ? simulation.Map.SpanAt(tile).Level : simulation.Map.TileHeight(tile)) * LevelHeight;

        private void PlaceShip(Ship ship, Transform shape)
        {
            shape.gameObject.SetActive(ship.State != CraftState.InDepot);
            ship.GetSegment(out var from, out var to, out var fraction);
            var start = Centre(from) + Vector3.up * WaterHeight(from);
            var end = Centre(to) + Vector3.up * WaterHeight(to);
            shape.position = Vector3.Lerp(start, end, fraction) + Vector3.down * 0.03f;
            var way = Toward(from, to);
            if (way != Vector3.zero) shape.rotation = Quaternion.LookRotation(way);
        }

        private void PlacePlane(Aircraft plane, Transform shape)
        {
            shape.gameObject.SetActive(plane.State != CraftState.InDepot);
            shape.position = new Vector3(plane.X, plane.Altitude * LevelHeight + 0.02f, plane.Y);
            shape.rotation = Quaternion.LookRotation(new Vector3(plane.HeadingX, 0f, plane.HeadingY));
            // A wreck lies on its side.
            if (plane.Crashed) shape.rotation *= Quaternion.Euler(8f, 25f, 40f);
        }
    }
}
