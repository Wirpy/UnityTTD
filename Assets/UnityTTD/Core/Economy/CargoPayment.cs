using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// What a delivery pays: more for distance and amount, less the longer it took.
    /// It follows OpenTTD's rule, without the further slow decline that OpenTTD applies to very late cargo.
    /// </summary>
    public static class CargoPayment
    {
        public const double DaysPerPeriod = 2.5;
        public const int PassengerFastPeriods = 0;
        public const int PassengerSlowPeriods = 24;

        private const int BestTimeFactor = 255;
        private const int WorstTimeFactor = 31;
        private const double Scale = 1 << 21;

        /// <param name="basePayment">The cargo's price. Passengers are 3185.</param>
        /// <param name="distance">Tiles between pick-up and delivery, counted along the grid.</param>
        /// <param name="fastPeriods">Periods before the payment starts to fall.</param>
        /// <param name="slowPeriods">Periods after that before it falls twice as fast.</param>
        public static double Income(int basePayment, int distance, int units, double daysInTransit, int fastPeriods, int slowPeriods)
        {
            int periods = (int)(daysInTransit / DaysPerPeriod);
            int late = Math.Max(0, periods - fastPeriods);
            int veryLate = Math.Max(0, late - slowPeriods);
            int factor = Math.Max(WorstTimeFactor, BestTimeFactor - late - veryLate);
            return (double)basePayment * distance * units * factor / Scale;
        }
    }
}
