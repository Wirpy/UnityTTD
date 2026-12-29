using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The unbunch order: vehicles that share orders wait in its depot, each long enough that they
    /// leave evenly spread over a round trip.
    /// </summary>
    public partial class Simulation
    {
        private IEnumerable<IHasOrders> AllWithOrders
        {
            get
            {
                foreach (var bus in buses) yield return bus;
                foreach (var truck in trucks) yield return truck;
                foreach (var tram in trams) yield return tram;
                foreach (var train in trains) yield return train;
                foreach (var ship in ships) yield return ship;
                foreach (var plane in aircraft) yield return plane;
            }
        }

        private static bool StoppedInDepot(IHasOrders vehicle) =>
            vehicle is Train train ? train.State == TrainState.InDepot && !train.Started
            : vehicle is Craft craft ? craft.State == CraftState.InDepot && !craft.Started
            : ((RoadVehicle)vehicle).Parked;

        private void StepUnbunching()
        {
            List<IHasOrders> waiting = null;
            foreach (var vehicle in AllWithOrders)
            {
                if (vehicle.Orders.Unbunching) (waiting ?? (waiting = new List<IHasOrders>())).Add(vehicle);
            }
            if (waiting == null) return;
            foreach (var vehicle in waiting)
            {
                var orders = vehicle.Orders;
                // Sent off by hand in the meantime.
                if (!StoppedInDepot(vehicle))
                {
                    orders.Unbunching = false;
                    continue;
                }
                if (!orders.UnbunchSettled) SettleDeparture(vehicle);
                if (Today < orders.UnbunchDay) continue;
                orders.Unbunching = false;
                var before = acting;
                acting = companies[((IVehicle)vehicle).Owner];
                if (vehicle is Train train) StartStopTrain(train);
                else if (vehicle is Ship ship) StartStopShip(ship);
                else if (vehicle is Aircraft plane) StartStopAircraft(plane);
                else ((RoadVehicle)vehicle).Unpark();
                acting = before;
            }
        }

        private void SettleDeparture(IHasOrders vehicle)
        {
            var orders = vehicle.Orders;
            if (orders.UnbunchDay > 0) orders.RoundTripDays = (int)Math.Max(0, Today - orders.UnbunchDay);
            int sharing = 0, timed = 0;
            long total = 0, latest = 0;
            foreach (var other in AllWithOrders)
            {
                if (!other.Orders.SharesWith(orders)) continue;
                sharing++;
                if (other.Orders.RoundTripDays > 0)
                {
                    timed++;
                    total += other.Orders.RoundTripDays;
                }
                if (other != vehicle && (other.Orders.UnbunchSettled || !other.Orders.Unbunching)) latest = Math.Max(latest, other.Orders.UnbunchDay);
            }
            long gap = timed > 0 && sharing > 0 ? total / timed / sharing : 0;
            orders.UnbunchDay = latest > 0 ? Math.Max(Today, latest + gap) : Today;
            orders.UnbunchSettled = true;
        }
    }
}
