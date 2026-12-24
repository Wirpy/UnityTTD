using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Passengers or cargo that came from one place. Payment is for the way from there to where
    /// they are finally delivered, however many vehicles they ride in between.
    /// </summary>
    public sealed class CargoPacket
    {
        public float Units;
        /// <summary>The tile of the stop where the journey began.</summary>
        public TileCoord Origin;
        /// <summary>How long the journey has taken so far.</summary>
        public float Seconds;
        /// <summary>Set once it has chosen where to go.</summary>
        public bool Bound;
        public TileCoord Destination;
        /// <summary>
        /// What vehicles that handed it on have already been credited with, for these units. It
        /// comes out of the profit of the vehicle that delivers it.
        /// </summary>
        public double FeederShare;

        /// <summary>The part of what a journey is worth so far that a vehicle handing it on is credited with.</summary>
        public double Transfer(double worthSoFar, GameSettings settings)
        {
            double share = (worthSoFar - FeederShare) * settings.feederSharePercent / 100.0;
            FeederShare += share;
            return share;
        }

        public CargoPacket()
        {
        }

        public CargoPacket(float units, TileCoord origin, float seconds)
        {
            Units = units;
            Origin = origin;
            Seconds = seconds;
        }

        public static float Total(List<CargoPacket> packets)
        {
            float total = 0f;
            foreach (var packet in packets) total += packet.Units;
            return total;
        }

        public static void Age(List<CargoPacket> packets, float seconds)
        {
            foreach (var packet in packets) packet.Seconds += seconds;
        }

        /// <summary>Adds units, into a packet from the same place if there is one.</summary>
        public static void Add(List<CargoPacket> packets, float units, TileCoord origin, float seconds, TileCoord? destination = null,
            double feederShare = 0)
        {
            if (units <= 0f) return;
            foreach (var packet in packets)
            {
                if (!packet.Origin.Equals(origin) || packet.Bound != destination.HasValue) continue;
                if (packet.Bound && !packet.Destination.Equals(destination.Value)) continue;
                packet.Seconds = (packet.Seconds * packet.Units + seconds * units) / (packet.Units + units);
                packet.Units += units;
                packet.FeederShare += feederShare;
                return;
            }
            packets.Add(new CargoPacket(units, origin, seconds)
            {
                Bound = destination.HasValue,
                Destination = destination.GetValueOrDefault(),
                FeederShare = feederShare,
            });
        }

        /// <summary>Moves up to this many units into another list, oldest packets first. Returns how many moved.</summary>
        public static float Move(List<CargoPacket> from, List<CargoPacket> to, float most, Func<CargoPacket, bool> which = null)
        {
            float moved = 0f;
            for (int i = 0; i < from.Count && moved < most; i++)
            {
                var packet = from[i];
                if (which != null && !which(packet)) continue;
                float units = Math.Min(packet.Units, most - moved);
                double share = packet.FeederShare * units / packet.Units;
                if (to != null) Add(to, units, packet.Origin, packet.Seconds, packet.Bound ? packet.Destination : (TileCoord?)null, share);
                packet.FeederShare -= share;
                moved += units;
                packet.Units -= units;
                if (packet.Units <= 0f) from.RemoveAt(i--);
            }
            return moved;
        }
    }
}
