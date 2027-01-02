using System;
using System.Collections.Generic;
using System.Linq;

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
                foreach (var tram in trams) yield return tram;
                foreach (var ship in ships) yield return ship;
                foreach (var plane in aircraft) yield return plane;
            }
        }

        /// <summary>The most vehicles of this kind's sort a company may have.</summary>
        public int MostVehicles(VehicleKind kind)
        {
            switch (kind)
            {
                case VehicleKind.Train: return Settings.maxTrains;
                case VehicleKind.Ship: return Settings.maxShips;
                case VehicleKind.Aircraft: return Settings.maxAircraft;
                default: return Settings.maxRoadVehicles;
            }
        }

        /// <summary>Fails if the company acting has all the vehicles of this sort that it may.</summary>
        private CommandResult RoomFor(VehicleKind kind)
        {
            bool road = kind == VehicleKind.Bus || kind == VehicleKind.Truck || kind == VehicleKind.Tram;
            int count = 0;
            foreach (var vehicle in Vehicles)
            {
                if (vehicle.Owner != acting.Id) continue;
                bool same = road ? vehicle.Kind == VehicleKind.Bus || vehicle.Kind == VehicleKind.Truck || vehicle.Kind == VehicleKind.Tram : vehicle.Kind == kind;
                if (same) count++;
            }
            if (count < MostVehicles(kind)) return CommandResult.Success;
            string sort = road ? "road vehicles" : kind == VehicleKind.Train ? "trains" : kind == VehicleKind.Ship ? "ships" : "aircraft";
            return CommandResult.Fail($"A company may have {MostVehicles(kind)} {sort} at most.");
        }

        private int NextNumber(VehicleKind kind) => NextNumberFor(kind, acting.Id);

        private int NextNumberFor(VehicleKind kind, int company)
        {
            int highest = 0;
            foreach (var vehicle in Vehicles)
            {
                // One series for all road vehicles, as they share a list.
                if (SameFleet(vehicle.Kind, kind) && vehicle.Owner == company) highest = Math.Max(highest, vehicle.Number);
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

        /// <summary>
        /// Whether vehicles of these two kinds are listed and grouped together. As in OpenTTD,
        /// buses, lorries and trams are all road vehicles.
        /// </summary>
        public static bool SameFleet(VehicleKind a, VehicleKind b) => a == b || (IsRoadKind(a) && IsRoadKind(b));

        private static bool IsRoadKind(VehicleKind kind) => kind == VehicleKind.Bus || kind == VehicleKind.Truck || kind == VehicleKind.Tram;

        public CommandResult CreateGroup(VehicleKind kind, string name = null, int parent = 0)
        {
            var above = Group(parent);
            if (parent != 0 && (above == null || !SameFleet(above.Kind, kind) || above.Owner != acting.Id))
            {
                return CommandResult.Fail("That is not one of your groups for this kind of vehicle.");
            }
            int id = 1;
            foreach (var group in groups) id = Math.Max(id, group.Id + 1);
            groups.Add(new VehicleGroup(id, acting.Id, kind, string.IsNullOrWhiteSpace(name) ? $"Group {id}" : name.Trim())
            {
                ParentId = parent,
                // It starts out as the group around it does, or as the company does.
                KeepLength = above?.KeepLength ?? Company.ReplaceKeepLength,
                Protected = above?.Protected ?? false,
            });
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

        /// <summary>Removes a group and those inside it. Their vehicles stay, in no group.</summary>
        public CommandResult DeleteGroup(int id)
        {
            var group = Group(id);
            if (group == null) return CommandResult.Fail("There is no such group.");
            if (group.Owner != acting.Id) return NotYours(group.Owner);
            foreach (var inside in groups.FindAll(g => g.ParentId == id)) DeleteGroup(inside.Id);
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
            if (id != 0 && (Group(id) == null || !SameFleet(Group(id).Kind, vehicle.Kind) || Group(id).Owner != acting.Id))
            {
                return CommandResult.Fail("That is not one of your groups for this kind of vehicle.");
            }
            SetGroupId(vehicle, id);
            return CommandResult.Success;
        }

        private static void SetGroupId(IVehicle vehicle, int id)
        {
            if (vehicle is RoadVehicle road) road.GroupId = id;
            else if (vehicle is Craft craft) craft.GroupId = id;
            else ((Train)vehicle).GroupId = id;
        }

        /// <summary>
        /// Buys another vehicle like this one, in the same group, with a copy of its orders or,
        /// with <paramref name="share"/>, the very same orders. It comes out of the depot the other
        /// uses, or is left stopped in the one named by <paramref name="into"/>.
        /// </summary>
        public CommandResult CloneVehicle(IVehicle vehicle, bool share = false, TileCoord? into = null)
        {
            if (vehicle.Owner != acting.Id) return NotYours(vehicle.Owner);
            if (into.HasValue && !TakesKind(into.Value, vehicle.Kind)) return CommandResult.Fail("That kind of vehicle is not kept in this depot.");
            var source = ((IHasOrders)vehicle).Orders;
            IVehicle copy;
            if (vehicle is Craft craft)
            {
                var result = vehicle is Ship ? BuyShip(into ?? craft.Depot, craft.Type, craft.CargoId) : BuyAircraft(into ?? craft.Depot, craft.Type, craft.CargoId);
                if (!result.Ok) return result;
                copy = vehicle is Ship ? (Craft)ships[ships.Count - 1] : aircraft[aircraft.Count - 1];
                TakeOrders((IHasOrders)copy, source, share);
            }
            else if (vehicle is Train train)
            {
                var home = into ?? train.Depot;
                if (!IsDepot(home)) return CommandResult.Fail("The depot it came from is gone.");
                var result = BuyConsist(home, train.Vehicles());
                if (!result.Ok) return result;
                copy = trains[trains.Count - 1];
                TakeOrders((IHasOrders)copy, source, share);
            }
            else
            {
                TileCoord? first = null;
                foreach (var order in source.All)
                {
                    bool stop = order.Kind == OrderKind.Station
                        && (vehicle is Bus ? StopAt(order.Tile) != null : TruckStopAt(order.Tile) != null);
                    if (stop && first == null) first = order.Tile;
                }
                if (first == null && !into.HasValue) return CommandResult.Fail("It needs a stop in its orders.");
                var lead = into.HasValue ? WayInto(into.Value, vehicle.Kind)
                    : vehicle is Tram ? PathFromTramDepot(first.Value) : PathFromDepot(first.Value);
                if (lead == null) return into.HasValue ? CommandResult.Fail("That depot opens onto no road.") : CommandResult.Fail("No depot is connected to its first stop.");

                // A refitted truck is cloned as it is about to be.
                var type = vehicle is Truck source1 ? (source1.RefitTo == null ? source1.Type : SameShape(source1.RefitTo, source1.Type.shape))
                    : vehicle is Bus source2 && !(vehicle is Tram) ? source2.Type : null;
                if (type != null && !CanBuy(type)) return CommandResult.Fail($"The {type.name} is no longer sold.");
                var room = RoomFor(vehicle.Kind);
                if (!room.Ok) return room;
                int price = type?.price ?? Settings.tramVehicleCost;
                int now = Price(price);
                var result = Pay(price, FinanceCategory.Vehicles);
                if (!result.Ok) return result;
                RoadVehicle bought;
                if (vehicle is Truck truck) bought = new Truck(lead, truck.RefitTo ?? truck.CargoId, Cargo, now) { Type = type };
                else if (vehicle is Tram) bought = new Tram(lead, StopAt, now);
                else bought = new Bus(lead, StopAt, now) { Type = type };
                bought.Id = nextVehicleId++;
                bought.Owner = acting.Id;
                bought.Number = NextNumber(vehicle.Kind);
                TakeOrders(bought, source, share);
                if (into.HasValue) bought.StandInDepot(lead);
                else bought.StartFrom(lead);
                AddRoadVehicle(bought);
                copy = bought;
            }
            SetGroupId(copy, vehicle.GroupId);
            UpkeepOf(copy).Interval = vehicle.ServiceIntervalDays;
            UpkeepOf(copy).IntervalIsPercent = UpkeepOf(vehicle).IntervalIsPercent;
            return CommandResult.Success;
        }

        private static void TakeOrders(IHasOrders vehicle, OrderList orders, bool share)
        {
            if (share) vehicle.Orders.ShareWith(orders);
            else vehicle.Orders.CopyFrom(orders);
        }

        /// <summary>The cargo of each vehicle behind a train's leading engine.</summary>
        private static List<string> CarsOf(Train train)
        {
            var cars = new List<string>();
            foreach (var wagon in train.Wagons) cars.Add(wagon.CargoId);
            return cars;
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
            if (vehicle is Craft craft)
            {
                if (craft.State == CraftState.InDepot) return craft is Ship ship ? SellShip(ship) : SellAircraft((Aircraft)craft);
                var sent = SendToHome(craft);
                return sent.Ok ? CommandResult.Fail("It is on its way to a depot. Sell it once it is there.") : sent;
            }
            var road = (RoadVehicle)vehicle;
            if (road.GoingToDepot) return CommandResult.Fail("It is already on its way to be sold.");
            if (road.Parked)
            {
                road.SellParked();
                return CommandResult.Success;
            }
            var home = WayToDepot(road, out var fraction);
            if (home == null) return CommandResult.Fail("No road depot is connected to it.");
            road.GoHome(home, fraction);
            return CommandResult.Success;
        }

        /// <summary>
        /// Every cargo a truck could be refitted for, other than what it carries now: first those
        /// that its stops can handle.
        /// </summary>
        public List<string> RefitOptions(Truck truck)
        {
            var stops = new List<TruckStop>();
            foreach (var order in truck.Orders.All)
            {
                var stop = order.Kind == OrderKind.Station ? TruckStopAt(order.Tile) : null;
                if (stop != null) stops.Add(stop);
            }

            var options = new List<string>();
            foreach (var from in stops)
            {
                foreach (var to in stops)
                {
                    if (from == to) continue;
                    foreach (var cargo in CargoBetween(from, to))
                    {
                        if (cargo != (truck.RefitTo ?? truck.CargoId) && !options.Contains(cargo)) options.Add(cargo);
                    }
                }
            }
            foreach (var type in Cargo.Content.cargo)
            {
                if (type.id != (truck.RefitTo ?? truck.CargoId) && !options.Contains(type.id)) options.Add(type.id);
            }
            return options;
        }

        public int TruckRefitPrice => Price(Settings.truckRefitCost);

        /// <summary>
        /// Changes what a truck carries, at its next depot visit. It is sent there at once, and
        /// the change is paid for there.
        /// </summary>
        public CommandResult RefitTruck(Truck truck, string cargo)
        {
            if (truck.Owner != acting.Id) return NotYours(truck.Owner);
            if (truck.GoingToDepot) return CommandResult.Fail("It is on its way to be sold.");
            if (!RefitOptions(truck).Contains(cargo)) return CommandResult.Fail("A truck cannot carry that.");
            if (cargo != truck.CargoId && Company.Money < TruckRefitPrice) return CommandResult.Fail($"You need {TruckRefitPrice} money for that.");
            truck.RefitTo = cargo == truck.CargoId ? null : cargo;
            if (truck.RefitTo != null) SendForService(truck);
            return CommandResult.Success;
        }

        /// <summary>
        /// What a ship or aircraft in its depot could be fitted for, other than what it carries
        /// now: an empty name for passengers, else a cargo id.
        /// </summary>
        public List<string> RefitOptions(Craft craft)
        {
            var options = new List<string>();
            if (craft.CargoId != null && craft.Type.Carries(null)) options.Add("");
            foreach (var cargo in Cargo.Content.cargo)
            {
                if (cargo.id != craft.CargoId && craft.Type.Carries(cargo.id)) options.Add(cargo.id);
            }
            return options;
        }

        /// <summary>
        /// Fits a ship or aircraft in its depot or hangar for another cargo. It costs nothing, as
        /// without add-on vehicles in OpenTTD, and whatever was aboard is lost.
        /// </summary>
        public CommandResult RefitCraftInDepot(Craft craft, string cargo)
        {
            if (craft.Owner != acting.Id) return NotYours(craft.Owner);
            if (craft.State != CraftState.InDepot) return CommandResult.Fail("It is refitted in a depot or hangar.");
            if (cargo == null || !RefitOptions(craft).Contains(cargo)) return CommandResult.Fail("It cannot be fitted for that.");
            craft.Hold.Clear();
            craft.MailHold.Clear();
            craft.CargoId = cargo.Length == 0 ? null : cargo;
            return CommandResult.Success;
        }

        /// <summary>Has trains with one engine replaced by another when they next visit a depot.</summary>
        /// <summary>
        /// What it costs to turn a train's cars into these: an eighth of the new price of each
        /// car that changes.
        /// </summary>
        public int TrainRefitPrice(Train train, IReadOnlyList<string> wagons)
        {
            int price = 0;
            for (int i = 0; i < Math.Min(wagons.Count, train.Carriages); i++)
            {
                if (train.Wagons[i].IsEngine || (wagons[i] ?? "") == train.Wagons[i].CargoId) continue;
                price += string.IsNullOrEmpty(wagons[i]) ? Settings.carriagePrice : Cargo.Content.Cargo(wagons[i])?.wagonCost ?? 0;
            }
            return price / 8;
        }

        /// <summary>
        /// Changes what the carriages and wagons of a train in a depot carry, naming each from
        /// the engine backwards as when buying. Whatever a changed car had aboard is lost.
        /// </summary>
        public CommandResult RefitTrain(Train train, IReadOnlyList<string> wagons)
        {
            if (train.State != TrainState.InDepot) return CommandResult.Fail("A train is refitted in a depot.");
            if (wagons == null || wagons.Count != train.Carriages) return CommandResult.Fail("Refitting keeps the number of cars.");
            bool changes = false;
            for (int i = 0; i < wagons.Count; i++)
            {
                if (!string.IsNullOrEmpty(wagons[i]) && Cargo.Content.Cargo(wagons[i]) == null) return CommandResult.Fail("There is no wagon for that cargo.");
                if (train.Wagons[i].IsEngine && !string.IsNullOrEmpty(wagons[i])) return CommandResult.Fail("An engine carries nothing.");
                changes |= (wagons[i] ?? "") != train.Wagons[i].CargoId;
            }
            if (!changes) return CommandResult.Fail("It is fitted like that already.");
            var result = Pay(TrainRefitPrice(train, wagons), FinanceCategory.Vehicles);
            if (result.Ok)
            {
                train.Refit(wagons);
                train.TrimRiders(Seats(train));
            }
            return result;
        }

        public CommandResult SetReplacement(string from, string to, int groupId = 0)
        {
            var oldRoad = RoadType(from);
            if (oldRoad != null) return SetRoadReplacement(oldRoad, to, groupId);
            var oldShip = Array.Find(Settings.ships, t => t.name == from);
            if (oldShip != null) return SetCraftReplacement(oldShip, to, groupId, Settings.ships, VehicleKind.Ship);
            var oldPlane = Array.Find(Settings.planes, t => t.name == from);
            if (oldPlane != null) return SetCraftReplacement(oldPlane, to, groupId, Settings.planes, VehicleKind.Aircraft);
            if (Engine(from) == null || Engine(to) == null) return CommandResult.Fail("There is no such engine.");
            if (!CanBuy(Engine(to))) return CommandResult.Fail("That engine is not available yet.");
            if (!RailTypes.Runs(Engine(to).railType, Engine(from).railType))
            {
                return CommandResult.Fail("The new engine cannot run on the old one's track.");
            }
            if (groupId != 0 && (Group(groupId)?.Kind != VehicleKind.Train || Group(groupId).Owner != acting.Id))
            {
                return CommandResult.Fail("There is no such train group.");
            }
            ClearReplacement(from, groupId);
            if (from != to) replaceRules.Add(new ReplaceRule(acting.Id, from, to, groupId));
            return CommandResult.Success;
        }

        private CommandResult SetRoadReplacement(RoadVehicleType from, string to, int groupId)
        {
            var next = RoadType(to);
            if (next == null) return CommandResult.Fail("There is no such vehicle.");
            if ((next.cargo ?? "") != (from.cargo ?? "")) return CommandResult.Fail("The new one has to carry the same as the old.");
            if (next != from && !CanBuy(next)) return CommandResult.Fail($"The {next.name} is not on sale.");
            if (groupId != 0 && (Group(groupId) == null || !SameFleet(Group(groupId).Kind, VehicleKind.Bus) || Group(groupId).Owner != acting.Id))
            {
                return CommandResult.Fail("There is no such group.");
            }
            ClearReplacement(from.name, groupId);
            if (next != from) replaceRules.Add(new ReplaceRule(acting.Id, from.name, to, groupId));
            return CommandResult.Success;
        }

        /// <summary>What a bus or truck was bought as; null for a tram.</summary>
        private static RoadVehicleType TypeOf(RoadVehicle vehicle) =>
            vehicle is Truck truck ? truck.Type : vehicle is Bus bus && !(vehicle is Tram) ? bus.Type : null;

        /// <summary>What a rule wants this bus or truck to be, if it can be bought.</summary>
        private RoadVehicleType Replacement(RoadVehicle vehicle)
        {
            var type = TypeOf(vehicle);
            if (type == null) return null;
            var rule = RuleFor(vehicle.Owner, type.name, vehicle.GroupId);
            var next = rule == null ? null : RoadType(rule.To);
            return next != null && CanBuy(next) ? next : null;
        }

        private CommandResult SetCraftReplacement(CraftType from, string to, int groupId, CraftType[] types, VehicleKind kind)
        {
            var next = Array.Find(types, t => t.name == to);
            if (next == null) return CommandResult.Fail("There is no such type.");
            if (!CanBuy(next)) return CommandResult.Fail($"The {next.name.ToLowerInvariant()} is not available yet.");
            if (from.helicopter && !next.helicopter) return CommandResult.Fail("A helicopter can only be replaced by a helicopter.");
            if (groupId != 0 && (Group(groupId)?.Kind != kind || Group(groupId).Owner != acting.Id))
            {
                return CommandResult.Fail("There is no such group.");
            }
            ClearReplacement(from.name, groupId);
            if (next != from) replaceRules.Add(new ReplaceRule(acting.Id, from.name, to, groupId));
            return CommandResult.Success;
        }

        /// <summary>The type a rule wants this ship or aircraft to be, if it can carry what that one does.</summary>
        private CraftType Replacement(Craft craft)
        {
            var rule = RuleFor(craft.Owner, craft.Type.name, craft.GroupId);
            var type = rule == null ? null : Array.Find(craft is Ship ? Settings.ships : Settings.planes, t => t.name == rule.To);
            return type != null && CanBuy(type) && type.Carries(craft.CargoId) ? type : null;
        }

        private bool WantsReplacing(Craft craft) => Replacement(craft) != null || (CanBuy(craft.Type) && NearEndOfLife(companies[craft.Owner],
            craft.AgeDays / 365f, craft is Ship ? Settings.shipLifeYears : Settings.aircraftLifeYears));

        /// <summary>Called with a ship or aircraft that has just reached a depot or hangar.</summary>
        private void CraftInDepot(Craft craft)
        {
            craft.Upkeep.Repair();
            craft.Upkeep.Service(Settings);
            if (!WantsReplacing(craft)) return;
            var type = Replacement(craft) ?? craft.Type;
            if (!CanBuy(type)) return;
            int price = Price(type.price);
            if (!CanAffordRenewal(price - craft.Value))
            {
                Post(NewsKind.Advice, $"{craft.Kind} {craft.Number} could not be replaced: not enough money.", craft.Depot, acting.Id);
                return;
            }
            Company.Earn(craft.Value, FinanceCategory.Vehicles);
            Company.Spend(price, FinanceCategory.Vehicles);
            craft.Type = type;
            craft.Upkeep.Exchanged();
            craft.Price = price;
            craft.Value = price;
            craft.DaysOwned = 0;
            craft.Age = 0f;
            // What a smaller one has no room for is lost.
            CargoPacket.Move(craft.Hold, null, craft.Load - craft.Capacity);
            CargoPacket.Move(craft.MailHold, null, craft.MailLoad - craft.MailCapacity);
        }

        private CommandResult SendToHome(Craft craft) =>
            craft is Ship ship ? SendShipToDepot(ship) : SendAircraftToHangar((Aircraft)craft);

        /// <summary>Books what a ship or aircraft has just earned.</summary>
        private void CraftEarns(Craft craft, double earned)
        {
            // Subsidies can add to what the deliveries earned.
            foreach (var delivery in craft.Delivered) earned += Deliver(delivery) - delivery.Earned;
            craft.Delivered.Clear();
            earned *= Economy.PaymentFactor;
            Company.EarnFares(craft.Kind, earned);
            craft.ProfitThisYear += earned + craft.FeederCredit * Economy.PaymentFactor;
            craft.FeederCredit = 0;
        }

        public CommandResult ClearReplacement(string from, int groupId = 0)
        {
            replaceRules.RemoveAll(r => r.Owner == acting.Id && r.From == from && r.GroupId == groupId);
            return CommandResult.Success;
        }

        private EngineType Engine(string name) => Array.Find(Settings.engines, e => e.name == name);

        /// <summary>The engine a rule wants in place of one in this train; a group's rule wins over the general one.</summary>
        private EngineType Replacement(Train train, EngineType from)
        {
            var rule = RuleFor(train.Owner, from.name, train.GroupId);
            var engine = rule == null ? null : Engine(rule.To);
            return engine != null && CanBuy(engine) ? engine : null;
        }

        private bool NearEndOfLife(Company owner, float ageYears, int lifeYears) =>
            owner.Autorenew && ageYears >= lifeYears - owner.RenewMonthsBefore / 12f;

        private float YearSeconds => Settings.daySeconds * 365f;

        private bool WantsReplacing(Train train)
        {
            // One with a withdrawn engine and nothing to put in its place cannot be renewed.
            bool renewable = true;
            foreach (var engine in train.Engines)
            {
                if (Replacement(train, engine) != null) return true;
                renewable &= CanBuy(engine);
            }
            return renewable && NearEndOfLife(companies[train.Owner], train.Age / YearSeconds, Settings.trainLifeYears);
        }

        /// <summary>Whether the company can pay and still keep the money autorenew must leave.</summary>
        private bool CanAffordRenewal(double cost) => cost <= 0 || Company.Money >= cost + Company.RenewMoney;

        /// <summary>
        /// A train's vehicles as they would be bought anew, with engines replaced as the rules say.
        /// Where it is to keep its length, wagons that no longer fit are left out and listed in
        /// <paramref name="removed"/>, and the result is null if even that is not enough.
        /// </summary>
        private List<Wagon> Renewed(Train train, out List<Wagon> removed)
        {
            removed = new List<Wagon>();
            var vehicles = new List<Wagon>();
            foreach (var old in train.Vehicles())
            {
                var engine = old.IsEngine ? Replacement(train, old.Engine) ?? old.Engine : null;
                var renewed = new Wagon(engine, old.CargoId, 0);
                renewed.Price = Price(BasePrice(renewed));
                renewed.Flipped = old.Flipped;
                // Cargo stays aboard.
                renewed.Aboard.AddRange(old.Aboard);
                vehicles.Add(renewed);
            }
            if (!KeepsLength(train)) return vehicles;

            // As in OpenTTD, a train may fill out the last tile it was on, and wagons go from the front.
            int allowed = (int)Math.Ceiling(train.Length - 0.001f);
            float Length() => vehicles.Sum(v => Pieces(v)) * Train.CarLength;
            for (int i = 1; i < vehicles.Count && Length() > allowed;)
            {
                if (vehicles[i].IsEngine) i++;
                else
                {
                    removed.Add(vehicles[i]);
                    vehicles.RemoveAt(i);
                }
            }
            return Length() > allowed ? null : vehicles;
        }

        /// <summary>Cargo from wagons that were left out goes where there is room for it; the rest is lost.</summary>
        private void MoveCargo(List<Wagon> from, List<Wagon> to, RailType rail)
        {
            foreach (var old in from)
            {
                foreach (var wagon in to)
                {
                    if (wagon.IsEngine || wagon.IsCarriage || wagon.CargoId != old.CargoId) continue;
                    float room = WagonCapacity(wagon, rail) - CargoPacket.Total(wagon.Aboard);
                    if (room > 0f) CargoPacket.Move(old.Aboard, wagon.Aboard, room);
                }
            }
        }

        private static int PriceOfAll(List<Wagon> vehicles)
        {
            int price = 0;
            foreach (var vehicle in vehicles) price += vehicle.Price;
            return price;
        }

        /// <summary>Called with a train in a depot.</summary>
        private void ReplaceInDepot(Train train)
        {
            if (!WantsReplacing(train)) return;
            var vehicles = Renewed(train, out var removed);
            if (vehicles == null)
            {
                Post(NewsKind.Advice, $"Train {train.Number} could not be replaced: the new engines alone are longer than the train.", train.Depot, acting.Id);
                return;
            }
            var rail = Map.RailTypeAt(train.Depot);
            if (vehicles.Exists(v => v.IsEngine && !RailTypes.Runs(v.Engine.railType, rail))) return;
            int price = PriceOfAll(vehicles);
            double resale = train.Value;
            if (!CanAffordRenewal(price - resale))
            {
                Post(NewsKind.Advice, $"Train {train.Number} could not be replaced: not enough money.", train.Depot, acting.Id);
                return;
            }
            Company.Earn(resale, FinanceCategory.Vehicles);
            Company.Spend(price, FinanceCategory.Vehicles);
            train.Arrange(vehicles);
            MoveCargo(removed, vehicles, train.RailType);
            train.TrimRiders(Seats(train));
            train.Upkeep.Exchanged();
        }

        private void RefitInDepot(Truck truck)
        {
            // The money may have gone while it was on its way.
            if (!Pay(Settings.truckRefitCost, FinanceCategory.Vehicles).Ok)
            {
                truck.RefitTo = null;
                truck.GetSegment(out var tile, out _, out _);
                Post(NewsKind.Advice, $"Truck {truck.Number} could not be refitted: not enough money.", tile, acting.Id);
                return;
            }
            truck.ApplyRefit();
            truck.Type = SameShape(truck.CargoId, truck.Type.shape);
        }

        private int PriceOf(RoadVehicle vehicle) => TypeOf(vehicle)?.price ?? Settings.tramVehicleCost;

        /// <summary>A road vehicle has just been serviced: change its cargo, and replace or renew it if due.</summary>
        private void OnServiced(RoadVehicle vehicle)
        {
            vehicle.JustServiced = false;
            if (vehicle is Truck refitted && refitted.RefitTo != null)
            {
                RefitInDepot(refitted);
            }
            var replacement = Replacement(vehicle);
            if (replacement == null && !NearEndOfLife(companies[vehicle.Owner], vehicle.AgeDays / 365f, Settings.roadVehicleLifeYears)) return;
            var type = replacement ?? TypeOf(vehicle);
            // One that is no longer sold cannot be renewed.
            if (type != null && !CanBuy(type)) return;
            int price = Price(type?.price ?? PriceOf(vehicle));
            if (!CanAffordRenewal(price - vehicle.Value)) return;
            Company.Earn(vehicle.Value, FinanceCategory.Vehicles);
            Company.Spend(price, FinanceCategory.Vehicles);
            if (vehicle is Truck truck) truck.Type = type;
            else if (type != null) ((Bus)vehicle).Type = type;
            vehicle.Renew(price);
        }

        /// <summary>Calls trains that are due a new engine into a depot; they carry on afterwards.</summary>
        private void CallInForReplacement()
        {
            foreach (var train in trains)
            {
                acting = companies[train.Owner];
                if (!train.Started || train.State == TrainState.InDepot || train.HeadingToDepot.HasValue || !WantsReplacing(train)) continue;
                var vehicles = Renewed(train, out _);
                if (vehicles == null || !CanAffordRenewal(PriceOfAll(vehicles) - train.Value)) continue;
                if (SendToDepot(train).Ok) train.Servicing = true;
            }
            var road = new List<RoadVehicle>(buses);
            road.AddRange(trucks);
            foreach (var one in road)
            {
                acting = companies[one.Owner];
                var type = Replacement(one);
                if (type == null || !one.CanBeCalledIn || !CanAffordRenewal(Price(type.price) - one.Value)) continue;
                SendForService(one);
            }
            var craft = new List<Craft>(ships);
            craft.AddRange(aircraft);
            foreach (var one in craft)
            {
                acting = companies[one.Owner];
                if (!one.Started || one.State == CraftState.InDepot || one.HeadingToDepot.HasValue || !WantsReplacing(one)) continue;
                var type = Replacement(one) ?? one.Type;
                if (!CanAffordRenewal(Price(type.price) - one.Value)) continue;
                if (SendToHome(one).Ok) one.Servicing = true;
            }
            acting = companies[0];
        }

        private void StartFleetYear()
        {
            WarnOfLosses();
            foreach (var bus in buses) (bus.ProfitLastYear, bus.ProfitThisYear) = (bus.ProfitThisYear, 0);
            foreach (var tram in trams) (tram.ProfitLastYear, tram.ProfitThisYear) = (tram.ProfitThisYear, 0);
            foreach (var truck in trucks) (truck.ProfitLastYear, truck.ProfitThisYear) = (truck.ProfitThisYear, 0);
            foreach (var train in trains) (train.ProfitLastYear, train.ProfitThisYear) = (train.ProfitThisYear, 0);
            foreach (var ship in ships) (ship.ProfitLastYear, ship.ProfitThisYear) = (ship.ProfitThisYear, 0);
            foreach (var plane in aircraft) (plane.ProfitLastYear, plane.ProfitThisYear) = (plane.ProfitThisYear, 0);
        }
    }
}
