using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    public enum GameRule { TownGrowth, CouncilTolerance, Breakdowns, ServiceInterval, SubsidyMultiplier, SubsidyYears, FoundingTowns, Autorenew }

    /// <summary>The news, the figures for the graphs, and the rules that can change during a game.</summary>
    public partial class Simulation
    {
        private const int NewsKept = 100;
        private const int QuartersKept = 24;

        private readonly List<NewsItem> news = new List<NewsItem>();
        private int cargoNewsSeen;
        private readonly List<QuarterStats> history = new List<QuarterStats>();
        private int quarterDelivered;
        /// <summary>Stations that have had their first arrival.</summary>
        private readonly List<TileCoord> visited = new List<TileCoord>();
        private GameRandom management;

        /// <summary>Newest last.</summary>
        public IReadOnlyList<NewsItem> News => news;
        /// <summary>How many items there have ever been, for noticing new ones.</summary>
        public int NewsPosted { get; private set; }
        /// <summary>The last quarters, oldest first.</summary>
        public IReadOnlyList<QuarterStats> History => history;

        private static GameRandom ManagementRandom(int seed) => new GameRandom(unchecked(seed * 89 + 29));

        internal void Post(NewsKind kind, string text, TileCoord? tile = null)
        {
            news.Add(new NewsItem(Calendar.Date, kind, text, tile));
            NewsPosted++;
            if (news.Count > NewsKept) news.RemoveAt(0);
        }

        private void CollectCargoNews()
        {
            for (; cargoNewsSeen < Cargo.News.Count; cargoNewsSeen++) Post(NewsKind.Industry, Cargo.News[cargoNewsSeen]);
        }

        /// <summary>Counts a delivery, announces a station's first, and returns what it pays.</summary>
        private double Deliver(Delivery delivery, double earned)
        {
            if (delivery.Amount <= 0) return earned;
            quarterDelivered += delivery.Amount;
            FirstArrival(delivery);
            return Subsidised(delivery, earned);
        }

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
            if ((Calendar.Date.Month - 1) % 3 == 0) RecordQuarter();
            if (Calendar.Date.Month != 1) return;
            StartFleetYear();
            foreach (var engine in Settings.engines)
            {
                if (engine.year == Calendar.Date.Year) Post(NewsKind.Vehicle, $"New engine available: {engine.name}.");
            }
        }

        public double CompanyValue
        {
            get
            {
                double value = Company.Money - Company.Loan;
                foreach (var vehicle in Vehicles) value += vehicle.Value;
                return value;
            }
        }

        private void RecordQuarter()
        {
            int quarter = (Calendar.Date.Month - 1) / 3;
            history.Add(new QuarterStats
            {
                Year = quarter == 0 ? Calendar.Date.Year - 1 : Calendar.Date.Year,
                Quarter = quarter == 0 ? 4 : quarter,
                Income = Company.QuarterIncome,
                OperatingProfit = Company.QuarterIncome - Company.QuarterRunning,
                Delivered = quarterDelivered,
                CompanyValue = CompanyValue,
            });
            if (history.Count > QuartersKept) history.RemoveAt(0);
            Company.QuarterIncome = Company.QuarterRunning = 0;
            quarterDelivered = 0;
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
                default: return Settings.autorenew ? 1 : 0;
            }
        }

        /// <summary>Changes a rule of this game. Values out of range are pulled into it.</summary>
        public CommandResult SetRule(GameRule rule, int value)
        {
            int Within(int highest) => Math.Max(0, Math.Min(highest, value));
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
                default: Settings.autorenew = value != 0; break;
            }
            return CommandResult.Success;
        }
    }
}
