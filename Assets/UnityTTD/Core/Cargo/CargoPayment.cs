using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// What a company is paid for delivering cargo. Behaves as OpenTTD does: pay grows with
    /// distance and amount, and shrinks once the cargo has been on the way for too long.
    /// </summary>
    public static class CargoPayment
    {
        private const int FreshFactor = 255;
        private const int WorstFactor = 31;
        private const double Divisor = 1 << 21;

        /// <param name="basePayment">The cargo's price figure.</param>
        /// <param name="daysInTransit">Days since the cargo was produced.</param>
        /// <param name="fastPeriods">Periods of 2.5 days before the pay starts to drop.</param>
        /// <param name="slowPeriods">Further periods before it drops twice as fast.</param>
        public static double Income(int basePayment, int distance, int units, int daysInTransit, int fastPeriods, int slowPeriods, int ageing = 100)
        {
            int periods = daysInTransit * 2 / 5 * ageing / 100;
            int late = Math.Max(0, periods - fastPeriods);
            int veryLate = Math.Max(0, late - slowPeriods);
            int factor = Math.Max(WorstFactor, FreshFactor - late - veryLate);
            return Math.Floor((double)basePayment * distance * units * factor / Divisor);
        }
    }
}
