using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>How fast a train can climb, and what happens when two things meet.</summary>
    public partial class Simulation
    {
        /// <summary>Tonnes of an empty carriage or wagon, and of one unit of cargo and one passenger.</summary>
        private const float CarTonnes = 20f, CargoTonnes = 1f, PassengerTonnes = 0.08f;
        /// <summary>Metres a second to one tile a second, going by OpenTTD's speed numbers.</summary>
        private const float MetresPerTile = 25f;
        /// <summary>How much of its weight holds a train back: always, and more going uphill.</summary>
        private const float Rolling = 0.004f, Climbing = 0.03f;
        private const float SlowestClimb = 0.2f;
        /// <summary>How fast speed goes on a climb, in tiles a second each second.</summary>
        private const float Losing = 1.5f;
        /// <summary>
        /// How fast speed comes, in tiles a second each second: this much for each horsepower per
        /// tonne, less the faster it already goes, and never outside the two limits.
        /// </summary>
        private const float Pull = 0.07f, SlowestStart = 0.03f, QuickestStart = 0.5f;
        /// <summary>How close two fronts must be to hit.</summary>
        private const float Touching = 0.35f;
        private const float WreckSeconds = 60f;

        /// <summary>
        /// The speed for this step. It builds up from a standstill towards the slowest engine's top
        /// speed, and is held down on a climb, a bend or a bridge.
        /// </summary>
        private float Speed(Train train)
        {
            float best = train.TopSpeed;
            float climb = ClimbLimit(train);
            if (train.Pace > climb) train.Pace = Math.Max(climb, train.Pace - Losing * StepSeconds);
            else train.Pace = Math.Min(Math.Min(best, climb), train.Pace + Acceleration(train) * StepSeconds);
            train.Pace = Math.Min(train.Pace, Math.Min(BendSpeedLimit(train), BridgeSpeedLimit(train)));
            return train.Pace;
        }

        /// <summary>
        /// As in OpenTTD, a strong engine on a light train gets away quickly, and a long loaded one
        /// slowly. Going faster, the same power adds speed more slowly.
        /// </summary>
        private float Acceleration(Train train)
        {
            int power = PowerAtFront(train);
            if (power <= 0) return QuickestStart;
            float pace = Math.Max(0.5f, train.Pace);
            float pull = Pull * power / Weight(train, Settings.freightWeight) / pace;
            // At low speed an engine cannot use all its power: its wheels would slip.
            var track = TrackAtFront(train);
            if (track != RailType.Maglev)
            {
                float wanted = power * 746f / (pace * MetresPerTile), most = train.TractiveEffortOn(track) * 1000f;
                if (wanted > most) pull *= most / wanted;
            }
            return Math.Max(SlowestStart, Math.Min(QuickestStart, pull));
        }

        /// <summary>Engines give what they can on the rail the front is on.</summary>
        private int PowerAtFront(Train train) => train.PowerOn(TrackAtFront(train));

        private RailType TrackAtFront(Train train)
        {
            var front = train.Path[Math.Max(0, Math.Min(train.Path.Count - 1, (int)train.Head))];
            return front.Free != null ? front.Free.RailType : Map.RailTypeAt(front.Span != null ? front.Span.A : front.Tile);
        }

        /// <summary>Tonnes of the whole train with what is aboard.</summary>
        internal static float Weight(Train train, int freight = 1)
        {
            float weight = train.Engine.weight + train.Passengers * PassengerTonnes + train.EngineMailLoad * CargoTonnes;
            foreach (var wagon in train.Wagons)
            {
                // As in OpenTTD, everything but people and mail counts as freight.
                bool heavy = !wagon.IsEngine && !wagon.IsCarriage && wagon.CargoId != Mail;
                weight += wagon.IsEngine ? wagon.Engine.weight : CarTonnes + wagon.Load * CargoTonnes * (heavy ? Math.Max(1, freight) : 1);
            }
            return Math.Max(1f, weight);
        }

        /// <summary>
        /// The heaviest train, in tonnes, that this pull in kilonewtons takes up a slope with all of
        /// it on the slope. A heavier one crawls, whatever the power.
        /// </summary>
        public static float HeaviestUpHill(float kilonewtons) => kilonewtons / (9.81f * (Rolling + Climbing));

        /// <summary>Tonnes of a train as this game counts them on a climb.</summary>
        public float LoadedWeight(Train train) => Weight(train, Settings.freightWeight);

        /// <summary>
        /// The most an engine's power can do with this much of the train on the way up. A train
        /// with nothing on a slope has no limit.
        /// </summary>
        public float ClimbLimit(Train train)
        {
            int climbing = 0;
            for (int car = 0; car < train.Units; car++)
            {
                if (!train.GetCar(car, out var leg, out _) || leg.Span != null || leg.Free == null && Map.SpanAt(leg.Tile) != null) continue;
                if (LegHeight(leg, 1f) > LegHeight(leg, 0f)) climbing++;
            }
            if (climbing == 0) return float.MaxValue;
            int power = PowerAtFront(train);
            if (power <= 0) return float.MaxValue;

            float holding = Weight(train, Settings.freightWeight) * 1000f * 9.81f * (Rolling + Climbing * climbing / train.Units);
            var track = TrackAtFront(train);
            // Too heavy for its engines to grip: it crawls, whatever their power.
            if (track != RailType.Maglev && holding > train.TractiveEffortOn(track) * 1000f) return SlowestClimb;
            float speed = power * 746f / holding / MetresPerTile;
            return Math.Max(SlowestClimb, speed);
        }

        /// <summary>Tells a waiting train to go on past the signal, whatever is in the way.</summary>
        public CommandResult IgnoreSignal(Train train)
        {
            if (train.State != TrainState.Waiting) return CommandResult.Fail("The train is not waiting at a signal.");
            train.Forced = true;
            return CommandResult.Success;
        }

        /// <summary>Where the front of an engine is on the map.</summary>
        private void Front(Train train, out float x, out float y, out Span span)
        {
            int index = Math.Max(0, Math.Min(train.Path.Count - 1, (int)train.Head));
            PointOn(train.Path[index], train.Head - index, out x, out y);
            span = train.Path[index].Span;
        }

        /// <summary>Whether two legs are near enough in height for what is on them to collide.</summary>
        private bool LevelWith(RailLeg first, float at, RailLeg second, float other) =>
            first.Span == second.Span && (first.Free == null && second.Free == null || Math.Abs(LegHeight(first, at) - LegHeight(second, other)) < 0.75f);

        private static void PointOn(RailLeg leg, float fraction, out float x, out float y)
        {
            Track.Offset(leg.In, out int inX, out int inY);
            Track.Offset(leg.Out, out int outX, out int outY);
            fraction = Math.Max(0f, Math.Min(1f, fraction));
            x = leg.Tile.X + 0.5f * (inX * (1f - fraction) + outX * fraction);
            y = leg.Tile.Y + 0.5f * (inY * (1f - fraction) + outY * fraction);
        }

        private void CheckCollisions()
        {
            foreach (var train in trains)
            {
                if (train.State == TrainState.InDepot || train.State == TrainState.Crashed || train.Path.Count == 0) continue;
                Front(train, out float x, out float y, out var span);
                var leading = train.Path[Math.Max(0, Math.Min(train.Path.Count - 1, (int)train.Head))];
                if (train.State == TrainState.Running && leading.Free == null) RunOver(x, y, span);
                if (!train.Reckless) continue;

                foreach (var other in trains)
                {
                    if (other == train || other.State == TrainState.InDepot || other.Path.Count == 0 || !Hits(x, y, leading, train.Head - (int)train.Head, other)) continue;
                    int dead = Crash(train) + Crash(other);
                    Cargo.Announce($"Train crash! {dead} die in the collision.", NewsKind.Accident, new TileCoord((int)Math.Round(x), (int)Math.Round(y)));
                    PunishStations(new TileCoord((int)Math.Round(x), (int)Math.Round(y)));
                    break;
                }
            }
        }

        private bool Hits(float x, float y, RailLeg leg, float fraction, Train other)
        {
            // Along the whole of the other train.
            float length = Math.Min(other.Head, other.Length);
            for (float back = 0f; back <= length; back += 0.25f)
            {
                float at = other.Head - back;
                int index = Math.Max(0, Math.Min(other.Path.Count - 1, (int)at));
                if (!LevelWith(leg, fraction, other.Path[index], at - index)) continue;
                PointOn(other.Path[index], at - index, out float ox, out float oy);
                if ((ox - x) * (ox - x) + (oy - y) * (oy - y) < Touching * Touching) return true;
            }
            return false;
        }

        /// <summary>Wrecks a train and returns how many were aboard, the crew included.</summary>
        private int Crash(Train train)
        {
            if (train.State == TrainState.Crashed) return 0;
            int dead = 2 + train.Passengers;
            train.State = TrainState.Crashed;
            train.Wreck = WreckSeconds;
            train.Started = false;
            train.Riding.Clear();
            foreach (var wagon in train.Wagons) wagon.Aboard.Clear();
            return dead;
        }

        /// <summary>A road vehicle still on a level crossing when a train arrives is destroyed.</summary>
        private void RunOver(float x, float y, Span span)
        {
            if (span != null) return;
            var tile = new TileCoord((int)Math.Round(x), (int)Math.Round(y));
            if (!Map.IsCrossing(tile)) return;
            RunOver(buses, x, y, "bus");
            RunOver(trucks, x, y, "truck");
            RunOver(trams, x, y, "tram");
        }

        private void RunOver<T>(List<T> vehicles, float x, float y, string name) where T : RoadVehicle
        {
            for (int i = vehicles.Count - 1; i >= 0; i--)
            {
                var vehicle = vehicles[i];
                if (vehicle.GoingToDepot && vehicle.InDepot) continue;
                vehicle.GetSegment(out var from, out var to, out var fraction);
                if (from.ManhattanDistance(to) > 2 || vehicle.OffTheGround) continue;
                float vx = from.X + (to.X - from.X) * fraction, vy = from.Y + (to.Y - from.Y) * fraction;
                if ((vx - x) * (vx - x) + (vy - y) * (vy - y) >= 0.45f * 0.45f) continue;
                vehicles.RemoveAt(i);
                Explode(vx + 0.5f, vy + 0.5f);
                Saw(SightKind.Wreck, vx + 0.5f, vy + 0.5f);
                Cargo.Announce($"A {name} has been destroyed by a train at a level crossing.", NewsKind.Accident, new TileCoord((int)Math.Round(x), (int)Math.Round(y)));
                PunishStations(new TileCoord((int)Math.Round(x), (int)Math.Round(y)));
            }
        }

        /// <summary>As in OpenTTD, an accident lowers the rating of the stations around it.</summary>
        private void PunishStations(TileCoord where)
        {
            foreach (var station in Stations)
            {
                if (station.Tile.ManhattanDistance(where) <= Settings.accidentReachTiles) station.Punish(160);
            }
            foreach (var station in Cargo.Stations)
            {
                if (station.Tile.ManhattanDistance(where) <= Settings.accidentReachTiles) station.Punish(160);
            }
        }
    }
}
