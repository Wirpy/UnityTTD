using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// What companies are worth, and buying them. As in OpenTTD, a computer company that is in
    /// trouble is offered for sale, and closes if nobody takes it.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>Months in trouble before a company is offered for sale, and before it closes.</summary>
        public const int MonthsUntilForSale = 3;
        public const int MonthsUntilClosed = 15;
        private const int StationWorth = 100;

        public bool IsForSale(Company company) => company.Computer && !company.Closed && company.MonthsInTrouble >= MonthsUntilForSale;

        /// <summary>Cash after the loan, plus its vehicles and stations.</summary>
        public double CompanyValue(Company company)
        {
            double value = company.Money - company.Loan;
            foreach (var vehicle in RoadVehicles) value += vehicle.Owner == company.Id ? vehicle.Value : 0;
            foreach (var train in trains) value += train.Owner == company.Id ? train.Price : 0;
            foreach (var station in Stations) value += station.Owner == company.Id ? Price(StationWorth) : 0;
            foreach (var stop in truckStops) value += stop.Owner == company.Id ? Price(StationWorth) : 0;
            return value;
        }

        /// <summary>The companies still trading, the most valuable first.</summary>
        public List<Company> League()
        {
            var league = new List<Company>();
            foreach (var company in companies)
            {
                if (!company.Closed) league.Add(company);
            }
            // Ties keep the order of founding, so every computer lists them the same way.
            league.Sort((a, b) =>
            {
                int byValue = CompanyValue(b).CompareTo(CompanyValue(a));
                return byValue != 0 ? byValue : a.Id.CompareTo(b.Id);
            });
            return league;
        }

        /// <summary>What it costs to buy a company that is for sale.</summary>
        public int TakeoverPrice(Company company) => (int)System.Math.Max(Price(1000), System.Math.Round(CompanyValue(company)));

        internal CommandResult BuyCompany(int id)
        {
            if (id < 0 || id >= companies.Count || id == acting.Id || !IsForSale(companies[id])) return CommandResult.Fail("That company is not for sale.");
            var bought = companies[id];
            int price = TakeoverPrice(bought);
            if (Company.Money < price) return CommandResult.Fail($"You need {price} money to buy {bought.Name}.");
            Company.Spend(price, FinanceCategory.Other);
            PassOn(id, acting.Id);
            bought.Closed = true;
            Cargo.Announce($"{acting.Name} has bought {bought.Name}.");
            return CommandResult.Success;
        }

        /// <summary>Gives everything one company owns to another, or to nobody.</summary>
        private void PassOn(int from, int to)
        {
            for (int y = 0; y < Map.Size; y++)
            {
                for (int x = 0; x < Map.Size; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (Map.OwnerAt(tile) == from) Map.SetOwner(tile, to);
                    if (Map.RoadOwnerAt(tile) == from) Map.SetRoadOwner(tile, to);
                }
            }
            foreach (var stop in stops) stop.Owner = stop.Owner == from ? to : stop.Owner;
            foreach (var station in railStations) station.Owner = station.Owner == from ? to : station.Owner;
            foreach (var stop in truckStops) stop.Owner = stop.Owner == from ? to : stop.Owner;
            if (to == Nobody)
            {
                // Vehicles cannot belong to nobody; the roads and stations stay for anyone to use.
                buses.RemoveAll(v => v.Owner == from);
                trucks.RemoveAll(v => v.Owner == from);
                trains.RemoveAll(v => v.Owner == from);
                return;
            }
            foreach (var vehicle in RoadVehicles) vehicle.Owner = vehicle.Owner == from ? to : vehicle.Owner;
            foreach (var train in trains) train.Owner = train.Owner == from ? to : train.Owner;
        }

        private void CheckCompaniesInTrouble()
        {
            foreach (var company in companies)
            {
                if (!company.Computer || company.Closed) continue;
                if (company.MonthsInTrouble == MonthsUntilForSale) Cargo.Announce($"{company.Name} is in trouble and can be bought.");
                if (company.MonthsInTrouble < MonthsUntilClosed) continue;
                PassOn(company.Id, Nobody);
                company.Closed = true;
                Cargo.Announce($"{company.Name} has gone out of business.");
            }
        }
    }
}
