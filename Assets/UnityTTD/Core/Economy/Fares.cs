using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// What a delivery pays, following how OpenTTD behaves: more for distance and amount,
    /// less the longer the trip took.
    /// </summary>
    public static class Fares
    {
        private const int FullRate = 255;
        private const int LowestRate = 31;
        /// <summary>After this many periods the rate falls twice as fast.</summary>
        private const int FasterFallAfter = 24;
        private const float Divisor = 1 << 21;

        public static float ForPassengers(int passengers, int distance, float secondsAboard, GameSettings settings)
        {
            int periods = (int)(secondsAboard / settings.periodSeconds) * settings.cargoAgeing / 100;
            int rate = Math.Max(LowestRate, FullRate - periods - Math.Max(0, periods - FasterFallAfter));
            return passengers * distance * rate * settings.passengerPayment / Divisor;
        }
    }
}
