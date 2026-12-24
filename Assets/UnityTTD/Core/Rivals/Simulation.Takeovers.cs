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
            foreach (var vehicle in Vehicles) value += vehicle.Owner == company.Id ? vehicle.Value : 0;
            foreach (var pair in loose)
            {
                if (Map.OwnerAt(pair.Key) != company.Id) continue;
                foreach (var wagon in pair.Value) value += LooseValue(wagon);
            }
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
            // Loose vehicles go with their depots, or with the company that owned them.
            if (to == Nobody)
            {
                foreach (var tile in new List<TileCoord>(loose.Keys))
                {
                    if (Map.OwnerAt(tile) == from) loose.Remove(tile);
                }
            }
            for (int y = 0; y < Map.Height; y++)
            {
                for (int x = 0; x < Map.Width; x++)
                {
                    var tile = new TileCoord(x, y);
                    if (Map.OwnerAt(tile) == from) Map.SetOwner(tile, to);
                    if (Map.RoadOwnerAt(tile) == from) Map.SetRoadOwner(tile, to);
                    if (Map.TramOwnerAt(tile) == from) Map.SetTramOwner(tile, to);
                }
            }
            foreach (var stop in stops) stop.Owner = stop.Owner == from ? to : stop.Owner;
            foreach (var station in railStations) station.Owner = station.Owner == from ? to : station.Owner;
            foreach (var stop in truckStops) stop.Owner = stop.Owner == from ? to : stop.Owner;
            foreach (var dock in docks) dock.Owner = dock.Owner == from ? to : dock.Owner;
            foreach (var airport in airports) airport.Owner = airport.Owner == from ? to : airport.Owner;
            // A closed company's groups, replacement plans and subsidies go with its vehicles.
            foreach (var vehicle in Vehicles)
            {
                if (vehicle.Owner == from) SetGroupId(vehicle, 0);
            }
            groups.RemoveAll(g => g.Owner == from);
            // Its headquarters comes down; a buyer keeps their own, and takes over the signs.
            var headquarters = companies[from].Headquarters;
            if (headquarters.HasValue)
            {
                foreach (var tile in HeadquartersTiles(headquarters.Value))
                {
                    Map.SetOwner(tile, Nobody);
                    Map[tile] = TileType.Grass;
                }
                companies[from].Headquarters = null;
            }
            foreach (var sign in signs) sign.Owner = sign.Owner == from ? to : sign.Owner;
            if (to == Nobody)
            {
                for (int y = 0; y < Map.Height; y++)
                {
                    for (int x = 0; x < Map.Width; x++)
                    {
                        var tile = new TileCoord(x, y);
                        if (Map[tile] == TileType.OwnedLand && Map.OwnerAt(tile) == Nobody) Map[tile] = TileType.Grass;
                    }
                }
            }
            foreach (var town in Towns)
            {
                if (town.ExclusiveMonths == 0 || town.ExclusiveCompany != from) continue;
                if (to == Nobody) town.EndExclusive();
                else town.GrantExclusive(to, town.ExclusiveMonths);
            }
            replaceRules.RemoveAll(r => r.Owner == from);
            foreach (var subsidy in subsidies)
            {
                if (subsidy.Winner == from) subsidy.Winner = to;
            }
            if (to == Nobody)
            {
                // Vehicles cannot belong to nobody; the roads and stations stay for anyone to use.
                buses.RemoveAll(v => v.Owner == from);
                trucks.RemoveAll(v => v.Owner == from);
                trains.RemoveAll(v => v.Owner == from);
                trams.RemoveAll(v => v.Owner == from);
                ships.RemoveAll(v => v.Owner == from);
                aircraft.RemoveAll(v => v.Owner == from);
                return;
            }
            foreach (var vehicle in RoadVehicles)
            {
                if (vehicle.Owner != from) continue;
                vehicle.Number = NextNumberFor(vehicle.Kind, to);
                vehicle.Owner = to;
            }
            foreach (var train in trains)
            {
                if (train.Owner != from) continue;
                train.Number = NextNumberFor(VehicleKind.Train, to);
                train.Owner = to;
            }
            var craft = new List<Craft>(ships);
            craft.AddRange(aircraft);
            foreach (var one in craft)
            {
                if (one.Owner != from) continue;
                one.Number = NextNumberFor(one.Kind, to);
                one.Owner = to;
            }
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
