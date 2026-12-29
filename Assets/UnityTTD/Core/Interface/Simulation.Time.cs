using System;

namespace UnityTTD.Core
{
    /// <summary>How times are written: in days and years, or in minutes, as the game is set.</summary>
    public partial class Simulation
    {
        /// <summary>A length of time given in days of the economy.</summary>
        public string Duration(double days)
        {
            days = Math.Abs(days);
            if (!Settings.timeInMinutes) return $"{Math.Round(days):0} days";
            int seconds = (int)Math.Round(days * Settings.daySeconds);
            if (seconds < 60) return $"{seconds} s";
            return seconds % 60 == 0 ? $"{seconds / 60} min" : $"{seconds / 60} min {seconds % 60} s";
        }

        /// <summary>A moment given in days of the economy from now.</summary>
        public string FromNow(double days) => days < 0 ? $"{Duration(days)} ago" : $"in {Duration(days)}";

        /// <summary>
        /// What a year of a company's books is called. Where time is told in minutes, the years of
        /// the economy are not the calendar's, so they are numbered periods.
        /// </summary>
        public string YearLabel(int economyYear) =>
            Settings.timeInMinutes ? $"Period {economyYear - Settings.startYear + 1}" : economyYear.ToString();
    }
}
