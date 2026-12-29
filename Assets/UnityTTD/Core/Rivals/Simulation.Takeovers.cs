using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// What companies are worth, buying them and going bankrupt. As in OpenTTD, a company that
    /// stays in trouble is warned, offered for sale, and closed if nobody takes it. A player's
    /// company is only sold or closed in a network game: playing alone, the warning is all.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>Months in trouble before a company is warned, offered for sale and closed.</summary>
        public const int MonthsUntilWarning = 4;
        public const int MonthsUntilForSale = 7;
        public const int MonthsUntilClosed = 10;
        /// <summary>What each facility of a station counts for, as in OpenTTD.</summary>
        private const int StationWorth = 2500;

        /// <summary>Whether others can join this game, set by the host and by those who join.</summary>
        public bool Networked { get; internal set; }

        /// <summary>Whether this company is sold or closed if it stays in trouble.</summary>
        public bool CanGoBankrupt(Company company) => !company.Closed && (company.Computer || Networked);

        public bool IsForSale(Company company) => CanGoBankrupt(company) && company.MonthsInTrouble >= MonthsUntilForSale;

        /// <summary>As in OpenTTD, a computer company can be bought out even while it does well, when playing alone.</summary>
        public bool CanBeBought(Company company) =>
            company.Id != acting.Id && !company.Closed && (IsForSale(company) || company.Computer && !Networked);

        /// <summary>The same, never below 1.</summary>
        public double CompanyValue(Company company) => System.Math.Max(1, NetWorth(company));

        /// <summary>
        /// As in OpenTTD: cash after the loan, each kind of facility of each station, and one and a
        /// half times what the vehicles are worth. It may be below zero.
        /// </summary>
        private double NetWorth(Company company)
        {
            double value = company.Money - company.Loan;
            double vehicles = 0;
            foreach (var vehicle in Vehicles) vehicles += vehicle.Owner == company.Id ? vehicle.Value : 0;
            foreach (var pair in loose)
            {
                if (Map.OwnerAt(pair.Key) != company.Id) continue;
                foreach (var wagon in pair.Value) vehicles += LooseValue(wagon);
            }
            var facilities = new HashSet<(object, System.Type)>();
            foreach (var station in Parts())
            {
                if (station.Owner == company.Id) facilities.Add((station.Whole, station.GetType()));
            }
            foreach (var stop in truckStops) value += stop.Owner == company.Id ? Inflated(StationWorth) : 0;
            value += facilities.Count * Inflated(StationWorth) + vehicles * 1.5;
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
        public int TakeoverPrice(Company company)
        {
            double price = IsForSale(company) ? CompanyValue(company) : NetWorth(company);
            if (!IsForSale(company))
            {
                // What it has, leaving its cash aside, its debt, and two years of what its vehicles earn.
                price += 2.0 * company.Loan - company.Money;
                if (company.Money < 0) price -= company.Money;
                double earned = 0;
                foreach (var vehicle in Vehicles) earned += vehicle.Owner == company.Id ? vehicle.ProfitLastYear : 0;
                price += 2 * System.Math.Max(0, earned);
            }
            return (int)System.Math.Min(int.MaxValue / 2, System.Math.Max(Inflated(1000), System.Math.Round(price)));
        }

        internal CommandResult BuyCompany(int id)
        {
            if (id < 0 || id >= companies.Count || id == acting.Id || !CanBeBought(companies[id])) return CommandResult.Fail("That company is not for sale.");
            var bought = companies[id];
            int price = TakeoverPrice(bought);
            if (Company.Money < price) return CommandResult.Fail($"You need {price} money to buy {bought.Name}.");
            Company.Spend(price, FinanceCategory.Other);
            PassOn(id, acting.Id);
            bought.Closed = true;
            Cargo.Announce($"{acting.Name} has bought {bought.Name}.", NewsKind.Company);
            return CommandResult.Success;
        }

        /// <summary>Starts a player over, in the same place in the list, after their company was bought or closed.</summary>
        internal CommandResult RestartCompany()
        {
            var old = acting;
            if (!old.Closed || old.Computer) return CommandResult.Fail("Your company is still trading.");
            var company = new Company(Settings.startMoney, Settings.startLoan, Calendar.EconomyDate.Year)
            {
                Id = old.Id, Name = old.Name, FoundedAs = old.FoundedAs, Manager = old.Manager, Colour = old.Colour,
                Autorenew = Settings.autorenew, RenewMonthsBefore = Settings.autorenewMonthsBefore, RenewMoney = Settings.autorenewMoney,
            };
            company.CopyLiveries(old);
            companies[old.Id] = company;
            // The councils do not hold the old company against the new one.
            foreach (var town in Towns) town.Forget(company.Id);
            Cargo.Announce($"{company.Name} is starting again.", NewsKind.Company);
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
            foreach (var free in new List<FreeTrack>(Map.FreeTracks))
            {
                if (free.Owner != from) continue;
                free.Owner = to;
                Map.Redraw(free.Tile);
            }
            foreach (var free in new List<FreeRoad>(Map.FreeRoads))
            {
                if (free.Owner == from) free.Owner = to;
                if (free.Tram && free.TramOwner == from) free.TramOwner = to;
                Map.Redraw(free.Tile);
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
                if (company.Closed) continue;
                if (company.MonthsInTrouble == MonthsUntilWarning) Cargo.Announce($"{company.Name} is in trouble: it owes more than the bank would lend.", NewsKind.Company);
                if (!CanGoBankrupt(company)) continue;
                if (company.MonthsInTrouble == MonthsUntilForSale) Cargo.Announce($"{company.Name} is in trouble and can be bought.", NewsKind.Company);
                if (company.MonthsInTrouble < MonthsUntilClosed) continue;
                PassOn(company.Id, Nobody);
                company.Closed = true;
                Cargo.Announce($"{company.Name} has gone out of business.", NewsKind.Company);
            }
        }
    }
}
