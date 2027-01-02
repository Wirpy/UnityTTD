using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>Draws the simulation with simple shapes. One tile is one unit.</summary>
    public partial class WorldView : MonoBehaviour
    {
        private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        private Simulation simulation;
        private readonly List<Transform> buses = new List<Transform>();
        private readonly Dictionary<Train, Transform[]> trains = new Dictionary<Train, Transform[]>();
        /// <summary>What each train's models were made for, to remake them when it is rearranged.</summary>
        private readonly Dictionary<Train, string> arranged = new Dictionary<Train, string>();
        private readonly Dictionary<TrackCurve, Transform> curves = new Dictionary<TrackCurve, Transform>();
        private readonly Dictionary<TrackCurve, RailType> curveKinds = new Dictionary<TrackCurve, RailType>();
        private Transform parent;
        /// <summary>
        /// Tiles that have changed and wait to be drawn again. A new month changes hundreds at once,
        /// too many to draw in one frame.
        /// </summary>
        private readonly HashSet<TileCoord> stale = new HashSet<TileCoord>();
        private readonly Queue<TileCoord> waiting = new Queue<TileCoord>();
        private const double RedrawMillisecondsEachFrame = 8;

        public void Build(Simulation source)
        {
            simulation = source;
            var map = simulation.Map;
            Streamed = map.Area > DrawWholeMapUpTo;
            models = Models.Load();
            // Everything is about to be drawn.
            simulation.TakeChangedTiles();
            simulation.TakeChangedWoods();
            RememberIndustries();
            BuildWaterShore();

            if (Streamed) BuildFar();
            else
            {
                for (int y = 0; y < map.Height; y++)
                {
                    for (int x = 0; x < map.Width; x++) DrawTile(new TileCoord(x, y));
                }
            }
            Refresh();
        }

        /// <summary>Draws a tile again after something on it has changed.</summary>
        public void DrawTile(TileCoord tile)
        {
            var map = simulation.Map;
            stale.Remove(tile);
            UpdateWaterShore(tile);
            if (!IsDrawn(tile)) return;
            Unmerge(new Vector2Int(tile.X / Chunk, tile.Y / Chunk));
            Uproot(tile);
            int x = tile.X, y = tile.Y, index = y * map.Width + x;
            if (tiles.TryGetValue(index, out var old)) Destroy(old.gameObject);
            var holder = new GameObject("Tile").transform;
            holder.SetParent(transform, false);
            tiles[index] = holder;
            parent = holder;
            lamps.Remove(tile);
            freeLamps.Remove(tile);
            spanLamps.Remove(tile);

            var at = Centre(tile);
            var type = map[tile];
            // An oil rig stands in the sea.
            bool sea = type == TileType.Industry && simulation.Cargo.At(tile)?.Type.place == "sea";
            var ground = type == TileType.Water || type == TileType.ShipDepot || sea ? WaterGround : ClimateGround(tile);

            var span = map.SpanAt(tile);
            if (type == TileType.Road && span == null && !DrawRoadModels(tile, at)) DrawRoad(tile, at);

            int before = holder.childCount;
            if (type == TileType.House && !DrawHouseModel(tile, at))
            {
                var building = map.BuildingAt(tile);
                float height = building != null && !building.IsFinished ? 0.1f + building.Stage * 0.15f
                    : 0.4f + (x * 7 + y * 13) % 4 * 0.15f;
                Shape(PrimitiveType.Cube, at + Vector3.up * (height / 2f), new Vector3(0.7f, height, 0.7f), new Color(0.85f, 0.75f, 0.6f));
                Shape(PrimitiveType.Cube, at + Vector3.up * (height + 0.06f), new Vector3(0.78f, 0.12f, 0.78f), new Color(0.65f, 0.25f, 0.2f));
            }
            else if (type == TileType.Trees && !DrawClimateTrees(tile, at) && !DrawTreeModels(tile, at))
            {
                Shape(PrimitiveType.Sphere, at + Vector3.up * 0.3f, new Vector3(0.5f, 0.6f, 0.5f), new Color(0.15f, 0.36f, 0.16f));
            }

            if (type == TileType.House || type == TileType.Trees) Mark(holder, before, type == TileType.House ? SeeKind.Houses : SeeKind.Trees);

            before = holder.childCount;
            if (type == TileType.RoadDepot && !DrawRoadDepotModel(tile, at)) DrawRoadDepot(tile, at);
            Mark(holder, before, SeeKind.Buildings);
            before = holder.childCount;
            if (type == TileType.Statue) DrawStatue(at);
            Mark(holder, before, SeeKind.Structures);
            DrawCountryside(tile, at);
            if (map.HasRoadWorks(tile)) DrawRoadWorks(tile, at);
            DrawCrossing(tile, at, holder);
            DrawTransport(tile, at);
            if (span == null) DrawTrack(tile, at);

            before = holder.childCount;
            if (simulation.Depots.TryGetValue(tile, out var door) && !DrawDepotModel(tile, at, door)) DrawDepot(at, door);
            // The track that runs into a depot stays.
            Mark(holder, before, SeeKind.Buildings);
            if (simulation.Signals.TryGetValue(tile, out var signal) && !DrawSignalModel(tile, signal)) DrawSignal(at, signal);
            if (simulation.SecondSignals.TryGetValue(tile, out var second) && !DrawSignalModel(tile, second)) DrawSignal(at, second);
            if ((simulation.IsRailWaypoint(tile) || simulation.IsRoadWaypoint(tile)) && !DrawWaypointModel(tile, at)) DrawWaypoint(at);
            if (map.OneWayRoads.TryGetValue(tile, out var way)) DrawOneWay(at, way);

            before = holder.childCount;
            if (simulation.GroundStationAt(tile) != null) DrawStation(tile, at);

            if (simulation.TruckStopAt(tile) != null) DrawTruckStopModel(tile, at);
            if (simulation.StopAt(tile) != null && !DrawBusStopModel(tile, at))
            {
                var post = at + new Vector3(0.4f, 0f, 0.4f);
                Shape(PrimitiveType.Cylinder, post + Vector3.up * 0.4f, new Vector3(0.08f, 0.4f, 0.08f), Color.white);
                Shape(PrimitiveType.Cube, post + Vector3.up * 0.9f, new Vector3(0.35f, 0.25f, 0.1f), Color.yellow);
            }
            Mark(holder, before, SeeKind.Buildings);

            // Ends of bridges and tunnels and whatever passes overhead are placed at their true
            // height, so they are drawn after the rest has been settled on the ground.
            if (span == null) Settle(tile, holder);
            if (span != null && span.Tunnel)
            {
                Shape(PrimitiveType.Cube, at + Vector3.up * (span.Level * LevelHeight - 0.1f), new Vector3(1f, 0.1f, 1f), ground);
            }
            else if (type == TileType.Lock) DrawLock(tile);
            else DrawGround(tile, ground, sea || type == TileType.Water, holder);
            before = holder.childCount;
            if (span != null && !span.Tunnel) DrawSpanEnd(tile, span);
            DrawSpansOver(tile);
            DrawFreeTrack(tile);
            DrawFreeRoad(tile);
            Mark(holder, before, SeeKind.Bridges);
            DrawOnFreeTrack(tile, holder, buried: false);
            if (span != null && span.Tunnel) DrawSpanEnd(tile, span);
            DrawSpanSignal(tile);
            DrawLand(tile);
            if (Underground)
            {
                Ghost(holder);
                DrawTunnels(tile, holder);
                DrawOnFreeTrack(tile, holder, buried: true);
            }
            // A square is not shown until all of it is there.
            if (drawing == new Vector2Int(x / Chunk, y / Chunk)) holder.gameObject.SetActive(false);
        }

        /// <summary>A heap of earth behind two striped barriers.</summary>
        private void DrawRoadWorks(TileCoord tile, Vector3 at)
        {
            StraightThrough(tile, out var along);
            AddDozer(at, along);
            if (HasModel(RoadWorksModel))
            {
                Put(RoadWorksModel, at, along);
                return;
            }
            Shape(PrimitiveType.Sphere, at + new Vector3(0.05f, 0.03f, 0f), new Vector3(0.45f, 0.18f, 0.3f), new Color(0.45f, 0.32f, 0.2f));
            foreach (float z in new[] { -0.28f, 0.28f })
            {
                Shape(PrimitiveType.Cube, at + new Vector3(0f, 0.13f, z), new Vector3(0.5f, 0.07f, 0.04f), new Color(0.95f, 0.75f, 0.1f));
                foreach (float x in new[] { -0.2f, 0.2f })
                    Shape(PrimitiveType.Cube, at + new Vector3(x, 0.07f, z), new Vector3(0.04f, 0.14f, 0.04f), new Color(0.9f, 0.3f, 0.1f));
            }
        }

        /// <summary>A figure on a plinth.</summary>
        private void DrawStatue(Vector3 at)
        {
            if (HasModel(StatueModel))
            {
                Put(StatueModel, at, Vector3.back);
                return;
            }
            var stone = new Color(0.75f, 0.73f, 0.68f);
            var bronze = new Color(0.35f, 0.5f, 0.4f);
            Shape(PrimitiveType.Cube, at + Vector3.up * 0.15f, new Vector3(0.4f, 0.3f, 0.4f), stone);
            Shape(PrimitiveType.Capsule, at + Vector3.up * 0.55f, new Vector3(0.18f, 0.25f, 0.18f), bronze);
            Shape(PrimitiveType.Sphere, at + Vector3.up * 0.88f, new Vector3(0.14f, 0.14f, 0.14f), bronze);
        }

        /// <summary>Draws a tile and those around it, since road joins up with its neighbours.</summary>
        public void DrawAround(TileCoord tile)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var near = tile.Offset(dx, dy);
                    if (simulation.Map.Contains(near)) DrawTile(near);
                }
            }
        }

        /// <summary>Draws each piece of track on a tile. Wide curves are drawn as a whole instead.</summary>
        private void DrawTrack(TileCoord tile, Vector3 at)
        {
            foreach (var piece in Track.All)
            {
                if ((simulation.Map.TrackAt(tile) & piece) == 0) continue;
                if (simulation.IsCurveTrack(tile, piece) && !simulation.CurveTrackShows(tile, piece)) continue;
                Track.Ends(piece, out var a, out var b);
                var leg = new RailLeg(tile, a, b);
                var kind = simulation.Map.RailTypeAt(tile);
                simulation.PieceSpan(leg, out float from, out float to);
                if (from <= 0f && to >= 1f && kind == RailType.Rail && DrawStraightTrack(tile, leg, at)) continue;
                if (simulation.TrackEndsApart(leg, leg.In)) from = Mathf.Max(from, ApartBy);
                if (simulation.TrackEndsApart(leg, leg.Out)) to = Mathf.Min(to, 1f - ApartBy);
                DrawRun(kind, t =>
                {
                    simulation.TrackPoint(leg, Mathf.Lerp(from, to, t), out float x, out float y, out _, out _);
                    return new Vector3(x + 0.5f, 0f, y + 0.5f);
                }, 6);
            }
        }

        /// <summary>
        /// A change to the ground or track on or beside a wide curve means drawing it again, and
        /// its tiles, which may now show or hide pieces some way from the change.
        /// </summary>
        private void RedrawCurvesNear(HashSet<TileCoord> changed)
        {
            if (changed.Count == 0) return;
            foreach (var curve in simulation.Curves)
            {
                bool near = false;
                foreach (var leg in curve.Legs)
                {
                    for (int dy = -1; dy <= 1 && !near; dy++)
                    {
                        for (int dx = -1; dx <= 1 && !near; dx++) near = changed.Contains(leg.Tile.Offset(dx, dy));
                    }
                }
                if (!near) continue;
                foreach (var leg in curve.Legs) Await(leg.Tile);
                if (!curves.TryGetValue(curve, out var shown)) continue;
                Destroy(shown.gameObject);
                curves.Remove(curve);
                curveKinds.Remove(curve);
            }
        }

        /// <summary>Adds and removes the drawings of wide curves as they are built and lifted.</summary>
        private void RefreshCurves()
        {
            var lifted = new List<TrackCurve>();
            foreach (var curve in curves.Keys)
            {
                bool there = false;
                // A curve whose rail was converted is taken away here and drawn again below.
                foreach (var other in simulation.Curves) there |= other == curve && curveKinds[curve] == KindOf(curve);
                if (!there) lifted.Add(curve);
            }
            foreach (var curve in lifted)
            {
                Destroy(curves[curve].gameObject);
                curves.Remove(curve);
                curveKinds.Remove(curve);
            }

            foreach (var curve in simulation.Curves)
            {
                if (curves.ContainsKey(curve)) continue;
                var holder = new GameObject("Curve").transform;
                holder.SetParent(transform, false);
                curves.Add(curve, holder);
                curveKinds.Add(curve, KindOf(curve));
                parent = holder;
                var drawn = curve;
                simulation.CurveSpan(curve, out float from, out float to);
                DrawRun(KindOf(curve), t =>
                {
                    drawn.Point(Mathf.Lerp(from, to, t), out float x, out float y, out _, out _);
                    // A curve may climb a hillside, so each point is put on the ground.
                    return OnGround(new Vector3(x + 0.5f, 0f, y + 0.5f));
                }, curve.Legs.Count * 3);
                LayCurve(holder);
                if (Underground) Ghost(holder);
            }
        }

        /// <summary>From the middle of the track to each rail, under the wheels of the train models.</summary>
        private const float RailOffset = 0.07f;

        private RailType KindOf(TrackCurve curve) => simulation.Map.RailTypeAt(curve.Legs[0].Tile);

        /// <summary>How much of a piece is left off at an end that trains cannot pass.</summary>
        private const float ApartBy = 0.12f;

        /// <summary>Lays one kind of rail along a line: models bent to it, or else short straight bars.</summary>
        private void DrawRun(RailType kind, System.Func<float, Vector3> point, int steps, bool onGround = true)
        {
            var sleeper = new Color(0.35f, 0.25f, 0.18f);
            var steel = new Color(0.72f, 0.72f, 0.76f);
            bool modelled = models != null && models.Has(TrackLength);
            // Each modelled length is bent to the line, so only as many are laid as it takes.
            if (modelled && (kind == RailType.Rail || kind == RailType.Electric))
            {
                float length = 0f;
                for (int i = 0; i < steps; i++) length += Vector3.Distance(point(i / (float)steps), point((i + 1) / (float)steps));
                steps = Mathf.Max(1, Mathf.RoundToInt(length / TrackLengthTiles));
            }
            for (int i = 0; i < steps; i++)
            {
                var start = point(i / (float)steps);
                var end = point((i + 1) / (float)steps);
                var along = end - start;
                var across = Vector3.Cross(Vector3.up, along.normalized);
                var middle = Vector3.Lerp(start, end, 0.5f);

                if (modelled && (kind == RailType.Rail || kind == RailType.Electric))
                {
                    PutBentTrack(point, i / (float)steps, (i + 1) / (float)steps, onGround);
                    if (kind != RailType.Electric) continue;
                    // Electric rail has a mast beside each run and a wire above.
                    int wired = parent.childCount;
                    if (i == 0 && HasModel(ElectricMast)) Put(ElectricMast, start, along);
                    Bar(middle + Vector3.up * WireHeight, along, new Vector3(0.012f, 0.012f, along.magnitude * 1.1f), Mast);
                    Mark(parent, wired, SeeKind.Wires);
                    continue;
                }
                if (kind == RailType.Monorail)
                {
                    Bar(middle + Vector3.up * 0.04f, along, new Vector3(0.12f, 0.08f, along.magnitude * 1.15f), Concrete);
                    continue;
                }
                if (kind == RailType.Maglev)
                {
                    Bar(middle + Vector3.up * 0.02f, along, new Vector3(0.3f, 0.04f, along.magnitude * 1.15f), Concrete);
                    foreach (float offset in new[] { -0.12f, 0.12f })
                    {
                        Bar(middle + across * offset + Vector3.up * 0.05f, along, new Vector3(0.04f, 0.02f, along.magnitude * 1.15f), Magnet);
                    }
                    continue;
                }
                // Electric rail has a mast beside each run and a wire above.
                if (kind == RailType.Electric)
                {
                    int wired = parent.childCount;
                    if (i == 0) Shape(PrimitiveType.Cube, start + across * 0.24f + Vector3.up * 0.3f, new Vector3(0.03f, 0.6f, 0.03f), Mast);
                    Bar(middle + Vector3.up * WireHeight, along, new Vector3(0.012f, 0.012f, along.magnitude * 1.1f), Mast);
                    Mark(parent, wired, SeeKind.Wires);
                }
                Bar(middle + Vector3.up * 0.015f, along, new Vector3(0.26f, 0.03f, 0.07f), sleeper);
                foreach (float offset in new[] { -RailOffset, RailOffset })
                {
                    // Slightly long, so that the outer rail has no gaps.
                    Bar(middle + across * offset + Vector3.up * 0.045f, along,
                        new Vector3(0.025f, 0.04f, along.magnitude * 1.15f), steel);
                }
            }
        }

        /// <summary>The tiles a road tile has an arm towards: where it leads, and where it goes up or down.</summary>
        private IEnumerable<TileCoord> RoadArms(TileCoord tile)
        {
            var found = new List<TileCoord>(simulation.Map.RoadLinks(tile));
            foreach (var side in simulation.Map.FreeRoadSides(tile))
            {
                var next = Track.Next(tile, side);
                if (!found.Contains(next)) found.Add(next);
            }
            return found;
        }

        /// <summary>A middle piece and an arm towards each tile the road leads to.</summary>
        private void DrawRoad(TileCoord tile, Vector3 at)
        {
            var colour = new Color(0.3f, 0.3f, 0.32f);
            const float width = 0.6f;
            bool onlyDiagonal = true, linked = false;

            foreach (var next in RoadArms(tile))
            {
                linked = true;
                if (next.X == tile.X || next.Y == tile.Y) onlyDiagonal = false;
                var half = (Centre(next) - at) * 0.5f;
                var arm = Shape(PrimitiveType.Cube, at + half * 0.5f + Vector3.up * 0.005f,
                    new Vector3(width, 0.02f, PathFinder.StepLength(tile, next) * 0.5f), colour);
                arm.rotation = Quaternion.LookRotation(half);
            }

            var middle = Shape(PrimitiveType.Cube, at + Vector3.up * 0.006f, new Vector3(width, 0.02f, width), colour);
            if (linked && onlyDiagonal) middle.rotation = Quaternion.Euler(0f, 45f, 0f);
        }

        private void Bar(Vector3 position, Vector3 along, Vector3 size, Color colour) =>
            Shape(PrimitiveType.Cube, position, size, colour).rotation = Quaternion.LookRotation(along);

        /// <summary>From the middle of a tile to the middle of one of its sides.</summary>
        private static Vector3 Edge(Side side)
        {
            Track.Offset(side, out int x, out int y);
            return new Vector3(x * 0.5f, 0f, y * 0.5f);
        }

        /// <summary>A shed, open on the side the door faces.</summary>
        private void DrawDepot(Vector3 at, Side door)
        {
            var wall = new Color(0.55f, 0.35f, 0.25f);
            var front = Edge(door);
            var across = new Vector3(front.z, 0f, front.x);
            Bar(at - front * 0.8f + Vector3.up * 0.25f, front, new Vector3(0.8f, 0.5f, 0.12f), wall);
            foreach (float side in new[] { -0.75f, 0.75f })
            {
                Bar(at + across * side + Vector3.up * 0.25f, front, new Vector3(0.12f, 0.5f, 0.9f), wall);
            }
            Bar(at + Vector3.up * 0.55f, front, new Vector3(0.9f, 0.1f, 0.95f), new Color(0.3f, 0.3f, 0.35f));
        }

        /// <summary>
        /// A post beside the track, on the right of the trains it faces. A path signal has a round
        /// lamp, yellow if one-way and white if two-way. The block family has square ones, coloured
        /// by kind, with a second lamp if two-way.
        /// </summary>
        private void DrawSignal(Vector3 at, Signal signal)
        {
            var ahead = Edge(signal.Facing);
            var right = Vector3.Cross(Vector3.up, ahead.normalized);
            var post = at + right * (simulation.Settings.leftHandTraffic ? -0.36f : 0.36f);
            Shape(PrimitiveType.Cylinder, post + Vector3.up * 0.25f, new Vector3(0.06f, 0.25f, 0.06f), Color.gray);
            var lamp = post + Vector3.up * 0.55f;
            var size = new Vector3(0.16f, 0.16f, 0.16f);
            if (!signal.IsBlock)
            {
                Shape(PrimitiveType.Sphere, lamp - ahead * 0.2f, size, signal.OneWay ? Color.yellow : Color.white);
                return;
            }
            var colour = signal.Type == SignalType.Block ? Color.green : signal.Type == SignalType.Entry ? new Color(1f, 0.5f, 0f)
                : signal.Type == SignalType.Exit ? Color.blue : Color.magenta;
            Shape(PrimitiveType.Cube, lamp - ahead * 0.2f, size, colour);
            if (!signal.OneWay) Shape(PrimitiveType.Cube, lamp + ahead * 0.2f, size, colour);
        }

        /// <summary>A flag beside the way.</summary>
        private void DrawWaypoint(Vector3 at)
        {
            var post = at + new Vector3(0.4f, 0f, -0.4f);
            Shape(PrimitiveType.Cylinder, post + Vector3.up * 0.35f, new Vector3(0.05f, 0.35f, 0.05f), Color.white);
            Shape(PrimitiveType.Cube, post + new Vector3(-0.12f, 0.6f, 0f), new Vector3(0.24f, 0.16f, 0.04f), Color.cyan);
        }

        /// <summary>An arrow painted on the road.</summary>
        private void DrawOneWay(Vector3 at, Side way)
        {
            if (HasModel(OneWayModel))
            {
                Put(OneWayModel, at, Edge(way));
                return;
            }
            var ahead = Edge(way).normalized;
            var across = Vector3.Cross(Vector3.up, ahead);
            var tip = at + ahead * 0.2f + Vector3.up * 0.022f;
            Bar(at + Vector3.up * 0.022f, ahead, new Vector3(0.05f, 0.01f, 0.4f), Color.white);
            foreach (float side in new[] { -1f, 1f })
            {
                var back = (-ahead + across * side).normalized;
                Bar(tip + back * 0.08f, back, new Vector3(0.05f, 0.01f, 0.18f), Color.white);
            }
        }

        private void RefreshTrains()
        {
            var sold = new List<Train>();
            foreach (var train in trains.Keys)
            {
                bool owned = false;
                foreach (var other in simulation.Trains) owned |= other == train;
                if (!owned) sold.Add(train);
            }
            foreach (var train in sold)
            {
                RemoveModels(train);
            }

            foreach (var train in simulation.Trains)
            {
                // A train is only rearranged in a depot, where it is not seen.
                if (train.State == TrainState.InDepot && arranged.TryGetValue(train, out var was) && was != Arrangement(train)) RemoveModels(train);
                if (!trains.TryGetValue(train, out var cars))
                {
                    parent = transform;
                    var rears = new List<EngineType>(train.RearHeads);
                    cars = new Transform[train.Units];
                    for (int i = 0; i < cars.Length; i++)
                    {
                        // The far ends of two-headed engines come after the last vehicle.
                        bool rear = i >= train.Cars;
                        var wagon = i == 0 || rear ? null : train.Wagons[i - 1];
                        var engine = rear ? rears[i - train.Cars] : i == 0 ? train.Engine : wagon.Engine;
                        var colour = engine != null ? new Color(0.12f, 0.2f, 0.55f) : new Color(0.85f, 0.85f, 0.8f);
                        cars[i] = (engine != null ? VehicleModel(EngineModel(engine.name), 0.17f) : WagonModel(wagon.CargoId, 0.17f, train.RailType))
                            ?? Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(0.28f, 0.3f, 0.4f), colour);
                    }
                    trains.Add(train, cars);
                    arranged[train] = Arrangement(train);
                }

                for (int car = 0; car < cars.Length; car++)
                {
                    bool visible = simulation.CarPosition(train, car, out float x, out float y, out float dx, out float dy);
                    cars[car].gameObject.SetActive(visible);
                    if (!visible) continue;
                    if (car > 0 && car < train.Cars && !train.Wagons[car - 1].IsCarriage && !train.Wagons[car - 1].IsEngine) 
                    {
                        var wagon = train.Wagons[car - 1];
                        ShowLoad(cars[car], WagonNumber(wagon.CargoId), wagon.Load, simulation.WagonCapacity(wagon, train.RailType));
                    }
                    train.GetCar(car, out var leg, out var fraction);
                    if (leg.Free != null) PlaceOnFreeTrack(cars[car], leg, fraction);
                    else if (leg.Span != null || simulation.Map.SpanAt(leg.Tile) != null)
                    {
                        // On, into or out of a bridge or tunnel the car runs straight and may change height.
                        var start = RailPoint(leg, leg.In);
                        var end = RailPoint(leg, leg.Out);
                        cars[car].position = Vector3.Lerp(start, end, fraction) + Vector3.up * 0.22f;
                        cars[car].rotation = Quaternion.LookRotation(end - start);
                    }
                    else
                    {
                        var here = new Vector3(x + 0.5f, 0f, y + 0.5f);
                        var step = new Vector3(dx, 0f, dy).normalized * 0.2f;
                        cars[car].position = OnGround(here) + Vector3.up * 0.22f;
                        cars[car].rotation = Quaternion.LookRotation(OnGround(here + step) - OnGround(here - step));
                    }
                    // A far end faces backwards, and so does a vehicle turned round in the depot.
                    bool turned = car >= train.Cars || (car == 0 ? train.LeadFlipped : train.Wagons[car - 1].Flipped);
                    if (turned) cars[car].rotation *= Quaternion.Euler(0f, 180f, 0f);
                    // The cars of a wreck lie tipped to one side and the other.
                    if (train.State == TrainState.Crashed) cars[car].rotation *= Quaternion.Euler(0f, car % 2 == 0 ? 20f : -20f, car % 2 == 0 ? 45f : -45f);
                }
            }
        }

        private void RemoveModels(Train train)
        {
            foreach (var car in trains[train]) Destroy(car.gameObject);
            trains.Remove(train);
            arranged.Remove(train);
        }

        private static string Arrangement(Train train)
        {
            var made = new System.Text.StringBuilder(train.Engine.name).Append((int)train.RailType);
            foreach (var wagon in train.Wagons) made.Append('|').Append(wagon.IsEngine ? wagon.Engine.name : wagon.CargoId);
            return made.ToString();
        }

        private void Place(Transform vehicle, TileCoord from, TileCoord to, float fraction, float height)
        {
            var span = simulation.Map.SpanAt(from);
            var start = Centre(from) + Vector3.up * RoadHeight(from);
            var end = Centre(to) + Vector3.up * RoadHeight(to);
            var here = Vector3.Lerp(start, end, fraction);
            if (span != null && span.Other(from).Equals(to)) here = AlongSpan(span, from, to, fraction);
            vehicle.position = here + Vector3.up * height;
            vehicle.rotation = Quaternion.LookRotation(end - start);
        }

        /// <summary>Moves the buses, adding or removing shapes as they are bought and sold.</summary>
        public void Refresh()
        {
            var changed = new HashSet<TileCoord>();
            RefreshWoods();
            foreach (var built in simulation.TakeChangedTiles())
            {
                changed.Add(built);
                FarChanged(built);
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++) Await(built.Offset(dx, dy));
                }
                // Converting and signalling change a bridge or tunnel along its whole length.
                var span = simulation.Map.SpanAt(built);
                if (span == null) continue;
                Await(span.Other(built));
                foreach (var between in span.Between()) Await(between);
            }
            RedrawCurvesNear(changed);
            DrawWaiting();
            RepaveAround(changed);

            RefreshSubmarines();
            while (buses.Count < simulation.Buses.Count)
            {
                parent = transform;
                buses.Add(BusModelFor(simulation.Buses[buses.Count], 0.16f)
                    ?? Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(0.3f, 0.3f, 0.6f), new Color(0.9f, 0.15f, 0.1f)));
            }
            while (buses.Count > simulation.Buses.Count)
            {
                Destroy(buses[buses.Count - 1].gameObject);
                buses.RemoveAt(buses.Count - 1);
            }

            for (int i = 0; i < buses.Count; i++)
            {
                // A sold or replaced bus can leave another on the wrong shape.
                if (buses[i].childCount > 0 && buses[i].name != "Bus" + simulation.Buses[i].Type.shape)
                {
                    Destroy(buses[i].gameObject);
                    parent = transform;
                    buses[i] = BusModelFor(simulation.Buses[i], 0.16f);
                }
                Place(buses[i], simulation.Buses[i]);
            }

            RefreshCurves();
            RefreshTrains();
            RefreshSignals();
            RefreshCargo();
            RefreshTransport();
            TintVehicles();
            RefreshPiles();
            RefreshEffects();
            RefreshAlive();
            MergeWaiting();
            // Industries and merged shapes made just now would otherwise be drawn whole for one
            // frame, on a square that is still fading in.
            if (Streamed) SyncFades();
        }

        private void Await(TileCoord tile)
        {
            if (simulation.Map.Contains(tile) && stale.Add(tile)) waiting.Enqueue(tile);
        }

        /// <summary>Draws as many of the waiting tiles as fit in a few milliseconds, oldest first.</summary>
        private void DrawWaiting()
        {
            var taken = System.Diagnostics.Stopwatch.StartNew();
            while (waiting.Count > 0)
            {
                var tile = waiting.Dequeue();
                // One drawn some other way in the meantime is done with.
                if (!stale.Contains(tile)) continue;
                DrawTile(tile);
                if (taken.Elapsed.TotalMilliseconds >= RedrawMillisecondsEachFrame) break;
            }
        }

        private void Place(Transform shape, RoadVehicle vehicle)
        {
            if (!PlaceOver(shape, vehicle))
            {
                vehicle.GetSegment(out var from, out var to, out var fraction);
                Place(shape, from, to, fraction, 0.18f);
            }
            KeepToTheSide(shape, vehicle.Overtaking);
        }

        /// <summary>How far from the middle of the road a vehicle's middle is, in tiles.</summary>
        private const float LaneOffset = 0.12f;
        /// <summary>How fast a vehicle moves across to its lane after turning a corner, in tiles a second.</summary>
        private const float LaneChange = 0.6f;
        private readonly Dictionary<Transform, Vector3> lanes = new Dictionary<Transform, Vector3>();

        /// <summary>
        /// Puts a road vehicle in its lane, on the right or the left of the way it is heading. It
        /// eases over, so that it does not jump at a corner.
        /// </summary>
        private void KeepToTheSide(Transform vehicle, bool overtaking)
        {
            var side = Vector3.Cross(Vector3.up, vehicle.forward).normalized;
            var wanted = side * (simulation.Settings.leftHandTraffic != overtaking ? -LaneOffset : LaneOffset);
            if (!lanes.TryGetValue(vehicle, out var lane))
            {
                // A new vehicle is a good moment to forget those that are gone.
                foreach (var gone in new List<Transform>(lanes.Keys))
                {
                    if (gone == null) lanes.Remove(gone);
                }
                lane = wanted;
            }
            lanes[vehicle] = lane = Vector3.MoveTowards(lane, wanted, LaneChange * Time.deltaTime);
            vehicle.position += lane;
        }

        private static Vector3 Centre(TileCoord tile) => new Vector3(tile.X + 0.5f, 0f, tile.Y + 0.5f);

        private Transform Shape(PrimitiveType type, Vector3 position, Vector3 scale, Color colour)
        {
            var shape = GameObject.CreatePrimitive(type);
            Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.position = position;
            shape.transform.localScale = scale;

            shape.GetComponent<Renderer>().sharedMaterial = GroundMaterial(colour);
            return shape.transform;
        }

        private void OnDestroy()
        {
            foreach (var material in materials.Values) Destroy(material);
            if (groundTemplate != null) Destroy(groundTemplate);
            foreach (var mesh in groundMeshes.Values) Destroy(mesh);
            foreach (var mesh in sharedGrounds.Values) Destroy(mesh);
            DestroyMerged();
            DestroyBog();
            DestroyWaterShore();
            DestroyFar();
            DestroyEffects();
            models?.Destroy();
        }
    }
}
