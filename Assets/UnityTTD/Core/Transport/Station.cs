using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Somewhere passengers wait: a bus stop or a train station.</summary>
    public abstract partial class Station
    {
        /// <summary>The people and rating, which adjacent stops and platforms have in common.</summary>
        private sealed class Queue
        {
            public float Waiting;
            /// <summary>What the player called it, or null.</summary>
            public string Name;
            /// <summary>Where the player moved its name to, or null.</summary>
            public TileCoord? NamePlace;
            public float SincePickup;
            public float SinceRating;
            public int VehicleAgeYears;
            public int VehicleSpeed;
            /// <summary>Whether the vehicle that called last was a ship.</summary>
            public bool ByShip;
            public int Rating = StationRating.Initial;
            public bool Served;
            /// <summary>By month: waiting at its end, and picked up.</summary>
            public MonthLog History = new MonthLog(2);
            /// <summary>People put off here to wait for another vehicle, on top of those above.</summary>
            public List<CargoPacket> Transfers = new List<CargoPacket>();
        }

        private Queue queue = new Queue();

        /// <summary>The nearest town, which the station is named after.</summary>
        public Town Town { get; }
        public TileCoord Tile { get; internal set; }
        /// <summary>The name the player gave it, or null.</summary>
        public string CustomName { get => queue.Name; internal set => queue.Name = value; }
        internal TileCoord? NamePlace { get => queue.NamePlace; set => queue.NamePlace = value; }
        /// <summary>The id of the company that built it.</summary>
        public int Owner { get; internal set; }
        public int Waiting => (int)queue.Waiting + (int)CargoPacket.Total(queue.Transfers);
        /// <summary>0 to 255. A better rated station gets more passengers.</summary>
        public int Rating => queue.Rating;
        /// <summary>Nobody queues at a station until a vehicle has called there.</summary>
        public bool Served => queue.Served;

        /// <summary>Whether this is part of the same station as another stop or platform.</summary>
        public bool SameStationAs(Station other) => queue == other.queue;
        /// <summary>The same object for all parts of one station, to group them by.</summary>
        public object Whole => queue;

        /// <summary>Makes this newly built part belong to an existing station.</summary>
        internal void Join(Station existing) => queue = existing.queue;

        /// <summary>
        /// Puts what waits at this station with what waits at another, ahead of all the parts of
        /// this one joining that. Call it once for each pair of stations.
        /// </summary>
        internal void HandOver(Station to)
        {
            to.queue.Waiting += queue.Waiting;
            to.queue.Served |= queue.Served;
            to.queue.Transfers.AddRange(queue.Transfers);
            to.queue.Name ??= queue.Name;
            to.queue.NamePlace ??= queue.NamePlace;
            to.queue.History.Absorb(queue.History);
        }

        protected Station(Town town, TileCoord tile)
        {
            Town = town;
            Tile = tile;
        }

        /// <summary>Another company holds the town's transport rights, so nobody boards here, as in OpenTTD.</summary>
        private bool ShutOut => Owner >= 0 && Town != null && !Town.MaySendTo(Owner);

        /// <summary>Whether a house on this tile is close enough to use the station.</summary>
        internal bool Reaches(TileCoord house, GameSettings settings)
        {
            Catchment(settings, out int lowX, out int lowY, out int highX, out int highY);
            return house.X >= lowX && house.X <= highX && house.Y >= lowY && house.Y <= highY;
        }

        /// <summary>The rectangle of tiles whose houses can use this station, edges included.</summary>
        internal abstract void Catchment(GameSettings settings, out int lowX, out int lowY, out int highX, out int highY);

        /// <summary>Whether a vehicle has called here in the last so many seconds.</summary>
        internal bool UsedWithin(float seconds) => queue.Served && queue.SincePickup < seconds;

        /// <summary>Returns how many of them found room to wait.</summary>
        internal float Generate(float passengers, int maximum)
        {
            float before = queue.Waiting;
            queue.Waiting = Math.Min(maximum, queue.Waiting + passengers);
            return Math.Max(0f, queue.Waiting - before);
        }

        /// <summary>Passengers who waited and were picked up, month by month.</summary>
        public MonthLog History => queue.History;

        /// <summary>Call once a month for each station, not for each of its parts.</summary>
        internal void CloseMonth()
        {
            queue.History.Set(0, Waiting);
            queue.History.Close();
        }

        /// <summary>Updates the rating. Call once for each station, not for each of its parts.</summary>
        internal void Tick(float seconds, GameSettings settings, int bonus = 0)
        {
            if (!Served) return;
            CargoPacket.Age(queue.Transfers, seconds);
            queue.SincePickup += seconds;
            queue.SinceRating += seconds;
            if (queue.SinceRating < settings.periodSeconds) return;
            queue.SinceRating -= settings.periodSeconds;
            queue.Rating = settings.perfectRatings ? StationRating.Maximum
                : StationRating.Next(queue.Rating, (int)(queue.SincePickup / settings.periodSeconds), Waiting,
                    queue.VehicleAgeYears, queue.VehicleSpeed, bonus, queue.ByShip);
            float leaving = StationRating.GivingUp(queue.Rating, Waiting);
            leaving -= Math.Min(leaving, queue.Waiting);
            queue.Waiting = Math.Max(0f, queue.Waiting - StationRating.GivingUp(queue.Rating, Waiting));
            // Those who came on another vehicle give up once nobody else is left.
            CargoPacket.Move(queue.Transfers, null, leaving);
        }

        /// <summary>After a disaster: whoever was waiting is gone, and nobody trusts the place.</summary>
        internal void Wipe()
        {
            queue.Waiting = 0f;
            queue.Transfers.Clear();
            queue.Rating = 1;
        }

        /// <summary>Advertising lifts the rating for a while.</summary>
        internal void Boost(int amount)
        {
            if (Served) queue.Rating = Math.Min(StationRating.Maximum, queue.Rating + amount);
        }

        internal void Disgrace() => queue.Rating = 0;

        /// <summary>A vehicle is here and takes on up to this many people.</summary>
        internal int Board(int space, int vehicleAge, int speed = 0)
        {
            Visit(vehicleAge, speed);
            if (ShutOut) return 0;
            int boarding = Math.Max(0, Math.Min(space, (int)queue.Waiting));
            queue.Waiting -= boarding;
            queue.History.Add(1, boarding);
            return boarding;
        }

        /// <summary>
        /// Takes people on into a vehicle's packets. Those put off here go first, unless the
        /// vehicle put them off itself on this call. Returns how many boarded.
        /// </summary>
        internal int Board(List<CargoPacket> aboard, int space, int vehicleAge, int speed, bool transfersToo,
            Func<CargoPacket, bool> boards = null)
        {
            int moved = transfersToo && !ShutOut ? (int)CargoPacket.Move(queue.Transfers, aboard, Math.Max(0, space), boards) : 0;
            queue.History.Add(1, moved);
            if (!transfersToo) Visit(vehicleAge, speed);
            int fresh = Board(space - moved, vehicleAge, speed);
            CargoPacket.Add(aboard, fresh, Tile, 0f);
            return moved + fresh;
        }

        /// <summary>Lowers the rating, as after an accident nearby.</summary>
        internal void Punish(int points) => queue.Rating = Math.Max(0, queue.Rating - points);

        internal delegate void Chooser(List<CargoPacket> waiting, ref float fresh);

        /// <summary>Those waiting as packets: put off here, or with a destination.</summary>
        internal IReadOnlyList<CargoPacket> Transfers => queue.Transfers;

        /// <summary>Lets those waiting pick destinations. They all wait as packets from then on.</summary>
        internal void ChooseDestinations(Chooser choose) => choose(queue.Transfers, ref queue.Waiting);

        internal void Unbind()
        {
            foreach (var packet in queue.Transfers) packet.Bound = false;
        }

        /// <summary>A vehicle has called, whether or not it takes anyone on.</summary>
        internal void Visit(int vehicleAge, int speed)
        {
            queue.Served = true;
            queue.SincePickup = 0f;
            queue.VehicleAgeYears = vehicleAge;
            queue.VehicleSpeed = speed;
            queue.ByShip = false;
        }

        /// <summary>Call after a ship has called, for the longer wait its passengers put up with.</summary>
        internal void CalledByShip() => queue.ByShip = true;

        /// <summary>People put off by a vehicle, to wait here for another.</summary>
        internal void Receive(CargoPacket packet) =>
            CargoPacket.Add(queue.Transfers, packet.Units, packet.Origin, packet.Seconds, packet.Bound ? packet.Destination : (TileCoord?)null, packet.FeederShare);
    }
}
