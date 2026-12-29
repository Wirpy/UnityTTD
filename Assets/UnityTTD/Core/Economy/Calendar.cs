using System;

namespace UnityTTD.Core
{
    /// <summary>
    /// Turns simulation steps into game dates. There are two, which are the same unless the game
    /// tells time in minutes: the economy's, whose months bring bills, reports and the changes to
    /// towns and industries, and the calendar's, which gives the year on screen and so which
    /// vehicles, bridges and buildings there are.
    /// </summary>
    public partial class Calendar
    {
        private const int DaysInYear = 365;

        /// <summary>Simulation steps since the day began.</summary>
        internal int StepsToday => stepsToday;

        private readonly int stepsPerDay;
        private int stepsToday;
        /// <summary>What has built up towards the calendar's next day.</summary>
        private int carry;

        /// <summary>The calendar's date.</summary>
        public DateTime Date { get; private set; }
        /// <summary>The economy's date, which always moves a day at a time.</summary>
        public DateTime EconomyDate { get; private set; }

        public Calendar(int startYear, float daySeconds)
        {
            Date = EconomyDate = new DateTime(Math.Max(1, Math.Min(9000, startYear)), 1, 1);
            stepsPerDay = Math.Max(1, (int)Math.Round(daySeconds / Simulation.StepSeconds));
        }

        /// <summary>
        /// Counts one step. Returns true when it starts a new day of the economy. The calendar
        /// keeps step with it when <paramref name="minutesPerYear"/> is below 0, stands still at 0,
        /// and otherwise takes that many minutes of play over a year, never fewer than the economy.
        /// </summary>
        internal bool Step(int minutesPerYear = -1)
        {
            if (++stepsToday < stepsPerDay) return false;
            stepsToday = 0;
            EconomyDate = EconomyDate.AddDays(1);
            if (minutesPerYear < 0) Date = Date.AddDays(1);
            else if (minutesPerYear > 0)
            {
                long perYear = Math.Max(DaysInYear, (long)Math.Round(minutesPerYear * 60.0 / (stepsPerDay * Simulation.StepSeconds)));
                carry += DaysInYear;
                if (carry >= perYear)
                {
                    carry -= (int)perYear;
                    Date = Date.AddDays(1);
                }
            }
            return true;
        }

        /// <summary>Moves both dates on, or back, by whole years. Returns the economy days that is.</summary>
        internal long MoveYears(int years, bool economyToo)
        {
            Date = Date.AddYears(years);
            if (!economyToo) return 0;
            var before = EconomyDate;
            EconomyDate = EconomyDate.AddYears(years);
            return (EconomyDate - before).Days;
        }
    }
}
