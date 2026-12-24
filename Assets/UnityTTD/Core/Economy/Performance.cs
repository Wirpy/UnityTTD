using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>One of the measures a company is scored on.</summary>
    public readonly struct ScoreLine
    {
        public readonly string Name;
        /// <summary>What is counted, and what it takes for full points.</summary>
        public readonly double Have, Needed;
        public readonly int MaxPoints;

        public ScoreLine(string name, double have, double needed, int maxPoints)
        {
            Name = name;
            Have = have;
            Needed = needed;
            MaxPoints = maxPoints;
        }

        public int Points => (int)(Math.Max(0, Math.Min(Have, Needed)) * MaxPoints / Needed);
    }

    /// <summary>OpenTTD's performance rating: nine measures that add up to 1000.</summary>
    public partial class Simulation
    {
        /// <summary>A station counts when something has called there this recently, in rating periods.</summary>
        private const int ServedWithinPeriods = 20;

        public int PerformanceScore(Company company)
        {
            int score = 0;
            foreach (var line in Performance(company)) score += line.Points;
            return score;
        }

        public List<ScoreLine> Performance(Company company)
        {
            int profitable = 0;
            double? worst = null;
            foreach (var vehicle in Vehicles)
            {
                if (vehicle.Owner != company.Id) continue;
                if (vehicle.ProfitLastYear > 0) profitable++;
                // Only those old enough to have had a whole year.
                if (AgeInDays(vehicle) > 730) worst = Math.Min(worst ?? double.MaxValue, vehicle.ProfitLastYear);
            }

            var history = company.History;
            double leastIncome = double.MaxValue, mostIncome = 0, delivered = 0;
            int cargoTypes = history.Count > 0 ? history[history.Count - 1].CargoTypes : 0;
            for (int i = Math.Max(0, history.Count - 12); i < history.Count; i++)
            {
                leastIncome = Math.Min(leastIncome, history[i].OperatingProfit);
                mostIncome = Math.Max(mostIncome, history[i].OperatingProfit);
                if (i >= history.Count - 4) delivered += history[i].Delivered;
            }
            if (history.Count == 0) leastIncome = 0;

            return new List<ScoreLine>
            {
                new ScoreLine("Vehicles", profitable, 120, 100),
                new ScoreLine("Stations", ServedStations(company.Id), 80, 100),
                new ScoreLine("Min. profit", Math.Max(0, worst ?? 0), 10000, 100),
                new ScoreLine("Min. income", Math.Max(0, leastIncome), 50000, 50),
                new ScoreLine("Max. income", mostIncome, 100000, 100),
                new ScoreLine("Delivered", delivered, 40000, 400),
                new ScoreLine("Cargo", cargoTypes, 8, 50),
                new ScoreLine("Money", Math.Max(0, company.Money), 10000000, 50),
                new ScoreLine("Loan", Math.Max(0, 250000 - company.Loan), 250000, 50),
            };
        }

        private int ServedStations(int company)
        {
            float seconds = ServedWithinPeriods * Settings.periodSeconds;
            int count = 0;
            foreach (var part in Parts())
            {
                if (part.Owner != company) continue;
                var cargo = part is RailStation rail ? rail.Cargo : (part as HubStation)?.Cargo;
                if (part.UsedWithin(seconds) || (cargo != null && cargo.UsedWithin(ServedWithinPeriods))) count++;
            }
            foreach (var stop in truckStops)
            {
                if (stop.Owner == company && stop.Cargo.UsedWithin(ServedWithinPeriods)) count++;
            }
            return count;
        }

        private float AgeInDays(IVehicle vehicle) => vehicle is RoadVehicle road ? road.AgeDays
            : vehicle is Craft craft ? craft.AgeDays : ((Train)vehicle).Age / Settings.daySeconds;
    }
}
