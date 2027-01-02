using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>What a vehicle's details window shows beyond <see cref="VehicleFacts"/>.</summary>
    public partial class Simulation
    {
        /// <summary>The years a vehicle of this kind is meant to last.</summary>
        public int LifeYearsOf(IVehicle vehicle) =>
            vehicle is RoadVehicle ? Settings.roadVehicleLifeYears
            : vehicle is Train ? Settings.trainLifeYears
            : vehicle is Ship ? Settings.shipLifeYears
            : Settings.aircraftLifeYears;

        /// <summary>The year something this many days old was bought.</summary>
        private int YearBought(float ageDays) => Calendar.Date.AddDays(-(int)ageDays).Year;

        /// <summary>How long until a vehicle reaches the end of its life; less than nothing once past it.</summary>
        public float LifeDaysLeft(IVehicle vehicle) => LifeYearsOf(vehicle) * 365f - AgeInDays(vehicle);

        /// <summary>The year a vehicle was bought; of a train, its leading engine.</summary>
        public int BuiltYearOf(IVehicle vehicle) => YearBought(AgeInDays(vehicle));

        /// <summary>The year an engine behind the first was bought.</summary>
        public int BuiltYearOf(Wagon wagon) => YearBought(wagon.Age / Settings.daySeconds);

        /// <summary>What the leading engine of a train is worth on its own.</summary>
        public double EngineValueOf(Train train) => train.ValueOf(train.LeadPrice, train.Age);

        /// <summary>What one wagon or engine behind the first is worth.</summary>
        public double ValueOf(Train train, Wagon wagon) => train.ValueOf(wagon.Price, wagon.Age);

        /// <summary>What a service brings its reliability back to, 0 to 100.</summary>
        public int BestReliabilityOf(IVehicle vehicle) => UpkeepOf(vehicle).BestPercent;

        /// <summary>The day it was last serviced, or bought if it never was.</summary>
        public DateTime LastServiceOf(IVehicle vehicle) => Calendar.Date.AddDays(-UpkeepOf(vehicle).DaysSinceService);

        /// <summary>
        /// Engine power for each tonne of the train when it is full, in hp a tonne: OpenTTD's
        /// "minimum performance".
        /// </summary>
        public float MinPerformanceOf(Train train)
        {
            float weight = train.Engine.weight + Seats(train) * PassengerTonnes + train.EngineMailRoom * CargoTonnes;
            int power = train.Engine.power;
            foreach (var wagon in train.Wagons)
            {
                if (wagon.IsEngine)
                {
                    power += wagon.Engine.power;
                    weight += wagon.Engine.weight;
                    continue;
                }
                weight += CarTonnes;
                if (wagon.IsCarriage) continue;
                int heavy = wagon.CargoId == Mail ? 1 : Math.Max(1, Settings.freightWeight);
                weight += WagonCapacity(wagon, train.RailType) * CargoTonnes * heavy;
            }
            return power / Math.Max(1f, weight);
        }

        private static IEnumerable<List<CargoPacket>> AboardOf(IVehicle vehicle)
        {
            if (vehicle is Train train)
            {
                yield return train.Riding;
                yield return train.EngineMail.Aboard;
                foreach (var wagon in train.Wagons) yield return wagon.Aboard;
            }
            else if (vehicle is Craft craft)
            {
                yield return craft.Hold;
                yield return craft.MailHold;
            }
            else if (vehicle is Truck truck) yield return truck.Packets;
            else yield return ((Bus)vehicle).Packets;
        }

        /// <summary>
        /// What vehicles before this one were already credited with for what it has aboard:
        /// OpenTTD's "transfer credits".
        /// </summary>
        public double TransferCreditsOf(IVehicle vehicle)
        {
            double sum = 0;
            foreach (var packets in AboardOf(vehicle))
            {
                foreach (var packet in packets) sum += packet.FeederShare;
            }
            return sum;
        }

        /// <summary>Where what is in a wagon began its journey, or null if it is empty.</summary>
        public static TileCoord? SourceOf(Wagon wagon) => wagon.Aboard.Count > 0 ? wagon.Aboard[0].Origin : (TileCoord?)null;

        /// <summary>
        /// Where what a road vehicle, ship or aircraft carries began its journey, the oldest
        /// first; null if it is empty.
        /// </summary>
        public static TileCoord? SourceOf(IVehicle vehicle, bool mail = false)
        {
            var packets = vehicle is Craft craft ? (mail ? craft.MailHold : craft.Hold)
                : vehicle is Truck truck ? truck.Packets : vehicle is Bus bus ? bus.Packets : null;
            return packets != null && packets.Count > 0 ? packets[0].Origin : (TileCoord?)null;
        }
    }

    public partial class Truck
    {
        internal List<CargoPacket> Packets => aboard;
    }

    public partial class Bus
    {
        internal List<CargoPacket> Packets => aboard;
    }
}
