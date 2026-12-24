using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Vehicle numbers and groups, cloning, refitting, autoreplace and autorenew.</summary>
    public partial class Simulation
    {
        private readonly List<VehicleGroup> groups = new List<VehicleGroup>();
        private readonly List<ReplaceRule> replaceRules = new List<ReplaceRule>();

        public IReadOnlyList<VehicleGroup> Groups => groups;
        public IReadOnlyList<ReplaceRule> ReplaceRules => replaceRules;

        public IEnumerable<IVehicle> Vehicles
        {
            get
            {
                foreach (var bus in buses) yield return bus;
                foreach (var truck in trucks) yield return truck;
                foreach (var train in trains) yield return train;
            }
        }

        private int NextNumber(VehicleKind kind)
        {
            int highest = 0;
            foreach (var vehicle in Vehicles)
            {
                if (vehicle.Kind == kind && vehicle.Owner == acting.Id) highest = Math.Max(highest, vehicle.Number);
            }
            return highest + 1;
        }

        public VehicleGroup Group(int id) => groups.Find(g => g.Id == id);

        internal IVehicle VehicleNumbered(VehicleKind kind, int number)
        {
            foreach (var vehicle in Vehicles)
            {
                if (vehicle.Kind == kind && vehicle.Number == number && vehicle.Owner == acting.Id) return vehicle;
            }
            return null;
        }

        public CommandResult CreateGroup(VehicleKind kind, string name = null)
        {
            int id = 1;
            foreach (var group in groups) id = Math.Max(id, group.Id + 1);
            groups.Add(new VehicleGroup(id, acting.Id, kind, string.IsNullOrWhiteSpace(name) ? $"Group {id}" : name.Trim()));
            return CommandResult.Success;
        }

        public CommandResult RenameGroup(int id, string name)
        {
            var group = Group(id);
            if (group == null) return CommandResult.Fail("There is no such group.");
            if (group.Owner != acting.Id) return NotYours(group.Owner);
            if (string.IsNullOrWhiteSpace(name)) return CommandResult.Fail("A group needs a name.");
            group.Name = name.Trim();
            return CommandResult.Success;
        }

        /// <summary>Removes a group. Its vehicles stay, in no group.</summary>
        public CommandResult DeleteGroup(int id)
        {
            var group = Group(id);
            if (group == null) return CommandResult.Fail("There is no such group.");
            if (group.Owner != acting.Id) return NotYours(group.Owner);
            foreach (var vehicle in Vehicles)
            {
                if (vehicle.GroupId == id && vehicle.Owner == group.Owner) SetGroupId(vehicle, 0);
            }
            replaceRules.RemoveAll(r => r.GroupId == id);
            groups.Remove(group);
            return CommandResult.Success;
        }

        /// <summary>Puts a vehicle in a group, or with 0 takes it out of any.</summary>
        public CommandResult SetGroup(IVehicle vehicle, int id)
        {
            if (vehicle.Owner != acting.Id) return NotYours(vehicle.Owner);
            if (id != 0 && (Group(id)?.Kind != vehicle.Kind || Group(id).Owner != acting.Id))
            {
                return CommandResult.Fail("That is not one of your groups for this kind of vehicle.");
            }
            SetGroupId(vehicle, id);
            return CommandResult.Success;
        }

        private static void SetGroupId(IVehicle vehicle, int id)
        {
            if (vehicle is RoadVehicle road) road.GroupId = id;
            else ((Train)vehicle).GroupId = id;
        }

        /// <summary>Buys another vehicle like this one, with the same route or orders, in the same group.</summary>
        public CommandResult CloneVehicle(IVehicle vehicle)
        {
            if (vehicle.Owner != acting.Id) return NotYours(vehicle.Owner);
            CommandResult result;
            IVehicle copy = null;
            if (vehicle is Bus bus)
            {
                result = BuyBus(bus.From, bus.To);
                if (result.Ok) copy = buses[buses.Count - 1];
            }
            else if (vehicle is Truck truck)
            {
                result = BuyTruck(truck.From, truck.To, truck.FullLoad);
                if (result.Ok)
                {
                    var bought = trucks[trucks.Count - 1];
                    bought.RefitTo = truck.RefitTo ?? truck.CargoId;
                    bought.ApplyRefit();
                    copy = bought;
                }
            }
            else
            {
                var train = (Train)vehicle;
                if (!IsDepot(train.Depot)) return CommandResult.Fail("The depot it came from is gone.");
                result = BuyTrain(train.Depot, train.Engine, train.Carriages);
                if (result.Ok)
                {
                    var bought = trains[trains.Count - 1];
                    foreach (var order in train.Orders.All)
                    {
                        bought.Orders.Add(new Order(order.Tile, order.IsDepot) { FullLoad = order.FullLoad });
                    }
                    copy = bought;
                }
            }
            if (copy != null) SetGroupId(copy, vehicle.GroupId);
            return result;
        }

        /// <summary>Sells a vehicle. One that is out on the road or rails goes to a depot first.</summary>
        public CommandResult SellVehicle(IVehicle vehicle)
        {
            if (vehicle.Owner != acting.Id) return NotYours(vehicle.Owner);
            if (vehicle is Train train)
            {
                if (train.State == TrainState.InDepot) return SellTrain(train);
                var sent = SendToDepot(train);
                return sent.Ok ? CommandResult.Fail("It is on its way to a depot. Sell it once it is there.") : sent;
            }
            var road = (RoadVehicle)vehicle;
            if (road.GoingToDepot) return CommandResult.Fail("It is already on its way to be sold.");
            var home = WayToDepot(road, out var fraction);
            if (home == null) return CommandResult.Fail("No road depot is connected to it.");
            road.GoHome(home, fraction);
            return CommandResult.Success;
        }

        /// <summary>The cargoes a truck could carry between its two stops, other than what it carries now.</summary>
        public List<string> RefitOptions(Truck truck)
        {
            var options = new List<string>();
            foreach (var industry in Cargo.Near(truck.From.Tile, Settings.stopCatchmentTiles))
            {
                var cargo = industry.Type.produces;
                if (string.IsNullOrEmpty(cargo) || cargo == (truck.RefitTo ?? truck.CargoId) || options.Contains(cargo)) continue;
                if (Cargo.Accepts(truck.To.Tile, truck.To.Cargo.Reach, cargo)) options.Add(cargo);
            }
            return options;
        }

        /// <summary>Changes what a truck carries, at its next depot visit. It is sent there at once.</summary>
        public CommandResult RefitTruck(Truck truck, string cargo)
        {
            if (truck.Owner != acting.Id) return NotYours(truck.Owner);
            if (truck.GoingToDepot) return CommandResult.Fail("It is on its way to be sold.");
            if (!RefitOptions(truck).Contains(cargo)) return CommandResult.Fail("Its stops cannot handle that cargo.");
            truck.RefitTo = cargo == truck.CargoId ? null : cargo;
            if (truck.RefitTo != null) SendForService(truck);
            return CommandResult.Success;
        }

        /// <summary>Has trains with one engine replaced by another when they next visit a depot.</summary>
        public CommandResult SetReplacement(string from, string to, int groupId = 0)
        {
            if (Engine(from) == null || Engine(to) == null) return CommandResult.Fail("There is no such engine.");
            if (!CanBuy(Engine(to))) return CommandResult.Fail("That engine is not available yet.");
            if (groupId != 0 && (Group(groupId)?.Kind != VehicleKind.Train || Group(groupId).Owner != acting.Id))
            {
                return CommandResult.Fail("There is no such train group.");
            }
            ClearReplacement(from, groupId);
            if (from != to) replaceRules.Add(new ReplaceRule(acting.Id, from, to, groupId));
            return CommandResult.Success;
        }

        public CommandResult ClearReplacement(string from, int groupId = 0)
        {
            replaceRules.RemoveAll(r => r.Owner == acting.Id && r.From == from && r.GroupId == groupId);
            return CommandResult.Success;
        }

        private EngineType Engine(string name) => Array.Find(Settings.engines, e => e.name == name);

        /// <summary>The engine a rule wants this train to have; a group's rule wins over the general one.</summary>
        private EngineType Replacement(Train train)
        {
            ReplaceRule For(int group) => replaceRules.Find(r => r.Owner == train.Owner && r.From == train.Engine.name && r.GroupId == group);
            var rule = For(train.GroupId) ?? For(0);
            var engine = rule == null ? null : Engine(rule.To);
            return engine != null && CanBuy(engine) ? engine : null;
        }

        private bool NearEndOfLife(Company owner, float ageYears, int lifeYears) =>
            owner.Autorenew && ageYears >= lifeYears - Settings.autorenewMonthsBefore / 12f;

        private float YearSeconds => Settings.daySeconds * 365f;

        private bool WantsReplacing(Train train) =>
            Replacement(train) != null || NearEndOfLife(companies[train.Owner], train.Age / YearSeconds, Settings.trainLifeYears);

        /// <summary>Whether the company can pay and still keep the money autorenew must leave.</summary>
        private bool CanAffordRenewal(double cost) => cost <= 0 || Company.Money >= cost + Settings.autorenewMoney;

        /// <summary>Called with a train in a depot.</summary>
        private void ReplaceInDepot(Train train)
        {
            if (!WantsReplacing(train)) return;
            var engine = Replacement(train) ?? train.Engine;
            int price = TrainPrice(engine, train.Carriages);
            double resale = train.Value;
            if (!CanAffordRenewal(price - resale))
            {
                Post(NewsKind.Advice, $"Train {train.Number} could not be replaced: not enough money.", train.Depot, acting.Id);
                return;
            }
            Company.Earn(resale, FinanceCategory.Vehicles);
            Company.Spend(price, FinanceCategory.Vehicles);
            train.Engine = engine;
            train.Price = price;
            train.Age = 0f;
        }

        /// <summary>A road vehicle has just been serviced: change its cargo and renew it if due.</summary>
        private void OnServiced(RoadVehicle vehicle)
        {
            vehicle.JustServiced = false;
            (vehicle as Truck)?.ApplyRefit();
            if (!NearEndOfLife(companies[vehicle.Owner], vehicle.AgeDays / 365f, Settings.roadVehicleLifeYears)) return;
            int price = vehicle is Truck ? Settings.truckCost : Settings.busCost;
            if (!CanAffordRenewal(price - vehicle.Value)) return;
            Company.Earn(vehicle.Value, FinanceCategory.Vehicles);
            Company.Spend(price, FinanceCategory.Vehicles);
            vehicle.Renew(price);
        }

        /// <summary>Calls trains that are due a new engine into a depot; they carry on afterwards.</summary>
        private void CallInForReplacement()
        {
            foreach (var train in trains)
            {
                acting = companies[train.Owner];
                if (!train.Started || train.State == TrainState.InDepot || train.HeadingToDepot.HasValue || !WantsReplacing(train)) continue;
                var engine = Replacement(train) ?? train.Engine;
                if (!CanAffordRenewal(TrainPrice(engine, train.Carriages) - train.Value)) continue;
                if (SendToDepot(train).Ok) train.ServiceVisit = true;
            }
            acting = companies[0];
        }

        private void StartFleetYear()
        {
            foreach (var bus in buses) (bus.ProfitLastYear, bus.ProfitThisYear) = (bus.ProfitThisYear, 0);
            foreach (var truck in trucks) (truck.ProfitLastYear, truck.ProfitThisYear) = (truck.ProfitThisYear, 0);
            foreach (var train in trains) (train.ProfitLastYear, train.ProfitThisYear) = (train.ProfitThisYear, 0);
        }
    }
}
