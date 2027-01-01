using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Places the models of roads, track, stations, stops, depots, signals, bridges and tunnels,
    /// which tools/models/transport.py makes. Each stands at the middle of a tile and is turned to
    /// face a way. Everything here returns false without the models, and plain shapes are used.
    /// </summary>
    public partial class WorldView
    {
        // OpenTTD sprite numbers, or with Own added, pieces it has no single sprite for.
        private const int Own = 300000;
        private const int StraightRoad = 1333, RoadMiddle = 1334, RoadBend = 1339, RoadArm = 1347;
        private const int DiagonalStraight = Own + 1333, TurnRight = Own + 1339, TurnLeft = Own + 1340, DiagonalBend = Own + 1341;
        private const int DiagonalArm = Own + 1347, Paving = 1313, StreetLamp = 1406;
        // Pavement shaped to go round a bend, and the markings of a junction.
        private const int BendPaving = Own + 1313, RightPaving = Own + 1314, LeftPaving = Own + 1315;
        private const int DiagonalBendPaving = Own + 1316, DiagonalPaving = Own + 1317, ThroughLine = Own + 1334, GiveWay = Own + 1348;
        private const int StraightTrack = 1012, TrackLength = 1005;
        private const int OpenPlatforms = 1069, StationHouse = 1073, PlatformArches = 1075;
        private const int BusStopModel = 2700, BusSign = 2704, TruckStopModel = 2716, TruckSign = 2720;
        private const int RailDepot = 1066, RoadDepot = 1411;
        private const int RedSignal = 1275, GreenSignal = 1276;

        /// <summary>A model of a signal, mirrored to stand on the left where traffic keeps left.</summary>
        private Transform PutSignal(int number, Vector3 at, Vector3 facing)
        {
            var model = Put(number, at, facing);
            if (simulation.Settings.leftHandTraffic) model.localScale = new Vector3(-1f, 1f, 1f);
            return model;
        }
        private const int RailRamp = 2443, RoadRamp = 2451, BridgePillar = 2505, WoodenPillar = 2551;
        private const int RailGirders = 2553, RoadGirders = 2555;
        private const int RailTunnel = 2365, RoadTunnel = 2389;

        /// <summary>How long the short length of track is.</summary>
        private const float TrackLengthTiles = 0.25f;

        /// <summary>Lifts road or track clear of the deck or floor it lies on.</summary>
        private const float OnDeck = 0.003f;

        private readonly Dictionary<TileCoord, SignalLamps> lamps = new Dictionary<TileCoord, SignalLamps>();

        /// <summary>The lamps of signals on raised and sunken track, by the tile they are on.</summary>
        private readonly Dictionary<TileCoord, List<SignalLamps>> freeLamps = new Dictionary<TileCoord, List<SignalLamps>>();

        private struct SignalLamps
        {
            /// <summary>The raised or sunken piece the signal is on, or null for one on the ground.</summary>
            public FreeTrack Free;
            public GameObject Red, Green;
            public Side Facing;
            public bool Block;

            /// <summary>The second head of a two-way block signal, or nothing.</summary>
            public GameObject BackRed, BackGreen;
            public Side Back;
        }

        /// <summary>Places a model facing a way, stretched along it to <paramref name="length"/> times its own.</summary>
        private Transform Put(int number, Vector3 at, Vector3 facing, float length = 1f)
        {
            var model = models.Add(number, parent, Vector3.zero);
            model.position = at;
            model.rotation = Quaternion.LookRotation(facing);
            model.localScale = new Vector3(1f, 1f, length);
            return model;
        }

        private bool HasModel(int number) => models != null && models.Has(number);

        private bool DrawRoadModels(TileCoord tile, Vector3 at)
        {
            if (!HasModel(StraightRoad)) return false;
            bool town = ByHouses(tile);
            bool paved = Paved(tile);
            if (paved) pavedRoads.Add(tile);
            else pavedRoads.Remove(tile);
            foreach (var next in simulation.Map.Neighbours(tile))
            {
                if (simulation.Map[next] != TileType.RoadDepot || !simulation.RoadDepotEntrance(next, out var road) || !road.Equals(tile)) continue;
                Put(RoadArm, at, Centre(next) - at);
            }

            if (StraightThrough(tile, out var along))
            {
                if (paved) Put(Paving, at, Vector3.forward);
                Put(StraightRoad, at, along);
                bool stop = simulation.StopAt(tile) != null || simulation.TruckStopAt(tile) != null;
                bool crossing = simulation.Map.TrackAt(tile) != TrackPieces.None;
                if (town && !stop && !crossing && (tile.X + tile.Y) % 2 == 0) Put(StreetLamp, at, along);
                else if (town && !stop && !crossing && Mix(tile.X, tile.Y, 70) % 3 == 0) DrawStreetTrees(tile, at, along);
                return true;
            }

            var ways = new List<Vector3>();
            bool diagonal = false;
            foreach (var next in RoadArms(tile))
            {
                ways.Add(Centre(next) - at);
                diagonal |= next.X != tile.X && next.Y != tile.Y;
            }
            if (ways.Count == 2 && !diagonal)
            {
                // The bend joins the way it faces to the one on its right.
                bool turned = Vector3.Dot(Vector3.Cross(Vector3.up, ways[0]), ways[1]) < 0f;
                Put(RoadBend, at, turned ? ways[1] : ways[0]);
                if (paved) Put(BendPaving, at, turned ? ways[1] : ways[0]);
                return true;
            }
            // Squared arms would stick out past each other where a diagonal bends.
            if (ways.Count == 2 && diagonal && DrawDiagonalRoad(at, ways[0], ways[1], paved)) return true;
            if (paved) Put(Paving, at, Vector3.forward);
            Put(RoadMiddle, at, Vector3.forward);
            if (ways.Count > 2 && !diagonal && simulation.StopAt(tile) == null && simulation.TruckStopAt(tile) == null
                && simulation.Map.TrackAt(tile) == TrackPieces.None) DrawJunctionLines(at, ways);
            for (int i = 0; i < ways.Count; i++)
            {
                // Diagonal arms lie partly over the others, so each a hair higher.
                if (ways[i].x != 0f && ways[i].z != 0f) Put(DiagonalArm, at + Vector3.up * (0.0004f * (i + 1)), ways[i]);
                else Put(RoadArm, at, ways[i]);
            }
            return true;
        }

        /// <summary>
        /// One piece for road that runs straight over a tile cornerwise, or bends by an eighth of a
        /// turn or between two diagonals. False for the sharper bends.
        /// </summary>
        private bool DrawDiagonalRoad(Vector3 at, Vector3 first, Vector3 second, bool paved)
        {
            bool cornerwise = first.x != 0f && first.z != 0f, other = second.x != 0f && second.z != 0f;
            float turn = Vector3.Dot(first.normalized, second.normalized);
            if (cornerwise && other)
            {
                if (turn < -0.9f) Piece(DiagonalStraight, DiagonalPaving, first);
                else if (Mathf.Abs(turn) < 0.1f) Piece(DiagonalBend, DiagonalBendPaving, first.normalized + second.normalized);
                else return false;
                return true;
            }
            if (turn > -0.5f) return false;
            var along = cornerwise ? second : first;
            var off = cornerwise ? first : second;
            bool right = Vector3.Dot(Vector3.Cross(Vector3.up, along), off) > 0f;
            Piece(right ? TurnRight : TurnLeft, right ? RightPaving : LeftPaving, along);
            return true;

            void Piece(int road, int pavement, Vector3 facing)
            {
                Put(road, at, facing);
                if (paved) Put(pavement, at, facing);
            }
        }

        /// <summary>
        /// Where three roads meet, the centre line of the one that runs through carries on and the
        /// side road gives way. Where four meet, all of them give way.
        /// </summary>
        private void DrawJunctionLines(Vector3 at, List<Vector3> ways)
        {
            foreach (var way in ways)
            {
                if (ways.Count == 3 && ways.Exists(other => Vector3.Dot(way.normalized, other.normalized) < -0.9f))
                {
                    // The two ends of the through road share one line.
                    if (way.x > 0f || way.z > 0f) Put(ThroughLine, at, way);
                    continue;
                }
                var line = Put(GiveWay, at, way);
                if (simulation.Settings.leftHandTraffic) line.localScale = new Vector3(-1f, 1f, 1f);
            }
        }

        /// <summary>How far along the road a gap between houses is still paved from both sides.</summary>
        private const int PavedReach = 4;

        /// <summary>The road tiles last drawn with a pavement.</summary>
        private readonly HashSet<TileCoord> pavedRoads = new HashSet<TileCoord>();

        /// <summary>
        /// Road is paved beside houses, and along a short stretch without any between two such
        /// places, so that a town's pavements do not start and stop in patches.
        /// </summary>
        private bool Paved(TileCoord tile)
        {
            if (ByHouses(tile)) return true;
            int sides = 0;
            foreach (var next in RoadArms(tile))
            {
                if (LeadsToHouses(tile, next, PavedReach)) sides++;
            }
            return sides >= 2;
        }

        private bool LeadsToHouses(TileCoord from, TileCoord tile, int steps)
        {
            if (ByHouses(tile)) return true;
            if (steps <= 1) return false;
            foreach (var next in RoadArms(tile))
            {
                if (!next.Equals(from) && LeadsToHouses(tile, next, steps - 1)) return true;
            }
            return false;
        }

        /// <summary>
        /// A house or road built or removed can pave or unpave road some way off. Draws those
        /// tiles again.
        /// </summary>
        private void RepaveAround(HashSet<TileCoord> changed)
        {
            if (!HasModel(StraightRoad) || changed.Count == 0) return;
            const int reach = PavedReach + 1;
            var near = new HashSet<TileCoord>();
            foreach (var tile in changed)
            {
                for (int dy = -reach; dy <= reach; dy++)
                {
                    for (int dx = -reach; dx <= reach; dx++) near.Add(tile.Offset(dx, dy));
                }
            }
            var map = simulation.Map;
            foreach (var tile in near)
            {
                if (!map.Contains(tile) || map[tile] != TileType.Road || map.SpanAt(tile) != null || !IsDrawn(tile)) continue;
                if (Paved(tile) != pavedRoads.Contains(tile)) DrawTile(tile);
            }
        }

        private bool ByHouses(TileCoord tile)
        {
            for (int i = 0; i < 9; i++)
            {
                var near = tile.Offset(i % 3 - 1, i / 3 - 1);
                if (simulation.Map.Contains(near) && simulation.Map[near] == TileType.House) return true;
            }
            return false;
        }

        /// <summary>A young tree on each pavement.</summary>
        private void DrawStreetTrees(TileCoord tile, Vector3 at, Vector3 along)
        {
            int number = TreeKinds[Mix(tile.X, tile.Y, 71) % TreeKinds.Length];
            if (!models.Has(number)) return;
            var across = Vector3.Cross(Vector3.up, along.normalized);
            foreach (float side in new[] { -0.4f, 0.4f })
            {
                var tree = models.Add(number, parent, at + across * side);
                tree.gameObject.AddComponent<Standing>();
                tree.localScale = Vector3.one * 0.45f;
            }
        }

        /// <summary>Whether the road runs straight across a tile from side to side, and which way.</summary>
        private bool StraightThrough(TileCoord tile, out Vector3 along)
        {
            along = Vector3.forward;
            int count = 0;
            var sum = Vector3.zero;
            foreach (var next in RoadArms(tile))
            {
                var way = Centre(next) - Centre(tile);
                if (way.x != 0f && way.z != 0f) return false;
                count++;
                sum += way;
                along = way;
            }
            return count == 2 && sum == Vector3.zero;
        }

        /// <summary>One model for track that runs straight from side to side, as most does.</summary>
        private bool DrawStraightTrack(TileCoord tile, RailLeg leg, Vector3 at)
        {
            if (!HasModel(StraightTrack) || leg.Out != Track.Opposite(leg.In)) return false;
            foreach (float t in new[] { 0.25f, 0.75f })
            {
                // Next to a bend the track leans into it.
                simulation.TrackPoint(leg, t, out float x, out float y, out _, out _);
                var off = new Vector3(x + 0.5f, 0f, y + 0.5f) - Vector3.Lerp(at + Edge(leg.In), at + Edge(leg.Out), t);
                if (off.sqrMagnitude > 0.00001f) return false;
            }
            bool east = leg.In == Side.East || leg.In == Side.West;
            Put(StraightTrack, at + Vector3.up * (east ? 0.0004f : 0f), Edge(leg.Out)); // apart where two cross
            return true;
        }

        private bool DrawDepotModel(TileCoord tile, Vector3 at, Side door)
        {
            if (!HasModel(RailDepot)) return false;
            int own = RailKind(simulation.Map.RailTypeAt(tile)) + RailDepot;
            Put(HasModel(own) ? own : RailDepot, at, Edge(door));
            if (simulation.Map.TrackAt(tile) == TrackPieces.None && models.Has(StraightTrack)) Put(StraightTrack, at + Vector3.up * OnDeck, Edge(door));
            return true;
        }

        private bool DrawRoadDepotModel(TileCoord tile, Vector3 at)
        {
            if (!HasModel(RoadDepot)) return false;
            var facing = simulation.RoadDepotEntrance(tile, out var road) ? Centre(road) - at : Vector3.back;
            if (models.Has(RoadArm)) Put(RoadArm, at + Vector3.up * OnDeck, facing);
            Put(RoadDepot, at, facing);
            return true;
        }

        /// <summary>The station building half way along each platform, and other kinds of platform beside it.</summary>
        private bool DrawStationModel(TileCoord tile, Vector3 at)
        {
            if (!HasModel(StationHouse)) return false;
            var station = simulation.RailStationAt(tile);
            bool east = (station.AxisAt(tile, simulation.Map) & TrackPieces.WestEast) != 0;
            var back = east ? Side.West : Side.South;
            int place = 0, length = station.PlatformLength(tile);
            var level = station.LevelAt(tile);
            for (var next = Track.Next(tile, back); place < length - 1 && station.Covers(next) && station.LevelAt(next) == level;
                next = Track.Next(next, back)) place++;

            int middle = length / 2;
            int number = place == middle ? StationHouse : place > 0 && place < length - 1 && (place - middle) % 2 != 0 ? PlatformArches : OpenPlatforms;
            Put(number, at, east ? Vector3.right : Vector3.forward);
            return true;
        }

        private bool DrawBusStopModel(TileCoord tile, Vector3 at) => DrawStopModel(tile, at, BusStopModel, BusSign, Vector3.forward);

        private bool DrawTruckStopModel(TileCoord tile, Vector3 at) => DrawStopModel(tile, at, TruckStopModel, TruckSign, Vector3.back);

        /// <summary>Shelters beside a straight road. Where roads meet there is only room for a sign in a corner.</summary>
        private bool DrawStopModel(TileCoord tile, Vector3 at, int stop, int sign, Vector3 corner)
        {
            if (!HasModel(stop) || !models.Has(sign)) return false;
            if (StraightThrough(tile, out var along)) Put(stop, at, along);
            else Put(sign, at, corner);
            return true;
        }

        private bool DrawSignalModel(TileCoord tile, Signal signal)
        {
            if (!HasModel(RedSignal)) return false;
            // Beside the middle of the track, which may cut across a corner of the tile.
            var at = Centre(tile);
            var facing = Edge(signal.Facing);
            var ends = (a: signal.Facing, b: signal.Facing);
            foreach (var piece in Track.All)
            {
                if ((simulation.Map.TrackAt(tile) & piece) == 0) continue;
                Track.Ends(piece, out var a, out var b);
                if (a != signal.Facing && b != signal.Facing) continue;
                ends = (a, b);
                var entry = a == signal.Facing ? b : a;
                simulation.TrackPoint(new RailLeg(tile, entry, signal.Facing), 0.5f, out float x, out float y, out float alongX, out float alongY);
                at = new Vector3(x + 0.5f, 0f, y + 0.5f);
                facing = new Vector3(alongX, 0f, alongY);
                break;
            }
            if (!DrawSignalHeads(signal, at, facing, ends.a, ends.b, out var shown)) return false;
            // Where a tile has two tracks, the second signal's lamps go in the list beside.
            if (!lamps.ContainsKey(tile)) lamps[tile] = shown;
            else
            {
                if (!freeLamps.TryGetValue(tile, out var list)) freeLamps.Add(tile, list = new List<SignalLamps>());
                list.Add(shown);
            }
            return true;
        }

        /// <summary>A signal on raised or sunken track, half way along its piece.</summary>
        private void DrawFreeSignal(FreeTrack free, Signal signal)
        {
            var leg = new RailLeg(free.Tile, free.Other(signal.Facing), signal.Facing, free);
            simulation.TrackPoint(leg, 0.5f, out float x, out float y, out float alongX, out float alongY);
            var at = new Vector3(x + 0.5f, simulation.LegHeight(leg, 0.5f) * LevelHeight, y + 0.5f);
            if (!HasModel(RedSignal) || !DrawSignalHeads(signal, at, new Vector3(alongX, 0f, alongY), free.A, free.B, out var shown))
            {
                DrawSignal(at, signal);
                return;
            }
            shown.Free = free;
            if (!freeLamps.TryGetValue(free.Tile, out var list)) freeLamps.Add(free.Tile, list = new List<SignalLamps>());
            list.Add(shown);
        }

        /// <summary>Lamps and arms are switched as trains come and go.</summary>
        private static void KeepApart(SignalLamps shown)
        {
            foreach (var lamp in new[] { shown.Red, shown.Green, shown.BackRed, shown.BackGreen })
            {
                if (lamp != null) lamp.AddComponent<KeptApart>();
            }
        }

        private bool DrawSignalHeads(Signal signal, Vector3 at, Vector3 facing, Side a, Side b, out SignalLamps shown)
        {
            shown = new SignalLamps { Facing = signal.Facing, Block = signal.IsBlock };
            var other = signal.Facing == a ? b : a;
            bool arms = signal.Semaphore && HasModel(Semaphore);
            if (arms)
            {
                int kind = Semaphore + 2 * (int)signal.Type;
                shown.Red = PutSignal(kind, at, facing).gameObject;
                shown.Green = PutSignal(kind + 1, at, facing).gameObject;
                shown.Green.SetActive(false);
                if (signal.OneWay) PutSignal(SignalBoard, at, facing);
                else if (signal.IsBlock)
                {
                    shown.BackRed = PutSignal(kind, at, -facing).gameObject;
                    shown.BackGreen = PutSignal(kind + 1, at, -facing).gameObject;
                    shown.BackGreen.SetActive(false);
                    shown.Back = other;
                }
            }
            else if (signal.IsBlock && HasModel(BlockSignal))
            {
                PutBlockHead(signal.Type, at, facing, out shown.Red, out shown.Green);
                if (signal.OneWay) PutSignal(SignalBoard, at, facing);
                else
                {
                    // Turned round, it stands on the other side of the track, for trains going back.
                    PutBlockHead(signal.Type, at, -facing, out shown.BackRed, out shown.BackGreen);
                    shown.Back = other;
                }
            }
            else if (signal.IsBlock) return false;
            else
            {
                int kind = signal.OneWay ? Own : 0;
                shown.Red = PutSignal(kind + RedSignal, at, facing).gameObject;
                shown.Green = PutSignal(kind + GreenSignal, at, facing).gameObject;
                shown.Green.SetActive(false);
            }
            KeepApart(shown);
            return true;
        }

        /// <summary>
        /// A path signal is green while a train has a path reserved past it, and a block signal
        /// while its block lets a train in. Red otherwise.
        /// </summary>
        private void RefreshSignals()
        {
            // Following a block takes a moment, so only some are looked at again each frame.
            int stride = Mathf.Max(1, lamps.Count / BlockSignalsPerFrame), place = 0;
            signalTurn = (signalTurn + 1) % stride;
            foreach (var pair in lamps)
            {
                var shown = pair.Value;
                if (shown.Block && place++ % stride != signalTurn) continue;
                Light(pair.Key, shown);
            }
            foreach (var pair in freeLamps)
            {
                foreach (var shown in pair.Value) Light(pair.Key, shown);
            }
            RefreshSpanSignals();
        }

        private void Light(TileCoord tile, SignalLamps shown)
        {
            if (shown.Block)
            {
                Show(shown.Red, shown.Green, Green(shown.Facing));
                if (shown.BackRed != null) Show(shown.BackRed, shown.BackGreen, Green(shown.Back));
                return;
            }
            bool green = false;
            foreach (var train in simulation.Trains) green |= train.WillPass(tile, shown.Facing, shown.Free);
            Show(shown.Red, shown.Green, green);

            bool Green(Side way) => shown.Free != null ? simulation.BlockSignalGreen(shown.Free, way) : simulation.BlockSignalGreen(tile, way);
        }

        private Span tried;
        private BridgeKind triedKind;

        private BridgeKind KindShown(Span span) => span == tried ? triedKind : span.Bridge;

        /// <summary>Draws a bridge as another kind, to show what replacing it would give. Null puts it back.</summary>
        public void TryBridge(Span span, BridgeKind kind)
        {
            if (span == tried && (span == null || kind == triedKind)) return;
            var before = tried;
            tried = span;
            triedKind = kind;
            if (before != null && before != span) Redraw(before);
            if (span != null) Redraw(span);

            void Redraw(Span one)
            {
                DrawTile(one.A);
                DrawTile(one.B);
                foreach (var tile in one.Between()) DrawTile(tile);
            }
        }

        /// <summary>The stretch of a bridge over one tile, on pillars that leave the middle below free.</summary>
        private bool DrawBridgeModel(TileCoord tile, Span span, Vector3 deck)
        {
            int number = BridgeDeck(tile, span, out bool turned);
            if (!HasModel(number)) return false;
            var along = Edge(span.Inward(span.A));
            int pillar = KindShown(span) == BridgeKind.Wooden ? WoodenPillar : BridgePillar;
            Put(number, deck, turned ? -along : along);
            Put(span.Road ? StraightRoad : StraightTrack, deck + Vector3.up * OnDeck, along);
            if (!span.Road && simulation.Map.RailTypeAt(span.A) == RailType.Electric)
            {
                int wired = parent.childCount;
                Bar(deck + Vector3.up * WireHeight, along, new Vector3(0.012f, 0.012f, 1f), Mast);
                Mark(parent, wired, SeeKind.Wires);
            }

            foreach (float side in new[] { -0.5f, 0.5f })
            {
                var top = deck - along * 0.92f + new Vector3(along.z, 0f, along.x) * side + Vector3.down * 0.08f;
                float ground = GroundHeight(top);
                for (; top.y > ground; top += Vector3.down * LevelHeight) Put(pillar, top, along);
            }
            return true;
        }

        /// <summary>The model of one tile of a bridge, and whether it faces back towards the start.</summary>
        private int BridgeDeck(TileCoord tile, Span span, out bool turned)
        {
            // Tiles from the first one after the ramp, and how many there are between the ramps.
            int place = Mathf.Abs(tile.X - span.A.X) + Mathf.Abs(tile.Y - span.A.Y) - 1, count = span.Length - 1;
            bool first = place == 0, last = place == count - 1, road = span.Road;
            turned = false;
            switch (KindShown(span))
            {
                case BridgeKind.Wooden:
                    return road ? 2533 : 2541;
                case BridgeKind.Concrete:
                    return road ? 2445 : 2437;
                case BridgeKind.ConcreteSuspension:
                case BridgeKind.SteelSuspension:
                case BridgeKind.FastSuspension:
                    // Each pair of tiles shares the towers between them. The first of the two carries them.
                    turned = place % 2 == 1;
                    return (road ? 2453 : 2469) + (turned ? 1 : 0);
                case BridgeKind.Cantilever:
                case BridgeKind.StrongCantilever:
                case BridgeKind.FastCantilever:
                    turned = last;
                    return (road ? 2513 : 2507) + (first || last ? 0 : 1);
                case BridgeKind.Tubular:
                case BridgeKind.FastTubular:
                case BridgeKind.Silicon:
                    turned = last;
                    return (road ? 2575 : 2569) + (first || last ? 0 : 1);
                default:
                    return road ? RoadGirders : RailGirders;
            }
        }

        private bool DrawSpanEndModel(TileCoord tile, Span span, Vector3 inward)
        {
            if (!HasModel(RoadTunnel)) return false;
            var at = Centre(tile);
            float deck = span.Level * LevelHeight;
            var way = inward;
            float low = deck;
            if (span.Tunnel) Put(span.Road ? RoadTunnel : RailTunnel, at + Vector3.up * deck, inward);
            else
            {
                int ramp = span.Road ? RoadRamp : RailRamp;
                low = GroundHeight(at - inward);
                bool climbs = deck - low > 0.01f;
                // From the top of a slope the deck starts level, on a solid footing.
                Put(climbs ? ramp : Own + ramp, at + Vector3.up * low, inward);
                way = inward * 2f + Vector3.up * (deck - low);
            }
            Put(span.Road ? StraightRoad : StraightTrack, at + Vector3.up * ((low + deck) / 2f + OnDeck), way, way.magnitude * 1.01f);
            return true;
        }
    }
}
