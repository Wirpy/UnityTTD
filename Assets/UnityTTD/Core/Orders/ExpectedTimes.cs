using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>When a vehicle should get to one of its orders, and leave it, as dates.</summary>
    public struct ExpectedCall
    {
        public DateTime? Arrives;
        public DateTime? Leaves;
        /// <summary>The same times in days of the economy from now, below 0 when gone by.</summary>
        public double? ArrivesIn;
        public double? LeavesIn;
    }

    public partial class OrderList
    {
        /// <summary>Whether it has reached the place of the current order and not yet left.</summary>
        private bool atPlace;

        /// <summary>
        /// Seconds from now until each order is reached and left, going round once from the current
        /// one. A leg or call with no time set ends what can be told, as in OpenTTD.
        /// </summary>
        internal (float? Arrive, float? Leave)[] TimesAhead(float daySeconds)
        {
            var times = new (float?, float?)[orders.Count];
            if (orders.Count < 2 || startPending) return times;

            bool Travel(Order order, ref float sum)
            {
                if (order.Kind == OrderKind.Conditional || order.TravelDays <= 0) return false;
                sum += order.TravelDays * daySeconds;
                return true;
            }

            bool travelling = !atPlace;
            float total = travelling ? -elapsed : 0f;
            for (int step = 0; step < orders.Count; step++)
            {
                int i = (Index + step) % orders.Count;
                var order = orders[i];
                if (travelling || step > 0)
                {
                    if (!Travel(order, ref total)) return times;
                    times[i].Item1 = Math.Max(0f, total);
                }
                // Only stops and stations are waited at.
                if (order.Kind == OrderKind.Conditional || (order.Kind == OrderKind.Station && order.WaitDays <= 0)) return times;
                total += order.WaitDays * daySeconds;
                // Part of the wait at the place it stands at is already over.
                if (step == 0 && !travelling) total -= elapsed;
                times[i].Item2 = Math.Max(0f, total);
            }
            // Standing at a place, the way back round to it is still to come.
            if (!travelling && Travel(orders[Index], ref total)) times[Index].Item1 = Math.Max(0f, total);
            return times;
        }
    }

    public partial class Simulation
    {
        /// <summary>
        /// The dates for each order of a vehicle. Expected says when it will really be, as far as
        /// can be told; otherwise it is when the timetable meant it to be, with lateness taken off.
        /// </summary>
        public ExpectedCall[] TimetableDates(IHasOrders vehicle, bool expected)
        {
            var orders = vehicle.Orders;
            float daySeconds = Settings.daySeconds;
            var times = orders.TimesAhead(daySeconds);
            var dates = new ExpectedCall[times.Length];
            float late = orders.LateSeconds;
            // A late vehicle's expected times are those from where it is now. Otherwise they keep to the plan.
            float offset = expected && late > 0f ? 0f : -late;
            float today = Calendar.StepsToday * StepSeconds;
            DateTime Day(float seconds) => Calendar.Date.AddDays(Math.Floor((today + seconds) / daySeconds));
            // Where time is told in minutes the calendar runs at its own speed, so these are shown instead.

            for (int i = 0; i < times.Length; i++)
            {
                // An early vehicle does get to its next place early, whatever the plan says.
                bool early = expected && i == orders.Index && late < 0f;
                if (times[i].Arrive.HasValue)
                {
                    float arrive = times[i].Arrive.Value + (early ? 0f : offset);
                    dates[i].Arrives = Day(arrive);
                    dates[i].ArrivesIn = arrive / daySeconds;
                }
                if (times[i].Leave.HasValue)
                {
                    float leave = times[i].Leave.Value + offset;
                    dates[i].Leaves = Day(leave);
                    dates[i].LeavesIn = leave / daySeconds;
                }
            }
            return dates;
        }
    }
}
