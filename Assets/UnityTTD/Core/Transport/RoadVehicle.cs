using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A vehicle on the road. It drives out of a depot to its first stop, then back and forth
    /// between two stops, and goes back to a depot to be sold. It queues behind vehicles that
    /// are standing at a stop.
    /// </summary>
    public abstract partial class RoadVehicle
    {
        /// <summary>How close two vehicles in a queue stand, in tiles.</summary>
        private const float QueueGap = 0.5f;
        /// <summary>A vehicle stuck this long drives through, so that nothing jams for ever.</summary>
        private const float GiveUpSeconds = 40f;

        private enum Phase { LeavingDepot, Running, ToService, FromService, GoingHome, InDepot }

        /// <summary>Reliability is counted out of this.</summary>
        private const int FullReliability = 65535;
        private const int NewReliability = FullReliability * 80 / 100;
        private const int ReliabilityLostPerDay = 80;
        /// <summary>How much steadier vehicles are when breakdowns are set to reduced.</summary>
        private const int ReducedBonus = 26214;

        private readonly List<TileCoord> route;
        private List<TileCoord> path;
        private Phase phase;
        private bool forward = true;
        private float blocked;
        private bool held;

        private int reliability = NewReliability;
        private int daysSinceService;
        private int breakdownRisk;
        private float dayTimer;
        private float untilBreakdown;
        private float repairTime;
        private float brokenFor;
        private float leftAt;
        private float savedPosition;
        private bool savedForward;

        public bool BrokenDown => brokenFor > 0f;
        /// <summary>What the vehicle can be sold for. It falls as it ages.</summary>
        public double Value { get; private set; }
        /// <summary>The id of the company that owns it.</summary>
        public int Owner { get; internal set; }
        private int daysOwned;
        /// <summary>0 to 100. Falls with use; a visit to a depot restores it.</summary>
        public int ReliabilityPercent => reliability * 100 / FullReliability;

        /// <summary>Says a tile may not be driven onto, such as a level crossing with a train coming.</summary>
        public Func<TileCoord, bool> TileClosed { get; set; }

        /// <summary>The fastest it may go from one tile of its path to the next, such as over a bridge.</summary>
        public Func<TileCoord, TileCoord, float> SpeedLimit { get; set; }

        /// <summary>Distance travelled along the current path, in tiles.</summary>
        public float Position { get; private set; }
        /// <summary>Standing still, loading or queueing.</summary>
        public bool Stopped { get; private set; }
        public bool GoingToDepot => phase == Phase.GoingHome || phase == Phase.InDepot;
        internal bool InDepot => phase == Phase.InDepot;
        private bool Waiting => phase == Phase.LeavingDepot && Position <= 0f;
        private bool Indoors => InDepot || Waiting;

        protected RoadVehicle(List<TileCoord> route, double value)
        {
            Value = value;
            if (route == null || route.Count < 2) throw new ArgumentException("A route needs at least two tiles.", nameof(route));
            this.route = route;
            path = route;
            phase = Phase.Running;
        }

        /// <summary>Starts the vehicle in a depot; the path leads from there to the first stop.</summary>
        internal void StartFrom(List<TileCoord> fromDepot)
        {
            path = fromDepot;
            phase = Phase.LeavingDepot;
            Position = 0f;
        }

        /// <summary>Turns for home. The path starts with the two tiles the vehicle is between.</summary>
        internal void GoHome(List<TileCoord> toDepot, float fraction)
        {
            path = toDepot;
            phase = Phase.GoingHome;
            brokenFor = 0f;
            forward = true;
            held = false;
            Position = fraction;
        }

        internal bool WantsService(GameSettings settings) =>
            phase == Phase.Running && !held && !BrokenDown && settings.serviceIntervalDays > 0 &&
            daysSinceService > settings.serviceIntervalDays;

        /// <summary>Drives to a depot and back to where it left its route.</summary>
        internal void GoForService(List<TileCoord> toDepot, float fraction)
        {
            savedPosition = Position;
            savedForward = forward;
            leftAt = fraction;
            path = toDepot;
            phase = Phase.ToService;
            forward = true;
            Position = fraction;
        }

        public bool Uses(TileCoord tile) => path.Contains(tile) || (!GoingToDepot && route.Contains(tile));

        /// <summary>Where the vehicle is now: between the two tiles, this far (0 to 1) from the first of them.</summary>
        public void GetSegment(out TileCoord from, out TileCoord to, out float fraction)
        {
            int index = Math.Min((int)Position, path.Count - 2);
            fraction = Position - index;
            from = path[forward ? index : index + 1];
            to = path[forward ? index + 1 : index];
            if (!forward) fraction = 1f - fraction;
        }

        /// <summary>Called once a game day. Every eighth day the vehicle loses 1/256 of its value.</summary>
        internal void AgeOneDay()
        {
            if (++daysOwned % 8 == 0) Value -= Value / 256;
        }

        protected abstract float TilesPerSecond(GameSettings settings);

        /// <summary>Unloads at one end of the route, and returns the money earned.</summary>
        protected abstract double Arrive(bool atFarEnd, GameSettings settings);

        /// <summary>
        /// Asked every step while on the route. Returning true keeps the vehicle where it is,
        /// for example while it loads. Money earned meanwhile goes in <paramref name="earned"/>.
        /// </summary>
        protected virtual bool HeldAtStop(float seconds, bool atFirstEnd, GameSettings settings, ref double earned) => false;

        protected virtual void Age(float seconds) { }

        /// <summary>Advances the vehicle and returns the money earned during this step.</summary>
        internal double Tick(float seconds, GameSettings settings, IEnumerable<RoadVehicle> others, Random random)
        {
            Age(seconds);
            if (phase == Phase.InDepot) return 0;
            if (!Waiting) Wear(seconds, settings, random);

            double earned = 0;
            if (BrokenDown)
            {
                brokenFor -= seconds;
                Stopped = true;
                return earned;
            }
            held = phase == Phase.Running && HeldAtStop(seconds, forward && Position <= 0f, settings, ref earned);
            if (held)
            {
                Stopped = true;
                return earned;
            }

            // One leaves the depot at a time.
            if (Waiting && DoorBlocked(others))
            {
                Stopped = true;
                return earned;
            }

            GetSegment(out var here, out var next, out var fraction);
            float speed = TilesPerSecond(settings);
            if (SpeedLimit != null) speed = Math.Min(speed, SpeedLimit(here, next));
            float step = speed * seconds;
            float room = blocked < GiveUpSeconds ? RoomAhead(others) : step;
            // Never give up on a closed tile: wait at its edge. A vehicle already on it drives off.
            if (TileClosed != null && fraction <= 0.5f && TileClosed(next))
                room = Math.Min(room, (0.49f - fraction) * PathFinder.StepLength(here, next));
            Stopped = room < step;
            if (Stopped)
            {
                blocked += seconds;
                step = Math.Max(0f, room);
            }
            else blocked = 0f;

            float end = path.Count - 1;
            float start = phase == Phase.FromService ? leftAt : 0f;
            Drive(step, start, end);
            if (forward ? Position < end : Position > start) return earned;

            if (phase == Phase.GoingHome) phase = Phase.InDepot;
            else if (phase == Phase.ToService)
            {
                Service(settings);
                phase = Phase.FromService;
                forward = false;
            }
            else if (phase == Phase.FromService)
            {
                path = route;
                phase = Phase.Running;
                Position = savedPosition;
                forward = savedForward;
            }
            else if (phase == Phase.LeavingDepot)
            {
                path = route;
                phase = Phase.Running;
                Position = 0f;
            }
            else
            {
                earned += Arrive(forward, settings);
                forward = !forward;
            }
            return earned;
        }

        /// <summary>Moves along the path. A diagonal step is longer, so it takes longer.</summary>
        private void Drive(float distance, float start, float end)
        {
            while (distance > 0f && (forward ? Position < end : Position > start))
            {
                int index = forward ? (int)Position : (int)Math.Ceiling(Position) - 1;
                float length = PathFinder.StepLength(path[index], path[index + 1]);
                float boundary = forward ? index + 1 : Math.Max(start, index);
                float left = Math.Abs(boundary - Position) * length;
                if (distance >= left)
                {
                    Position = boundary;
                    distance -= left;
                }
                else
                {
                    Position += (forward ? distance : -distance) / length;
                    distance = 0f;
                }
            }
        }

        private void Service(GameSettings settings)
        {
            reliability = NewReliability;
            daysSinceService = 0;
            breakdownRisk = settings.vehicleBreakdowns == 1 ? 0 : breakdownRisk / 4;
        }

        /// <summary>
        /// Ages the vehicle day by day. As in OpenTTD, risk builds up while it drives, faster to
        /// matter the less reliable it is, and a breakdown stops it for a while a moment later.
        /// Vehicle breakdowns: 0 off, 1 reduced, 2 normal.
        /// </summary>
        private void Wear(float seconds, GameSettings settings, Random random)
        {
            if (untilBreakdown > 0f && !held)
            {
                untilBreakdown -= seconds;
                if (untilBreakdown <= 0f) brokenFor = repairTime;
            }

            dayTimer += seconds;
            if (dayTimer < settings.daySeconds) return;
            dayTimer -= settings.daySeconds;
            daysSinceService++;

            bool reduced = settings.vehicleBreakdowns == 1;
            if (!(reduced && held)) reliability = Math.Max(0, reliability - ReliabilityLostPerDay);
            if (settings.vehicleBreakdowns == 0 || Stopped || BrokenDown || untilBreakdown > 0f) return;

            breakdownRisk = Math.Min(255, breakdownRisk + (random.Next(25) == 0 ? 26 : 1));
            int effective = Math.Min(FullReliability, reliability + (reduced ? ReducedBonus : 0));
            if (RiskNeeded(effective) > breakdownRisk) return;

            breakdownRisk = 0;
            untilBreakdown = (63 + random.Next(64)) * CargoNetwork.TickSeconds;
            repairTime = (128 + random.Next(128)) * 2 * CargoNetwork.TickSeconds;
        }

        /// <summary>How much risk must build up before a vehicle this reliable fails: steeply more when reliable.</summary>
        private static int RiskNeeded(int reliability)
        {
            float share = reliability / (float)FullReliability;
            if (share < 0.5f) return (int)(3 + share * 28);
            if (share < 0.75f) return (int)(17 + (share - 0.5f) * 220);
            return (int)(72 + (share - 0.75f) * 712);
        }

        private bool DoorBlocked(IEnumerable<RoadVehicle> others)
        {
            Locate(out float x, out float y, out _, out _);
            foreach (var other in others)
            {
                if (other == this || other.Indoors) continue;
                other.Locate(out float otherX, out float otherY, out _, out _);
                if (Math.Abs(otherX - x) + Math.Abs(otherY - y) < QueueGap) return true;
            }
            return false;
        }

        /// <summary>How far it can drive before reaching the tail of a queue going the same way.</summary>
        private float RoomAhead(IEnumerable<RoadVehicle> others)
        {
            Locate(out float x, out float y, out int dx, out int dy);
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            float room = float.MaxValue;
            foreach (var other in others)
            {
                if (other == this || !other.Stopped || other.Indoors) continue;
                other.Locate(out float otherX, out float otherY, out int otherDx, out int otherDy);
                if (dx != otherDx || dy != otherDy) continue;

                float ahead = ((otherX - x) * dx + (otherY - y) * dy) / length;
                float aside = Math.Abs((otherX - x) * dy - (otherY - y) * dx) / length;
                if (aside < 0.01f && ahead > 0.01f) room = Math.Min(room, ahead - QueueGap);
            }
            return room;
        }

        /// <summary>Position and heading. A vehicle held at a stop still faces the way it arrived.</summary>
        private void Locate(out float x, out float y, out int dx, out int dy)
        {
            GetSegment(out var from, out var to, out var fraction);
            x = from.X + (to.X - from.X) * fraction;
            y = from.Y + (to.Y - from.Y) * fraction;
            int sign = held ? -1 : 1;
            dx = Math.Sign(to.X - from.X) * sign;
            dy = Math.Sign(to.Y - from.Y) * sign;
        }
    }
}
