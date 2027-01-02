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
        /// <summary>Trains only, in kilonewtons; 0 for a maglev, whose wheels cannot slip.</summary>
        public float TractiveEffort;
        public int BreakdownsSinceService;
    }

    public partial class Simulation
    {
        /// <summary>How fast a vehicle is going now, in km/h: nothing while it stands.</summary>
        public float SpeedKmhOf(IVehicle vehicle)
        {
            if (vehicle is Train train)
                return train.State == TrainState.Running && !train.BrokenDown ? train.Pace * Units.KmhPerTilePerSecond : 0f;
            if (vehicle is Craft craft)
            {
                if (craft.State != CraftState.Moving || craft.BrokenDown) return 0f;
                return craft.Type.tilesPerSecond * Units.KmhPerTilePerSecond * (craft is Aircraft ? Units.PlaneFactor : 1f);
            }
            var road = (RoadVehicle)vehicle;
            bool stands = road.Halted || road.Parked || road.AtStop || road.BrokenDown || road.IsInDepot;
            return stands ? 0f : road.Share * FactsOf(road).TopSpeedKmh;
        }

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
                var track = train.Engine.railType;
                if (track != RailType.Maglev) facts.TractiveEffort = train.TractiveEffortOn(track);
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
            facts.RunningCostPerYear = running * RunningFactor;
            facts.BreakdownsSinceService = UpkeepOf(vehicle).BreakdownsSinceService;
            return facts;
        }
    }
}
