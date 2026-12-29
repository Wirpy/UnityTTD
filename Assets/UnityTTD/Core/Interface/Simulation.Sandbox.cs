using System.Collections.Generic;

namespace UnityTTD.Core
{
    public partial class Simulation
    {
        public const double SandboxMoney = 1000000000;

        /// <summary>With unlimited money, keeps every player's company in funds.</summary>
        private void TopUpSandbox()
        {
            if (!Settings.unlimitedMoney) return;
            foreach (var company in companies)
            {
                if (!company.Computer && !company.Closed && company.Money < SandboxMoney / 2)
                {
                    company.Earn(SandboxMoney - company.Money, FinanceCategory.Other);
                }
            }
        }

        /// <summary>The first and last year a running game can be moved to.</summary>
        public const int EarliestYear = 1900, LatestYear = 2200;

        private CommandResult MayUseSandbox() => acting.Id == 0 ? CommandResult.Success
            : CommandResult.Fail($"Only {companies[0].Name} can use the sandbox options.");

        /// <summary>
        /// Sandbox: jumps to another year, keeping the day of the year. When time is told in
        /// minutes only the calendar moves; otherwise the economy goes with it.
        /// </summary>
        internal CommandResult SetYear(int year)
        {
            var may = MayUseSandbox();
            if (!may.Ok) return may;
            if (year < EarliestYear || year > LatestYear) return CommandResult.Fail($"Pick a year from {EarliestYear} to {LatestYear}.");
            int years = year - Calendar.Date.Year;
            if (years == 0) return CommandResult.Success;
            Settings.sandbox = true;
            bool economyToo = !Settings.timeInMinutes;
            long days = Calendar.MoveYears(years, economyToo);
            if (economyToo)
            {
                // Whatever was counted by the economy's date moves with it.
                if (nextRivalDay > 0) nextRivalDay += days;
                foreach (var town in Towns)
                {
                    foreach (var cargo in new List<string>(town.Supplied.Keys)) town.Supplied[cargo] += years * 12;
                }
            }
            Map.BuildYear = Calendar.Date.Year;
            MonthlyModels();
            return CommandResult.Success;
        }

        /// <summary>
        /// Sandbox: notes that the player has gone over to another company, which in a game on one
        /// computer is all there is to do.
        /// </summary>
        internal CommandResult SwitchCompany(int company)
        {
            if (company < 0 || company >= companies.Count || companies[company].Closed) return CommandResult.Fail("There is no such company.");
            Settings.sandbox = true;
            return CommandResult.Success;
        }

        /// <summary>Sandbox: sets how much an industry that makes its own goods makes in a batch.</summary>
        internal CommandResult SetProduction(TileCoord tile, int rate)
        {
            var may = MayUseSandbox();
            if (!may.Ok) return may;
            if (!Settings.setProduction) return CommandResult.Fail("Turn on setting production in the game settings first.");
            var industry = Map.Contains(tile) ? Cargo.At(tile) : null;
            if (industry == null) return CommandResult.Fail("There is no industry there.");
            if (!industry.Extracts) return CommandResult.Fail("It only makes what is brought to it.");
            if (rate < 1 || rate > 255) return CommandResult.Fail("A batch is from 1 to 255.");
            industry.SetRate(rate);
            return CommandResult.Success;
        }
    }
}
