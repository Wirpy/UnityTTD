using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Places the models that tools/models/scenery.py makes. Each method returns false without
    /// them, and the plain shapes are used.
    /// </summary>
    public partial class WorldView
    {
        private const int BlockSignal = Own + 100, SignalBoard = Own + 120;
        private const int RailWaypointModel = Own + 130, RoadWaypointModel = Own + 131, OneWayModel = Own + 132;
        private const int Rocks = 4023, MoreRocks = Own + 140, Rough = 4000, MoreRough = Own + 141;
        private const int ElectricMast = Own + 150;
        private const int Semaphore = Own + 190;
        private const int AqueductModel = Own + 160, AqueductEnd = Own + 161, AqueductPier = Own + 162;
        private const int TramBed = Own + 170, TramArm = Own + 171, TramRailsModel = Own + 172;
        private const int Runway = 2645, Threshold = 2649, Apron = Own + 180;
        private const int StatueModel = 2632, RoadWorksModel = 1414, ZeppelinWreck = 3907;
        private const int SmallSubmarine = 3910, LargeSubmarine = 3914;

        /// <summary>Where the wire hangs over electric rail, at the top of the engines' pantographs.</summary>
        private const float WireHeight = 0.35f;

        /// <summary>The most block signals whose lamps are worked out again in one frame.</summary>
        private const int BlockSignalsPerFrame = 8;

        private readonly Dictionary<TileCoord, SpanLamps> spanLamps = new Dictionary<TileCoord, SpanLamps>();
        private int signalTurn;

        private struct SpanLamps
        {
            public GameObject Red, Green;
            public Span Span;
        }

        /// <summary>The red and the green head of a block signal that faces a way.</summary>
        private void PutBlockHead(SignalType type, Vector3 at, Vector3 facing, out GameObject red, out GameObject green)
        {
            int number = BlockSignal + 2 * ((int)type - (int)SignalType.Block);
            red = Put(number, at, facing).gameObject;
            green = Put(number + 1, at, facing).gameObject;
            green.SetActive(false);
        }

        private static void Show(GameObject red, GameObject green, bool go)
        {
            if (green.activeSelf == go) return;
            green.SetActive(go);
            red.SetActive(!go);
        }

        /// <summary>The signal at the entrance of a signalled bridge or tunnel, and along a bridge.</summary>
        private bool DrawSpanSignalModel(TileCoord tile, Span span, Vector3 at, Side facing)
        {
            if (!HasModel(RedSignal)) return false;
            bool arms = simulation.IsSignalled(span, out var entrance) && simulation.IsSemaphoreSpan(entrance) && HasModel(Semaphore);
            var lamps = new SpanLamps
            {
                Red = PutSignal(arms ? Semaphore : Own + RedSignal, at, Edge(facing)).gameObject,
                Green = PutSignal(arms ? Semaphore + 1 : Own + GreenSignal, at, Edge(facing)).gameObject,
                Span = span,
            };
            if (arms) PutSignal(SignalBoard, at, Edge(facing));
            lamps.Red.AddComponent<KeptApart>();
            lamps.Green.AddComponent<KeptApart>();
            lamps.Green.SetActive(false);
            spanLamps[tile] = lamps;
            return true;
        }

        /// <summary>Green while no train is on its way over or through.</summary>
        private void RefreshSpanSignals()
        {
            foreach (var lamps in spanLamps.Values)
            {
                Show(lamps.Red, lamps.Green, !simulation.SpanTaken(lamps.Span));
            }
        }

        private bool DrawWaypointModel(TileCoord tile, Vector3 at)
        {
            if (simulation.IsRailWaypoint(tile))
            {
                if (!HasModel(RailWaypointModel)) return false;
                bool east = (simulation.Map.TrackAt(tile) & TrackPieces.WestEast) != 0;
                Put(RailWaypointModel, at, east ? Vector3.right : Vector3.forward);
                return true;
            }
            if (!HasModel(RoadWaypointModel)) return false;
            StraightThrough(tile, out var along);
            Put(RoadWaypointModel, at, along);
            return true;
        }

        private bool DrawCoverModel(TileCoord tile, Vector3 at, bool rocks, float size = 1f)
        {
            bool other = Mix(tile.X, tile.Y, 40) % 2 == 0;
            int number = rocks ? (other ? MoreRocks : Rocks) : (other ? MoreRough : Rough);
            if (!HasModel(number)) return false;
            // Turned one of four ways, so that neighbours differ.
            var model = Put(number, at, Quaternion.Euler(0f, 90f * (Mix(tile.X, tile.Y, 41) % 4), 0f) * Vector3.forward);
            model.localScale *= size;
            return true;
        }

        /// <summary>A stretch of an aqueduct over one tile, on a pier at its near edge.</summary>
        private bool DrawAqueductModel(Vector3 deck, Vector3 along)
        {
            if (!HasModel(AqueductModel)) return false;
            Put(AqueductModel, deck, along);
            var top = deck - along * 0.8f + Vector3.down * 0.11f;
            float ground = GroundHeight(top);
            for (; top.y > ground; top += Vector3.down * LevelHeight) Put(AqueductPier, top, along);
            return true;
        }

        private bool DrawAirportGround(Airport airport, TileCoord cell, Vector3 at)
        {
            if (!HasModel(Apron)) return false;
            bool runway = airport.IsRunway(cell.Y), end = cell.X == 0 || cell.X == airport.Width - 1;
            Put(!runway ? Apron : end ? Threshold : Runway, at, cell.X == 0 ? Vector3.right : Vector3.left);
            return true;
        }

        private Transform SubmarineShape(bool big)
        {
            var boat = new GameObject(big ? "Large submarine" : "Submarine").transform;
            boat.SetParent(transform, false);
            int number = big ? LargeSubmarine : SmallSubmarine;
            if (HasModel(number))
            {
                models.Add(number, boat, Vector3.zero);
                return boat;
            }
            parent = boat;
            var steel = new Color(0.25f, 0.28f, 0.3f);
            var size = Vector3.one * (big ? 1.3f : 0.9f);
            Shape(PrimitiveType.Sphere, Vector3.zero, Vector3.Scale(size, new Vector3(0.28f, 0.18f, 0.85f)), steel);
            Shape(PrimitiveType.Cube, Vector3.Scale(size, new Vector3(0f, 0.13f, 0.05f)), Vector3.Scale(size, new Vector3(0.1f, 0.14f, 0.2f)), steel);
            return boat;
        }
    }
}
