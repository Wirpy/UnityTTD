using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>What happens to a packet aboard when its vehicle calls somewhere.</summary>
    internal enum PacketMove
    {
        Keep,
        Deliver,
        /// <summary>Put off to wait for another vehicle.</summary>
        Transfer,
    }

    /// <summary>
    /// How one vehicle at one station treats one kind of cargo: what comes off and what may board.
    /// With destinations switched off, or for cargo that has none, only the orders decide.
    /// </summary>
    internal sealed class CallPlan
    {
        /// <summary>Calls with no destinations to think about.</summary>
        public static readonly CallPlan Plain = new CallPlan();

        /// <summary>People at a station with nobody living near cannot be let off for pay.</summary>
        public static readonly CallPlan NobodyNear = new CallPlan { Accepted = false };
        /// <summary>Whether the station can take the people.</summary>
        public bool Accepted = true;

        /// <summary>Whether cargo here chooses destinations.</summary>
        public bool Routed;
        /// <summary>The station being called at, as the route map knows it.</summary>
        public TileCoord Here;
        /// <summary>Whether a destination can still be reached from here.</summary>
        public Func<TileCoord, bool> Reachable;
        /// <summary>Whether riding on to the next call brings cargo towards a destination.</summary>
        public Func<TileCoord, bool> Onward;

        public bool Boards(CargoPacket packet) => !packet.Bound || (Routed && Onward(packet.Destination));

        /// <param name="station">The tile of the stop, as packets that started there name it.</param>
        /// <param name="accepted">Whether the station can take the cargo off the company's hands.</param>
        public PacketMove Unloading(CargoPacket packet, TileCoord station, UnloadChoice choice, bool accepted)
        {
            if (choice == UnloadChoice.None) return PacketMove.Keep;
            if (Routed && packet.Bound)
            {
                if (packet.Destination.Equals(Here))
                {
                    return choice != UnloadChoice.Transfer && accepted ? PacketMove.Deliver : PacketMove.Transfer;
                }
                if (Reachable(packet.Destination))
                {
                    if (packet.Origin.Equals(station) && choice != UnloadChoice.Transfer) return PacketMove.Keep;
                    return choice == UnloadChoice.IfAccepted && Onward(packet.Destination) ? PacketMove.Keep : PacketMove.Transfer;
                }
            }
            if (packet.Origin.Equals(station)) return PacketMove.Keep;
            if (choice == UnloadChoice.Transfer) return PacketMove.Transfer;
            if (accepted) return PacketMove.Deliver;
            return choice == UnloadChoice.Unload ? PacketMove.Transfer : PacketMove.Keep;
        }
    }
}
