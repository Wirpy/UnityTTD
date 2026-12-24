namespace UnityTTD.Core
{
    /// <summary>The figures a vehicle's window shows.</summary>
    public sealed class VehicleFacts
    {
        /// <summary>The engine or type's name; empty for trams.</summary>
        public string Model = "";
        public int AgeYears;
        public int Reliability;
        public float TopSpeedKmh;
        public int Load;
        public int Capacity;
        public double RunningCostPerYear;
        public double Value;
        /// <summary>Trains only.</summary>
        public int Horsepower;
        public int Weight;
    }

    public partial class Simulation
    {
        public VehicleFacts FactsOf(IVehicle vehicle)
        {
            var facts = new VehicleFacts { Capacity = CapacityOf(vehicle) };
            double running;
            if (vehicle is Train train)
            {
                facts.Model = train.Engine.name;
                facts.AgeYears = train.AgeYears(Settings);
                facts.Reliability = train.ReliabilityPercent;
                facts.TopSpeedKmh = train.TopSpeed * Units.KmhPerTilePerSecond;
                facts.Load = train.Passengers + train.EngineMailLoad;
                foreach (var wagon in train.Wagons) facts.Load += wagon.Load;
                running = 0;
                foreach (var engine in train.Engines)
                {
                    facts.Horsepower += engine.power;
                    facts.Weight += engine.weight;
                    running += engine.runningCostPerYear;
                }
                facts.Value = train.Value;
            }
            else if (vehicle is Craft craft)
            {
                facts.Model = craft.Type.name;
                facts.AgeYears = craft.AgeDays / 365;
                facts.Reliability = craft.ReliabilityPercent;
                facts.TopSpeedKmh = craft.Type.tilesPerSecond * Units.KmhPerTilePerSecond * (craft is Aircraft ? Units.PlaneFactor : 1f);
                facts.Load = craft.Load;
                running = craft.Type.runningCostPerYear;
                facts.Value = craft.Value;
            }
            else
            {
                var road = (RoadVehicle)vehicle;
                facts.AgeYears = road.AgeDays / 365;
                facts.Reliability = road.ReliabilityPercent;
                facts.Value = road.Value;
                if (road is Truck truck)
                {
                    facts.Model = truck.Type.name;
                    facts.TopSpeedKmh = truck.Type.tilesPerSecond * Units.KmhPerTilePerSecond;
                    facts.Load = truck.Load;
                    running = truck.Type.runningCostPerYear;
                }
                else
                {
                    facts.Load = ((Bus)road).Passengers;
                    bool tram = road is Tram;
                    var type = tram ? null : ((Bus)road).Type;
                    if (type != null) facts.Model = type.name;
                    facts.TopSpeedKmh = (tram ? Settings.tramTilesPerSecond : type.tilesPerSecond) * Units.KmhPerTilePerSecond;
                    running = tram ? Settings.tramRunningCostPerYear : type.runningCostPerYear;
                }
            }
            facts.RunningCostPerYear = running * Economy.PriceFactor;
            return facts;
        }
    }
}
