using System;

namespace UnityTTD.Core
{
    /// <summary>Inflation and recessions, as they touch the company.</summary>
    public partial class Simulation
    {
        public Economy Economy { get; private set; }

        /// <summary>What something costs today, given its price before inflation.</summary>
        public int Price(int basePrice) => (int)Math.Round(basePrice * Economy.PriceFactor);

        /// <summary>The most the bank will lend, which rises with prices in whole loan steps.</summary>
        public int MaxLoan => Economy.PriceFactor == 1 ? Settings.maxLoan
            : (int)(Settings.maxLoan * Economy.PriceFactor) / Settings.loanStep * Settings.loanStep;

        private void StartEconomy()
        {
            Economy = new Economy(Settings);
            Cargo.InRecession = () => Economy.InRecession;
        }

        private void EndEconomyMonth()
        {
            var news = Economy.EndMonth(Settings, Calendar.Date.Year);
            if (news != null) Cargo.Announce(news);
        }
    }
}
