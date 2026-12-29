using System.Collections.Generic;

namespace UnityTTD.Core
{
    public enum VehicleKind { Bus, Truck, Train, Tram, Ship, Aircraft }

    /// <summary>What vehicle lists, groups and autoreplace need to know about any vehicle.</summary>
    public interface IVehicle
    {
        VehicleKind Kind { get; }
        /// <summary>The id of the company that owns it.</summary>
        int Owner { get; }
        /// <summary>Counts from 1 for each company and kind, and stays with the vehicle for its life.</summary>
        int Number { get; }
        /// <summary>The group it is in, or 0 for none.</summary>
        int GroupId { get; }
        /// <summary>The name the player gave it, or null.</summary>
        string Name { get; }
        /// <summary>Days between services for this vehicle alone; 0 follows the game's setting.</summary>
        int ServiceIntervalDays { get; }
        double ProfitThisYear { get; }
        double ProfitLastYear { get; }
        /// <summary>What it could be sold for now.</summary>
        double Value { get; }
    }

    /// <summary>A named set of vehicles of one kind.</summary>
    public partial class VehicleGroup
    {
        public int Id { get; }
        /// <summary>The id of the company whose group it is.</summary>
        public int Owner { get; }
        public VehicleKind Kind { get; }
        public string Name { get; internal set; }
        /// <summary>The group it is inside, or 0 at the top.</summary>
        public int ParentId { get; internal set; }
        /// <summary>Whether its trains drop wagons rather than grow when engines are replaced.</summary>
        public bool KeepLength { get; internal set; }
        /// <summary>Whether replacement rules from above it, its parents' and the company's, leave it alone.</summary>
        public bool Protected { get; internal set; }

        public VehicleGroup(int id, int owner, VehicleKind kind, string name)
        {
            Id = id;
            Owner = owner;
            Kind = kind;
            Name = name;
        }
    }

    public enum GroupFlag { KeepLength, Protected }

    /// <summary>"Replace this engine with that one", for one group or for every train.</summary>
    public class ReplaceRule
    {
        public int Owner { get; }
        public string From { get; }
        public string To { get; internal set; }
        /// <summary>The group it applies to, or 0 for all the company's trains.</summary>
        public int GroupId { get; }

        public ReplaceRule(int owner, string from, string to, int groupId)
        {
            Owner = owner;
            From = from;
            To = to;
            GroupId = groupId;
        }
    }

    /// <summary>What a company was paid for one load, or paid itself, and where.</summary>
    public readonly struct Payment
    {
        public readonly int Company;
        public readonly TileCoord Tile;
        public readonly double Sum;

        public Payment(int company, TileCoord tile, double sum)
        {
            Company = company;
            Tile = tile;
            Sum = sum;
        }
    }

    /// <summary>One load handed over, for subsidies, graphs and news.</summary>
    internal readonly struct Delivery
    {
        /// <summary>A cargo id, or <see cref="Passengers"/>.</summary>
        public const string Passengers = "passengers";

        public readonly string Cargo;
        public readonly TileCoord From;
        public readonly TileCoord To;
        public readonly int Amount;
        /// <summary>What was paid for it, before any subsidy.</summary>
        public readonly double Earned;

        public Delivery(string cargo, TileCoord from, TileCoord to, int amount, double earned)
        {
            Cargo = cargo;
            From = from;
            To = to;
            Amount = amount;
            Earned = earned;
        }
    }

    public abstract partial class RoadVehicle : IVehicle
    {
        public abstract VehicleKind Kind { get; }
        public int Number { get; internal set; }
        public int GroupId { get; internal set; }
        public double ProfitThisYear { get; internal set; }
        public double ProfitLastYear { get; internal set; }
        public int AgeDays => daysOwned;
        /// <summary>Everything it has been credited with for handing cargo on, for the sum shown on the map.</summary>
        public double HandedOnTotal { get; private set; }

        internal double HandedOn(double share)
        {
            HandedOnTotal += share;
            return share;
        }

        /// <summary>Feeder shares to add to its profit, less those paid out of it, taken straight after a step.</summary>
        internal double FeederCredit;

        /// <summary>Deliveries made during a step, taken by the simulation straight after.</summary>
        internal readonly List<Delivery> Delivered = new List<Delivery>();
        public string Name => upkeep.Name;
        public int ServiceIntervalDays => upkeep.Interval;
        internal Upkeep Wear => upkeep;
        /// <summary>Set by a visit to a depot for service, and taken by the simulation straight after.</summary>
        internal bool JustServiced;

        /// <summary>Makes it a new vehicle again, after autorenew has paid for it.</summary>
        internal void Renew(double price)
        {
            Value = price;
            daysOwned = 0;
            upkeep.Exchanged();
            Renewed();
        }

        protected virtual void Renewed() { }
    }

    public partial class Bus
    {
        public override VehicleKind Kind => VehicleKind.Bus;
        protected override void Renewed() => age = 0f;
    }

    public partial class Truck
    {
        public override VehicleKind Kind => VehicleKind.Truck;
        /// <summary>The cargo it changes to at its next depot visit, or null.</summary>
        public string RefitTo { get; internal set; }
        protected override void Renewed() => ageSeconds = 0f;

        internal void ApplyRefit()
        {
            if (RefitTo == null) return;
            CargoId = RefitTo;
            RefitTo = null;
            aboard.Clear();
            unloading = false;
        }
    }

    public partial class Train : IVehicle
    {
        public VehicleKind Kind => VehicleKind.Train;
        public string Name => Upkeep.Name;
        public int ServiceIntervalDays => Upkeep.Interval;
        public int Number { get; internal set; }
        public int GroupId { get; internal set; }
        public double ProfitThisYear { get; internal set; }
        public double ProfitLastYear { get; internal set; }
        public double Value
        {
            get
            {
                double value = ValueOf(LeadPrice, Age);
                foreach (var wagon in wagons) value += ValueOf(wagon.Price, wagon.Age);
                return value;
            }
        }
        /// <summary>A vehicle is worth 15% less for each year of age.</summary>
        internal double ValueOf(int price, float age) => price * DeterministicMath.Pow(0.85, (int)(age / yearSeconds));
        /// <summary>One game year in seconds, so that the value can be worked out without the settings.</summary>
        internal float yearSeconds = 730f;
    }
}
