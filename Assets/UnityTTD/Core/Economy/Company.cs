namespace UnityTTD.Core
{
    public class Company
    {
        public double Money { get; private set; }
        public double TotalEarned { get; private set; }
        public double TotalSpent { get; private set; }

        public Company(double startMoney) => Money = startMoney;

        internal void Earn(double amount)
        {
            Money += amount;
            TotalEarned += amount;
        }

        internal void Spend(double amount)
        {
            Money -= amount;
            TotalSpent += amount;
        }
    }
}
