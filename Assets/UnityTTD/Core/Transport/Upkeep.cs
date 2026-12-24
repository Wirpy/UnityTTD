using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// How worn a vehicle is. As in OpenTTD, reliability falls day by day, risk builds up while it
    /// drives, and a breakdown stops it for a while. A visit to a depot puts it right.
    /// </summary>
    public sealed partial class Upkeep
    {
        /// <summary>Reliability is counted out of this.</summary>
        private const int FullReliability = 65535;
        private const int NewReliability = FullReliability * 80 / 100;
        private const int ReliabilityLostPerDay = 80;
        /// <summary>How much steadier vehicles are when breakdowns are set to reduced.</summary>
        private const int ReducedBonus = 26214;

        private int reliability = NewReliability;
        private int daysSinceService;
        private int breakdownRisk;
        private float dayTimer;
        private float untilBreakdown;
        private float repairTime;
        private float brokenFor;

        /// <summary>What a service brings reliability back to, 0 to 100. Every vehicle type has the same.</summary>
        internal static int BestPercent => NewReliability * 100 / FullReliability;

        public bool BrokenDown => brokenFor > 0f;
        /// <summary>0 to 100.</summary>
        public int ReliabilityPercent => reliability * 100 / FullReliability;

        /// <summary>Whether the vehicle should go and be serviced.</summary>
        internal bool Due(GameSettings settings) =>
            settings.serviceIntervalDays > 0 && daysSinceService > settings.serviceIntervalDays;

        internal void Service(GameSettings settings)
        {
            reliability = NewReliability;
            daysSinceService = 0;
            breakdownRisk = settings.vehicleBreakdowns == 1 ? 0 : breakdownRisk / 4;
        }

        /// <summary>Ends a breakdown at once.</summary>
        internal void Repair() => brokenFor = 0f;

        /// <summary>Passes time under repair.</summary>
        internal void Mend(float seconds) => brokenFor -= seconds;

        /// <summary>
        /// Ages the vehicle. <paramref name="held"/> means it is busy at a stop, where it cannot
        /// fail. Vehicle breakdowns: 0 off, 1 reduced, 2 normal.
        /// </summary>
        internal void Wear(float seconds, GameSettings settings, Random random, bool held, bool stopped)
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
            if (settings.vehicleBreakdowns == 0 || stopped || BrokenDown || untilBreakdown > 0f) return;

            breakdownRisk = Math.Min(255, breakdownRisk + (random.Next(25) == 0 ? 26 : 1));
            int effective = Math.Min(FullReliability, reliability + (reduced ? ReducedBonus : 0));
            if (RiskNeeded(effective) > breakdownRisk) return;

            breakdownRisk = 0;
            untilBreakdown = (63 + random.Next(64)) * CargoNetwork.TickSeconds;
            repairTime = (128 + random.Next(128)) * 2 * CargoNetwork.TickSeconds;
        }

        /// <summary>Stops the vehicle for this long, whatever its reliability.</summary>
        internal void Break(float seconds) => brokenFor = Math.Max(brokenFor, seconds);

        /// <summary>How much risk must build up before a vehicle this reliable fails: steeply more when reliable.</summary>
        private static int RiskNeeded(int reliability)
        {
            float share = reliability / (float)FullReliability;
            if (share < 0.5f) return (int)(3 + share * 28);
            if (share < 0.75f) return (int)(17 + (share - 0.5f) * 220);
            return (int)(72 + (share - 0.75f) * 712);
        }
    }
}
