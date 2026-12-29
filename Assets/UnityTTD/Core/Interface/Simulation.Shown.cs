using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Where a vehicle is and what there is to write over it.</summary>
    public struct VehicleShown
    {
        public IVehicle Vehicle;
        /// <summary>In tiles, where 0.5, 0.5 is the middle of the first.</summary>
        public float X;
        public float Y;
        /// <summary>How full it is while it loads, in percent, or -1 when it is not loading.</summary>
        public int Loading;
        /// <summary>Everything it has ever been credited with for handing cargo on.</summary>
        public double HandedOn;
    }

    public partial class Simulation
    {
        /// <summary>Every vehicle that is out on the map.</summary>
        public void VehiclesShown(List<VehicleShown> into)
        {
            into.Clear();
            foreach (var bus in buses) Road(bus, bus.Passengers, bus.Capacity(Settings));
            foreach (var truck in trucks) Road(truck, truck.Load, truck.Capacity);
            foreach (var tram in trams) Road(tram, tram.Passengers, tram.Capacity(Settings));
            foreach (var train in trains)
            {
                if (train.State == TrainState.InDepot || train.Path.Count == 0) continue;
                var leg = train.Path[Math.Max(0, Math.Min(train.Path.Count - 1, (int)train.Head))];
                int held = train.Passengers, room = Seats(train);
                foreach (var wagon in train.Wagons)
                {
                    if (wagon.IsEngine || wagon.IsCarriage) continue;
                    held += wagon.Load;
                    room += WagonCapacity(wagon, train.RailType);
                }
                Add(train, leg.Tile.X + 0.5f, leg.Tile.Y + 0.5f, train.State == TrainState.Loading, held, room, train.HandedOnTotal);
            }
            foreach (var ship in Ships)
            {
                if (ship.State == CraftState.InDepot) continue;
                ship.GetSegment(out var from, out var to, out var part);
                Add(ship, from.X + 0.5f + (to.X - from.X) * part, from.Y + 0.5f + (to.Y - from.Y) * part,
                    ship.State == CraftState.AtStation, ship.Load, ship.Capacity, ship.HandedOnTotal);
            }
            foreach (var plane in Aircraft)
            {
                if (plane.State == CraftState.InDepot) continue;
                Add(plane, plane.X, plane.Y, plane.State == CraftState.AtStation, plane.Load, plane.Capacity, plane.HandedOnTotal);
            }

            void Road(RoadVehicle vehicle, int held, int room)
            {
                if (vehicle.IsInDepot) return;
                vehicle.GetSegment(out var from, out var to, out var part);
                Add((IVehicle)vehicle, from.X + 0.5f + (to.X - from.X) * part, from.Y + 0.5f + (to.Y - from.Y) * part,
                    vehicle.AtStop, held, room, vehicle.HandedOnTotal);
            }

            void Add(IVehicle vehicle, float x, float y, bool loading, int held, int room, double handedOn) =>
                into.Add(new VehicleShown
                {
                    Vehicle = vehicle, X = x, Y = y, HandedOn = handedOn,
                    Loading = loading && room > 0 ? Math.Min(100, held * 100 / room) : -1,
                });
        }
    }
}
