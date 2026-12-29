using System;

namespace UnityTTD.Core
{
    /// <summary>Inflation and recessions, as they touch the company.</summary>
    public partial class Simulation
    {
        public Economy Economy { get; private set; }

        /// <summary>
        /// What building or buying something costs today, given its price at low costs and before
        /// inflation.
        /// </summary>
        public int Price(int basePrice) => (int)Math.Round(basePrice * Economy.PriceFactor * CostFactor(Settings.buildingCosts));

        /// <summary>What running costs and upkeep at low costs are multiplied by today.</summary>
        public double RunningFactor => Economy.PriceFactor * CostFactor(Settings.runningCosts);

        /// <summary>A sum that rises with prices but not with the difficulty, such as the company fee.</summary>
        private int Inflated(int amount) => (int)Math.Round(amount * Economy.PriceFactor);

        /// <summary>OpenTTD's low, medium and high costs are in the ratio 6, 8 and 9.</summary>
        private static double CostFactor(int level) => level <= 0 ? 1.0 : level == 1 ? 8.0 / 6.0 : 9.0 / 6.0;

        /// <summary>The most the bank will lend, which rises with prices in whole loan steps.</summary>
        public int MaxLoan => Economy.PriceFactor == 1 ? Settings.maxLoan
            : (int)(Settings.maxLoan * Economy.PriceFactor) / Settings.loanStep * Settings.loanStep;

        private void StartEconomy()
        {
            Economy = new Economy(Settings);
            Cargo.InRecession = () => Economy.InRecession;
            Cargo.Announced = CollectCargoNews;
            Cargo.TownNear = tile => Towns.Count == 0 ? null : NearestTown(tile).Name;
        }

        private void EndEconomyMonth()
        {
            var news = Economy.EndMonth(Settings, Calendar.Date.Year);
            if (news != null) Cargo.Announce(news, NewsKind.Economy);
        }
    }
}
