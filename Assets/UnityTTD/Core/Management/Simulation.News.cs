using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    public enum GameRule { TownGrowth, CouncilTolerance, Breakdowns, ServiceInterval, SubsidyMultiplier, SubsidyYears, FoundingTowns, Autorenew, Recessions, Disasters, PlaneCrashes, AirportNoise, ExclusiveRights, RoadWorks, Inflation, UnlimitedMoney, AllVehicles, Upkeep, ReplaceKeepLength, RenewMonthsBefore, RenewMoney }

    /// <summary>The news, the figures for the graphs, and the rules that can change during a game.</summary>
    public partial class Simulation
    {
        private const int NewsKept = 100;

        private readonly List<NewsItem> news = new List<NewsItem>();
        private int cargoNewsSeen;
        /// <summary>Stations that have had their first arrival.</summary>
        private readonly List<TileCoord> visited = new List<TileCoord>();
        private GameRandom management;

        /// <summary>Newest last.</summary>
        public IReadOnlyList<NewsItem> News => news;
        /// <summary>How many items there have ever been, for noticing new ones.</summary>
        public int NewsPosted { get; private set; }
        /// <summary>The last quarters of the company acting, oldest first.</summary>
        public IReadOnlyList<QuarterStats> History => Company.History;

        private static GameRandom ManagementRandom(int seed) => new GameRandom(unchecked(seed * 89 + 29));

        internal void Post(NewsKind kind, string text, TileCoord? tile = null, int company = Nobody)
        {
            news.Add(new NewsItem(Calendar.Date, kind, text, tile, company));
            NewsPosted++;
            if (news.Count > NewsKept) news.RemoveAt(0);
        }

        private void CollectCargoNews()
        {
            for (; cargoNewsSeen < Cargo.News.Count; cargoNewsSeen++) Post(NewsKind.Industry, Cargo.News[cargoNewsSeen]);
        }

        /// <summary>Counts a delivery, announces a station's first, and returns what it pays.</summary>
        /// <summary>Records a delivery and returns what it earns, with any subsidy.</summary>
        private double Deliver(Delivery delivery)
        {
            double earned = delivery.Earned;
            if (delivery.Amount <= 0) return earned;
            Company.QuarterDelivered += delivery.Amount;
            Company.QuarterCargo.Add(delivery.Cargo);
            FirstArrival(delivery);
            double paid = Subsidised(delivery, earned);
            Paid?.Invoke(new Payment(Company.Id, delivery.To, paid * Economy.PaymentFactor));
            return paid;
        }

        /// <summary>Told of every fare, and as a sum below 0 of what each thing built or bought cost, for showing on the map.</summary>
        public Action<Payment> Paid;

        private void FirstArrival(Delivery delivery)
        {
            if (visited.Contains(delivery.To)) return;
            visited.Add(delivery.To);
            var town = NearestTown(delivery.To);
            Post(NewsKind.Station, delivery.Cargo == Delivery.Passengers
                ? $"Citizens celebrate the first passengers at a station in {town.Name}."
                : $"The first {Cargo.Content.Cargo(delivery.Cargo)?.name.ToLowerInvariant()} has been delivered near {town.Name}.", delivery.To);
        }

        private void MonthlyManagement()
        {
            MonthlyTownActions();
            MonthlySubsidies();
            CallInForReplacement();
            if ((Calendar.Date.Month - 1) % 3 == 0)
            {
                foreach (var company in companies) RecordQuarter(company);
            }
            MonthlyModels();
            if (Calendar.Date.Month == 1) StartFleetYear();
        }

        private void RecordQuarter(Company company)
        {
            int quarter = (Calendar.Date.Month - 1) / 3;
            company.Record(new QuarterStats
            {
                Year = quarter == 0 ? Calendar.Date.Year - 1 : Calendar.Date.Year,
                Quarter = quarter == 0 ? 4 : quarter,
                Income = company.QuarterIncome,
                OperatingProfit = company.QuarterIncome - company.QuarterRunning,
                Delivered = company.QuarterDelivered,
                CompanyValue = CompanyValue(company),
                CargoTypes = company.QuarterCargo.Count,
            });
            company.History[company.History.Count - 1].Score = PerformanceScore(company);
            company.QuarterIncome = company.QuarterRunning = 0;
            company.QuarterDelivered = 0;
            company.QuarterCargo.Clear();
        }

        public int RuleValue(GameRule rule)
        {
            switch (rule)
            {
                case GameRule.TownGrowth: return Settings.townGrowthRate;
                case GameRule.CouncilTolerance: return Settings.townCouncilTolerance;
                case GameRule.Breakdowns: return Settings.vehicleBreakdowns;
                case GameRule.ServiceInterval: return Settings.serviceIntervalDays;
                case GameRule.SubsidyMultiplier: return Settings.subsidyMultiplier;
                case GameRule.SubsidyYears: return Settings.subsidyYears;
                case GameRule.FoundingTowns: return Settings.foundingTowns ? 1 : 0;
                case GameRule.Recessions: return Settings.recessions ? 1 : 0;
                case GameRule.Disasters: return Settings.disasters ? 1 : 0;
                case GameRule.PlaneCrashes: return Settings.planeCrashes;
                case GameRule.AirportNoise: return Settings.airportNoise ? 1 : 0;
                case GameRule.ExclusiveRights: return Settings.exclusiveRights ? 1 : 0;
                case GameRule.RoadWorks: return Settings.fundRoads ? 1 : 0;
                case GameRule.Inflation: return Settings.inflation ? 1 : 0;
                case GameRule.UnlimitedMoney: return Settings.unlimitedMoney ? 1 : 0;
                case GameRule.AllVehicles: return Settings.allVehicles ? 1 : 0;
                case GameRule.Upkeep: return Settings.infrastructureMaintenance ? 1 : 0;
                case GameRule.ReplaceKeepLength: return Company.ReplaceKeepLength ? 1 : 0;
                case GameRule.RenewMonthsBefore: return Company.RenewMonthsBefore;
                case GameRule.RenewMoney: return Company.RenewMoney;
                default: return Company.Autorenew ? 1 : 0;
            }
        }

        /// <summary>
        /// Changes a rule of this game. Values out of range are pulled into it. Autorenew and how
        /// vehicles are replaced are each company's own choice; the rest only the first company may change.
        /// </summary>
        public CommandResult SetRule(GameRule rule, int value)
        {
            int Within(int highest) => Math.Max(0, Math.Min(highest, value));
            bool own = rule == GameRule.Autorenew || rule == GameRule.ReplaceKeepLength
                || rule == GameRule.RenewMonthsBefore || rule == GameRule.RenewMoney;
            if (!own && acting.Id != 0) return CommandResult.Fail($"Only {companies[0].Name} can change the rules of the game.");
            switch (rule)
            {
                case GameRule.TownGrowth:
                    Settings.townGrowthRate = Within(4);
                    foreach (var town in Towns) DecideGrowth(town);
                    break;
                case GameRule.CouncilTolerance: Settings.townCouncilTolerance = Within(3); break;
                case GameRule.Breakdowns: Settings.vehicleBreakdowns = Within(2); break;
                case GameRule.ServiceInterval: Settings.serviceIntervalDays = Within(800); break;
                case GameRule.SubsidyMultiplier: Settings.subsidyMultiplier = Within(3); break;
                case GameRule.SubsidyYears: Settings.subsidyYears = Within(100); break;
                case GameRule.FoundingTowns: Settings.foundingTowns = value != 0; break;
                case GameRule.Recessions: Settings.recessions = value != 0; break;
                case GameRule.Disasters: Settings.disasters = value != 0; break;
                case GameRule.PlaneCrashes: Settings.planeCrashes = Within(2); break;
                case GameRule.AirportNoise: Settings.airportNoise = value != 0; break;
                case GameRule.ExclusiveRights: Settings.exclusiveRights = value != 0; break;
                case GameRule.RoadWorks: Settings.fundRoads = value != 0; break;
                case GameRule.Inflation: Settings.inflation = value != 0; break;
                case GameRule.UnlimitedMoney:
                    Settings.unlimitedMoney = value != 0;
                    Settings.sandbox |= value != 0;
                    break;
                case GameRule.AllVehicles:
                    Settings.allVehicles = value != 0;
                    Settings.sandbox |= value != 0;
                    break;
                case GameRule.Upkeep: Settings.infrastructureMaintenance = value != 0; break;
                case GameRule.ReplaceKeepLength: Company.ReplaceKeepLength = value != 0; break;
                case GameRule.RenewMonthsBefore:
                    Company.RenewMonthsBefore = Math.Max(-MostRenewMonths, Math.Min(MostRenewMonths, value));
                    break;
                case GameRule.RenewMoney: Company.RenewMoney = Within(MostRenewMoney); break;
                default: Company.Autorenew = value != 0; break;
            }
            return CommandResult.Success;
        }
    }
}
