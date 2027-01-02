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

        /// <summary>Set while the vehicle can find no way to where it is meant to go.</summary>
        internal bool Lost;
        /// <summary>Set when it has stopped in a depot and the owner has not been told.</summary>
        internal bool NewlyParked;
        /// <summary>What the owner has been told of, so that it is said once.</summary>
        internal bool LostTold;
        internal int AgeStageTold, OrderFaultTold;

        private int reliability = NewReliability;
        private int daysSinceService;
        private int breakdownRisk;
        private int breakdowns;
        private float dayTimer;
        private float untilBreakdown;
        private float repairTime;
        private float brokenFor;

        /// <summary>The name the player gave the vehicle, or null.</summary>
        internal string Name;
        /// <summary>Days between services for this vehicle alone; 0 follows the game's setting.</summary>
        internal int Interval;
        /// <summary>Whether <see cref="Interval"/> is a share of reliability lost, and not days.</summary>
        internal bool IntervalIsPercent;
        internal int BreakdownsSinceService => breakdowns;
        /// <summary>What a service restores it to: how reliable its model is just now.</summary>
        private int best = NewReliability;
        /// <summary>Set while it has yet to be given its model's reliability, as when new.</summary>
        private bool fresh = true;
        /// <summary>What a service brings reliability back to, 0 to 100.</summary>
        internal int BestPercent => best * 100 / FullReliability;

        public bool BrokenDown => brokenFor > 0f;
        internal int DaysSinceService => daysSinceService;
        /// <summary>0 to 100.</summary>
        public int ReliabilityPercent => reliability * 100 / FullReliability;

        /// <summary>Whether the vehicle should go and be serviced.</summary>
        /// <param name="usual">The days for this kind of vehicle, where not those of trains and road vehicles.</param>
        internal bool Due(GameSettings settings, int? usual = null)
        {
            int every = Interval > 0 ? Interval : settings.serviceIntervalDays > 0 ? usual ?? settings.serviceIntervalDays : 0;
            if (every <= 0) return false;
            // As in OpenTTD, a percentage is how far below its best a vehicle may fall first.
            bool percent = Interval > 0 ? IntervalIsPercent : settings.serviceIntervalsArePercent;
            return percent ? reliability < best * (100 - every) / 100 : daysSinceService > every;
        }

        /// <summary>Notes how reliable the model is, as a share of 65535. A new vehicle takes it on at once.</summary>
        internal void Model(int reliabilityOfModel)
        {
            best = reliabilityOfModel;
            if (fresh) reliability = best;
            fresh = false;
        }

        /// <summary>It has been exchanged for a new one.</summary>
        internal void Exchanged()
        {
            fresh = true;
            breakdowns = 0;
        }

        internal void Service(GameSettings settings)
        {
            reliability = best;
            daysSinceService = 0;
            breakdowns = 0;
            breakdownRisk = settings.vehicleBreakdowns == 1 ? 0 : breakdownRisk / 4;
        }

        /// <summary>
        /// How many times faster than new a vehicle wears out: as in OpenTTD, twice as fast again
        /// at the end of its life and on each of the four birthdays after.
        /// </summary>
        internal static int DeclineAt(int ageDays, int lifeYears)
        {
            int past = ageDays - lifeYears * 365;
            return past < 0 ? 1 : 2 << Math.Min(4, past / 365);
        }

        /// <summary>Ends a breakdown at once.</summary>
        internal void Repair() => brokenFor = 0f;

        /// <summary>Passes time under repair.</summary>
        internal void Mend(float seconds) => brokenFor -= seconds;

        /// <summary>
        /// Ages the vehicle. <paramref name="held"/> means it is busy at a stop, where it cannot
        /// fail. Vehicle breakdowns: 0 off, 1 reduced, 2 normal.
        /// </summary>
        internal void Wear(float seconds, GameSettings settings, Random random, bool held, bool stopped,
            int decline = 1, bool sturdy = false)
        {
            if (untilBreakdown > 0f && !held)
            {
                untilBreakdown -= seconds;
                if (untilBreakdown <= 0f)
                {
                    brokenFor = repairTime;
                    breakdowns = Math.Min(255, breakdowns + 1);
                }
            }

            dayTimer += seconds;
            if (dayTimer < settings.daySeconds) return;
            dayTimer -= settings.daySeconds;
            daysSinceService++;

            bool reduced = settings.vehicleBreakdowns == 1;
            if (!(reduced && held)) reliability = Math.Max(0, reliability - ReliabilityLostPerDay * decline);
            if (settings.vehicleBreakdowns == 0 || stopped || BrokenDown || untilBreakdown > 0f) return;

            breakdownRisk = Math.Min(255, breakdownRisk + (random.Next(25) == 0 ? 26 : 1));
            int effective = Math.Min(FullReliability, reliability + (reduced ? ReducedBonus : 0) + (sturdy ? ReducedBonus : 0));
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
