using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Heaps, stacks and people where cargo and passengers wait, and in the yards of industries
    /// whose output is not being taken away. Places are given in pixels of a tile 45.25 across,
    /// as in tools/models: x along the road or track, y to its left.
    /// </summary>
    public partial class WorldView
    {
        // Models made by tools/models/piles.py.
        private const int Pile = 400000, Person = Pile + 10, PersonColours = 3;
        private const float PileSeconds = 0.5f, TilePixels = 45.2548f;

        private static readonly Dictionary<string, int> PileKinds = new Dictionary<string, int>
        {
            { "coal", 0 }, { "iron_ore", 1 }, { "copper_ore", 1 }, { "grain", 2 }, { "wheat", 2 }, { "maize", 2 }, { "wood", 3 },
            { "steel", 4 }, { "oil", 5 }, { "rubber", 5 }, { "water", 5 }, { "goods", 6 }, { "mail", 7 }, { "livestock", 8 },
            { "valuables", 9 }, { "gold", 9 }, { "diamonds", 9 },
        };

        private struct Item
        {
            public int Model;
            public Vector3 At;
            public Quaternion Turned;
            public float Size;
        }

        private sealed class Spot
        {
            public readonly List<Item> People = new List<Item>(), Cargo = new List<Item>();
        }

        private sealed class Drawn
        {
            public int Look;
            public Transform Holder;
        }

        private readonly Dictionary<object, Drawn> piles = new Dictionary<object, Drawn>();
        private float pilesLooked = float.NegativeInfinity;

        /// <summary>Sets out again whatever piles have grown, shrunk or moved.</summary>
        private void RefreshPiles(bool now = false)
        {
            if (!now && Time.unscaledTime - pilesLooked < PileSeconds) return;
            pilesLooked = Time.unscaledTime;
            var seen = new HashSet<object>();

            var crowds = new Dictionary<object, (int waiting, List<Item> places)>();
            var holds = new Dictionary<object, (CargoStation station, List<Item> places)>();

            void Crowd(Station station, Spot spot)
            {
                if (!crowds.TryGetValue(station.Whole, out var crowd)) crowds.Add(station.Whole, crowd = (station.Waiting, new List<Item>()));
                crowd.places.AddRange(spot.People);
            }
            void Hold(CargoStation station, Spot spot)
            {
                if (!holds.TryGetValue(station.Whole, out var hold)) holds.Add(station.Whole, hold = (station, new List<Item>()));
                hold.places.AddRange(spot.Cargo);
            }

            foreach (var stop in simulation.Stops)
            {
                if (IsDrawn(stop.Tile)) Crowd(stop, RoadStopSpot(stop.Tile, false));
            }
            foreach (var stop in simulation.TruckStops)
            {
                if (IsDrawn(stop.Tile)) Hold(stop.Cargo, RoadStopSpot(stop.Tile, true));
            }
            foreach (var station in simulation.RailStations)
            {
                foreach (var tile in station.Tiles)
                {
                    if (!IsDrawn(tile)) continue;
                    var spot = PlatformSpot(tile);
                    Crowd(station, spot);
                    Hold(station.Cargo, spot);
                }
            }
            foreach (var dock in simulation.Docks)
            {
                if (!IsDrawn(dock.Tile)) continue;
                var spot = DockSpot(dock);
                Crowd(dock, spot);
                Hold(dock.Cargo, spot);
            }
            foreach (var airport in simulation.Airports)
            {
                if (!IsDrawn(airport.Corner)) continue;
                var spot = AirportSpot(airport);
                Crowd(airport, spot);
                Hold(airport.Cargo, spot);
            }

            var items = new List<Item>();
            foreach (var pair in crowds)
            {
                items.Clear();
                var places = pair.Value.places;
                int people = Mathf.Min(places.Count, CargoPiles.At(pair.Value.waiting) * 3 / 2);
                for (int i = 0; i < people; i++)
                {
                    var item = places[i];
                    item.Model = Person + i % PersonColours;
                    items.Add(item);
                }
                Show(pair.Key, items, seen);
            }

            var kinds = new List<int>();
            var waiting = new List<int>();
            foreach (var pair in holds)
            {
                kinds.Clear();
                waiting.Clear();
                foreach (var cargoId in pair.Value.station.ServedCargo)
                {
                    int count = CargoPiles.At(pair.Value.station.Waiting(cargoId));
                    if (count == 0) continue;
                    kinds.Add(KindOfPile(cargoId));
                    waiting.Add(count);
                }
                items.Clear();
                Fill(pair.Value.places, kinds, waiting, items);
                Show(pair.Key, items, seen);
            }

            foreach (var industry in simulation.Cargo.Industries)
            {
                if (!IsDrawn(industry.Tile)) continue;
                kinds.Clear();
                waiting.Clear();
                foreach (var cargoId in new[] { industry.Type.produces, industry.Type.producesAlso })
                {
                    if (string.IsNullOrEmpty(cargoId)) continue;
                    int count = CargoPiles.InYard(industry.LeftBehind(cargoId));
                    if (count == 0) continue;
                    kinds.Add(KindOfPile(cargoId));
                    waiting.Add(count);
                }
                items.Clear();
                if (kinds.Count > 0) Fill(YardPlaces(industry), kinds, waiting, items);
                Show(industry, items, seen);
            }

            List<object> gone = null;
            foreach (var key in piles.Keys)
            {
                if (!seen.Contains(key)) (gone ?? (gone = new List<object>())).Add(key);
            }
            if (gone == null) return;
            foreach (var key in gone)
            {
                Destroy(piles[key].Holder.gameObject);
                piles.Remove(key);
            }
        }

        private static int KindOfPile(string cargoId) => Pile + (PileKinds.TryGetValue(cargoId, out var kind) ? kind : PileKinds["goods"]);

        /// <summary>Puts each cargo's heaps side by side in the places there are.</summary>
        private static void Fill(List<Item> places, List<int> kinds, List<int> counts, List<Item> items)
        {
            var fitted = counts.ToArray();
            CargoPiles.Fit(fitted, places.Count);
            int next = 0;
            for (int k = 0; k < fitted.Length; k++)
            {
                for (int i = 0; i < fitted[k]; i++)
                {
                    var item = places[next++];
                    item.Model = kinds[k];
                    items.Add(item);
                }
            }
        }

        /// <summary>Draws one station's or industry's things, unless they are already there as wanted.</summary>
        private void Show(object key, List<Item> items, HashSet<object> seen)
        {
            if (items.Count == 0) return;
            seen.Add(key);
            int look = 17;
            unchecked
            {
                foreach (var item in items) look = ((look * 31 + item.Model) * 31 + item.At.GetHashCode()) * 31 + item.Turned.GetHashCode();
            }
            if (piles.TryGetValue(key, out var drawn))
            {
                if (drawn.Look == look) return;
                Destroy(drawn.Holder.gameObject);
            }
            else piles.Add(key, drawn = new Drawn());

            drawn.Look = look;
            drawn.Holder = new GameObject("Waiting").transform;
            drawn.Holder.SetParent(transform, false);
            parent = drawn.Holder;
            foreach (var item in items)
            {
                Transform shape;
                if (HasModel(item.Model))
                {
                    shape = models.Add(item.Model, parent, Vector3.zero);
                    shape.position = item.At;
                    shape.rotation = item.Turned;
                    shape.localScale = Vector3.one * item.Size;
                }
                else if (item.Model >= Person)
                    Shape(PrimitiveType.Capsule, item.At + Vector3.up * 0.06f, new Vector3(0.035f, 0.06f, 0.035f), Color.yellow);
                else
                    Shape(PrimitiveType.Cube, item.At + Vector3.up * 0.05f, Vector3.one * (0.1f * item.Size), Color.HSVToRGB((item.Model - Pile) * 0.097f % 1f, 0.6f, 0.7f));
            }
            if (Underground) Ghost(drawn.Holder);
        }

        private static Item Place(Vector3 middle, Vector3 facing, float x, float y, float height, float size = 1f)
        {
            var turned = Quaternion.LookRotation(facing);
            return new Item { At = middle + turned * (new Vector3(-y, height, x) / TilePixels), Turned = turned, Size = size };
        }

        private Spot PlatformSpot(TileCoord tile)
        {
            var spot = new Spot();
            var station = simulation.RailStationAt(tile);
            var at = station.LevelAt(tile) is int level ? Centre(tile) + Vector3.up * (level * LevelHeight) : OnGround(Centre(tile));
            var facing = (station.AxisAt(tile, simulation.Map) & TrackPieces.WestEast) != 0 ? Vector3.right : Vector3.forward;
            for (int i = 0; i < 12; i++) spot.People.Add(Place(at, facing, -17f + i % 6 * 6f + i / 6 * 3f, i < 6 ? -10.5f : -14.5f, 3.3f));
            for (int i = 0; i < 5; i++) spot.Cargo.Add(Place(at, facing, -16f + i * 8f, 10.5f, 3.3f));
            return spot;
        }

        private Spot RoadStopSpot(TileCoord tile, bool cargo)
        {
            var spot = new Spot();
            var at = OnGround(Centre(tile));
            if (!StraightThrough(tile, out var along))
            {
                // Only the corners are clear where roads meet.
                foreach (float x in new[] { -17f, 17f })
                {
                    foreach (float y in new[] { -17f, 17f })
                    {
                        var item = Place(at, Vector3.forward, x, y, 0.4f);
                        spot.Cargo.Add(item);
                        spot.People.Add(item);
                        spot.People.Add(Place(at, Vector3.forward, x - Mathf.Sign(x) * 3f, y, 0.4f));
                    }
                }
                return spot;
            }

            if (cargo)
            {
                // The yard first, then under the loading shed.
                foreach (float x in new[] { -10f, -3f, 4f, 11f }) spot.Cargo.Add(Place(at, along, x, -16.5f, 1.2f));
                foreach (float x in new[] { -2f, 5f }) spot.Cargo.Add(Place(at, along, x, 17.5f, 1.2f));
            }
            else
            {
                for (int i = 0; i < 12; i++) spot.People.Add(Place(at, along, -10f + i / 2 * 4.5f, i % 2 == 0 ? -14f : 14f, 1.2f));
            }
            return spot;
        }

        private Spot DockSpot(Dock dock)
        {
            var spot = new Spot();
            var at = OnGround(Centre(dock.Tile));
            var facing = Toward(dock.Tile, dock.Berth);
            for (int i = 0; i < 6; i++) spot.Cargo.Add(Place(at, facing, i % 3 * 7.5f, i < 3 ? -17f : -10f, 1.6f));
            for (int i = 0; i < 12; i++) spot.People.Add(Place(at, facing, -1f + i % 4 * 3.5f, 8f + i / 4 * 3f, 1.6f));
            return spot;
        }

        /// <summary>Along the front of the terminal, or in the corners of a heliport.</summary>
        private Spot AirportSpot(Airport airport)
        {
            var spot = new Spot();
            var hangar = airport.HangarCell;
            if (!airport.Type.HelicoptersOnly)
            {
                for (int x = 0; x < airport.Width - 1; x++)
                {
                    if (x == hangar.X) continue;
                    var at = OnGround(Centre(airport.Corner.Offset(x, hangar.Y)));
                    for (int i = 0; i < 3; i++) spot.Cargo.Add(Place(at, Vector3.back, 18.5f, -16f + i * 7f, 0.6f));
                    for (int i = 0; i < 8; i++) spot.People.Add(Place(at, Vector3.back, i % 2 == 0 ? 17.5f : 20.5f, 5f + i * 2f, 0.6f));
                }
            }
            if (spot.Cargo.Count > 0) return spot;

            var corner = OnGround(Centre(airport.Corner));
            for (int i = 0; i < 4; i++) spot.Cargo.Add(Place(corner, Vector3.forward, -17f + i * 7f, 18f, 1.2f));
            for (int i = 0; i < 8; i++) spot.People.Add(Place(corner, Vector3.forward, -14f + i * 4f, -19f, 1.2f));
            return spot;
        }

        /// <summary>Along the outer edges of an industry's ground, those facing south first.</summary>
        private List<Item> YardPlaces(Industry industry)
        {
            var places = new List<Item>();
            if (industry.Type.place == "sea")
            {
                // On the deck of the rig.
                var deck = OnGround(Centre(industry.Tile));
                for (int i = 0; i < 4; i++) places.Add(Place(deck, Vector3.back, i % 2 == 0 ? -14f : -6f, i < 2 ? -14f : -6f, 22f));
                return places;
            }

            var own = new HashSet<TileCoord>(industry.Cells);
            foreach (var (dx, dy) in new[] { (0, -1), (-1, 0), (1, 0), (0, 1) })
            {
                var outward = new Vector3(dx, 0f, dy);
                foreach (var cell in industry.Cells)
                {
                    if (own.Contains(cell.Offset(dx, dy))) continue;
                    var at = OnGround(Centre(cell));
                    // Facing out, x is away from the middle and y runs along the edge.
                    places.Add(Place(at, outward, 17f, -11f, 0.3f, 1.9f));
                    places.Add(Place(at, outward, 17f, 1f, 0.3f, 1.9f));
                }
            }
            return places;
        }
    }
}
