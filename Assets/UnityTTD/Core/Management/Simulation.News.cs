using System.Linq;
using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    public enum GameRule { TownGrowth, CouncilTolerance, Breakdowns, ServiceInterval, SubsidyMultiplier, SubsidyYears, FoundingTowns, Autorenew, Recessions, Disasters, PlaneCrashes, AirportNoise, ExclusiveRights, RoadWorks, Inflation, UnlimitedMoney, AllVehicles, Upkeep, ReplaceKeepLength, RenewMonthsBefore, RenewMoney, PassengerSharing, MailSharing, ValuablesSharing, CargoSharing, DistanceEffect, ReturnSize, DestinationAccuracy, Rivals, RivalInterval, EconomyType, MinutesPerYear, FreightWeight, MaxTrains, MaxRoadVehicles, MaxShips, MaxAircraft, TownCargoScale, IndustryCargoScale, CargoAgeing, MagicBulldozer, PerfectRatings, SetProduction, PlaneSpeed, NoElectricRail, TreeGrowth, ReverseAtSignals, StopsOnRivalRoads, CrossRivalTrack, SemaphoresBefore, ServiceInPercent }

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
            for (; cargoNewsSeen < Cargo.News.Count; cargoNewsSeen++)
            {
                var (kind, tile) = Cargo.About(cargoNewsSeen);
                Post(kind, Cargo.News[cargoNewsSeen], tile);
            }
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
            if ((Calendar.EconomyDate.Month - 1) % 3 == 0)
            {
                foreach (var company in companies) RecordQuarter(company);
            }
            MonthlyModels();
            if (Calendar.EconomyDate.Month == 1) StartFleetYear();
        }

        private void RecordQuarter(Company company)
        {
            int quarter = (Calendar.EconomyDate.Month - 1) / 3;
            company.Record(new QuarterStats
            {
                Year = quarter == 0 ? Calendar.EconomyDate.Year - 1 : Calendar.EconomyDate.Year,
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
                case GameRule.ServiceInPercent: return Settings.serviceIntervalsArePercent ? 1 : 0;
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
                case GameRule.PassengerSharing: return (int)SharingOf(Delivery.Passengers);
                case GameRule.MailSharing: return (int)SharingOf(Mail);
                case GameRule.ValuablesSharing: return (int)SharingOf(Valuables);
                case GameRule.CargoSharing: return (int)SharingOf("goods");
                case GameRule.DistanceEffect: return Settings.distanceEffect;
                case GameRule.ReturnSize: return Settings.returnSize;
                case GameRule.DestinationAccuracy: return Settings.destinationAccuracy;
                case GameRule.Rivals: return Settings.rivals;
                case GameRule.RivalInterval: return Settings.rivalStartInterval;
                case GameRule.EconomyType: return Settings.economyType;
                case GameRule.MinutesPerYear: return Settings.minutesPerYear;
                case GameRule.FreightWeight: return Settings.freightWeight;
                case GameRule.MaxTrains: return Settings.maxTrains;
                case GameRule.MaxRoadVehicles: return Settings.maxRoadVehicles;
                case GameRule.MaxShips: return Settings.maxShips;
                case GameRule.MaxAircraft: return Settings.maxAircraft;
                case GameRule.TownCargoScale: return Settings.townCargoScale;
                case GameRule.IndustryCargoScale: return Settings.industryCargoScale;
                case GameRule.CargoAgeing: return Settings.cargoAgeing;
                case GameRule.MagicBulldozer: return Settings.magicBulldozer ? 1 : 0;
                case GameRule.PerfectRatings: return Settings.perfectRatings ? 1 : 0;
                case GameRule.SetProduction: return Settings.setProduction ? 1 : 0;
                case GameRule.PlaneSpeed: return Settings.planeSpeedDivisor;
                case GameRule.NoElectricRail: return Settings.noElectricRail ? 1 : 0;
                case GameRule.TreeGrowth: return Settings.treeGrowth ? 1 : 0;
                case GameRule.ReverseAtSignals: return Settings.reverseAtSignals ? 1 : 0;
                case GameRule.StopsOnRivalRoads: return Settings.roadStopOnCompetitorRoad ? 1 : 0;
                case GameRule.CrossRivalTrack: return Settings.crossingWithCompetitor ? 1 : 0;
                case GameRule.SemaphoresBefore: return Settings.semaphoreBuildBefore;
                default: return Company.Autorenew ? 1 : 0;
            }
        }

        /// <summary>Makes the electric engines run on plain rail, or back on wires, as the rules say.</summary>
        private void SetWires()
        {
            foreach (var engine in Settings.engines)
            {
                if (Settings.noElectricRail && engine.railType == RailType.Electric)
                {
                    engine.railType = RailType.Rail;
                    engine.wired = true;
                }
                else if (!Settings.noElectricRail && engine.wired)
                {
                    engine.railType = RailType.Electric;
                    engine.wired = false;
                }
            }
        }

        private bool WiredEngineInUse() =>
            trains.Exists(t => t.Vehicles().Exists(v => v.IsEngine && v.Engine.wired))
            || loose.Values.Any(row => row.Any(v => v.IsEngine && v.Engine.wired));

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
                case GameRule.ServiceInterval:
                    int every = Settings.serviceIntervalsArePercent && value > 0
                        ? Math.Max(LeastServicePercent, Within(MostServicePercent)) : Within(800);
                    Settings.serviceIntervalDays = Settings.shipServiceDays = Settings.aircraftServiceDays = every;
                    break;
                case GameRule.ServiceInPercent:
                    if (Settings.serviceIntervalsArePercent == (value != 0)) break;
                    Settings.serviceIntervalsArePercent = value != 0;
                    // The numbers mean something else now, so each goes back to its usual one, as in OpenTTD.
                    if (Settings.serviceIntervalDays <= 0) break;
                    var usual = new GameSettings();
                    Settings.serviceIntervalDays = value != 0 ? UsualServicePercent : usual.serviceIntervalDays;
                    Settings.shipServiceDays = value != 0 ? UsualServicePercent : usual.shipServiceDays;
                    Settings.aircraftServiceDays = value != 0 ? UsualServicePercent : usual.aircraftServiceDays;
                    break;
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
                case GameRule.PassengerSharing:
                    Settings.passengerDestinations = Within(2) != 0;
                    Settings.passengerAsymmetric = Within(2) == 1;
                    ForgetDestinations();
                    break;
                case GameRule.MailSharing:
                    Settings.mailDestinations = Within(2) != 0;
                    Settings.mailSymmetric = Within(2) == 2;
                    ForgetDestinations();
                    break;
                case GameRule.ValuablesSharing:
                    Settings.valuablesSharing = Within(2) + 1;
                    ForgetDestinations();
                    break;
                case GameRule.CargoSharing:
                    // Valuables keep the sharing they have.
                    if (Settings.valuablesSharing == 0) Settings.valuablesSharing = (int)SharingOf(Valuables) + 1;
                    Settings.cargoDestinations = Within(2) != 0;
                    Settings.cargoSymmetric = Within(2) == 2;
                    ForgetDestinations();
                    break;
                case GameRule.DistanceEffect: Settings.distanceEffect = Within(200); break;
                case GameRule.ReturnSize: Settings.returnSize = Within(100); break;
                case GameRule.DestinationAccuracy: Settings.destinationAccuracy = Math.Max(1, Within(64)); break;
                case GameRule.Rivals:
                    Settings.rivals = Within(MostRivals);
                    // All at once means now, not at the next look for a gap.
                    if (Settings.rivalStartInterval == 0) nextRivalDay = 0;
                    break;
                case GameRule.RivalInterval:
                    Settings.rivalStartInterval = Within(500);
                    ScheduleRival();
                    break;
                case GameRule.EconomyType: Settings.economyType = Within(2); break;
                case GameRule.MinutesPerYear:
                    // Never faster than the economy, which takes about 12.
                    Settings.minutesPerYear = value <= 0 ? 0 : Math.Max(12, Within(10080));
                    break;
                case GameRule.FreightWeight: Settings.freightWeight = Math.Max(1, Within(255)); break;
                case GameRule.MaxTrains: Settings.maxTrains = Within(10000); break;
                case GameRule.MaxRoadVehicles: Settings.maxRoadVehicles = Within(10000); break;
                case GameRule.MaxShips: Settings.maxShips = Within(10000); break;
                case GameRule.MaxAircraft: Settings.maxAircraft = Within(10000); break;
                case GameRule.TownCargoScale: Settings.townCargoScale = Math.Max(15, Within(300)); break;
                case GameRule.IndustryCargoScale: Settings.industryCargoScale = Math.Max(15, Within(300)); break;
                case GameRule.CargoAgeing: Settings.cargoAgeing = Within(250); break;
                case GameRule.MagicBulldozer:
                    Settings.magicBulldozer = value != 0;
                    Settings.sandbox |= value != 0;
                    break;
                case GameRule.PerfectRatings:
                    Settings.perfectRatings = value != 0;
                    Settings.sandbox |= value != 0;
                    break;
                case GameRule.SetProduction:
                    Settings.setProduction = value != 0;
                    Settings.sandbox |= value != 0;
                    break;
                case GameRule.PlaneSpeed: Settings.planeSpeedDivisor = Math.Max(1, Within(4)); break;
                case GameRule.NoElectricRail:
                    if (value == 0 && WiredEngineInUse()) return CommandResult.Fail("Sell the electric trains first.");
                    Settings.noElectricRail = value != 0;
                    SetWires();
                    break;
                case GameRule.TreeGrowth: Settings.treeGrowth = value != 0; break;
                case GameRule.ReverseAtSignals: Settings.reverseAtSignals = value != 0; break;
                case GameRule.StopsOnRivalRoads: Settings.roadStopOnCompetitorRoad = value != 0; break;
                case GameRule.CrossRivalTrack: Settings.crossingWithCompetitor = value != 0; break;
                case GameRule.SemaphoresBefore: Settings.semaphoreBuildBefore = Within(5000); break;
                default: Company.Autorenew = value != 0; break;
            }
            return CommandResult.Success;
        }
    }
}
