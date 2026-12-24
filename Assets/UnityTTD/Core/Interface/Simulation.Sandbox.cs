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
    }
}
