using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Putting trains together in depots, as OpenTTD lets you: any mix of engines and wagons,
    /// changed whenever the train stands stopped in a depot. A vehicle is named by its place in
    /// its train, 0 being the leading engine. Carriages and wagons taken off are left loose in
    /// the depot.
    /// </summary>
    public partial class Simulation
    {
        private static readonly Wagon[] NoWagons = new Wagon[0];
        private readonly SortedDictionary<TileCoord, List<Wagon>> loose = new SortedDictionary<TileCoord, List<Wagon>>(TileOrder.ByRow);

        /// <summary>
        /// A train may be as long as the player likes. This only stops a command asking for
        /// millions of vehicles.
        /// </summary>
        public const int MaxVehicles = 10000;

        /// <summary>The carriages and wagons in a depot that belong to no train.</summary>
        public IReadOnlyList<Wagon> LooseWagons(TileCoord depot) => loose.TryGetValue(depot, out var list) ? list : (IReadOnlyList<Wagon>)NoWagons;

        /// <summary>Whether a train can be taken apart and added to.</summary>
        public bool CanRearrange(Train train) => train.State == TrainState.InDepot && !train.Started;

        private static int Pieces(Wagon vehicle) => vehicle.IsEngine && vehicle.Engine.dualHeaded ? 2 : 1;

        private CommandResult TooLong() => CommandResult.Fail($"A train has at most {MaxVehicles} engines, carriages and wagons.");

        private static CommandResult Running() => CommandResult.Fail("Trains are only changed while stopped in a depot.");

        private int BasePrice(Wagon vehicle) =>
            vehicle.IsEngine ? vehicle.Engine.price
            : vehicle.IsCarriage ? Settings.carriagePrice
            : Cargo.Content.Cargo(vehicle.CargoId)?.wagonCost ?? 0;

        private CommandResult MayBuy(TileCoord depot, EngineType engine, string cargo)
        {
            if (engine != null)
            {
                if (!CanBuy(engine)) return CommandResult.Fail("That engine is not available yet.");
                if (!RailTypes.Runs(engine.railType, Map.RailTypeAt(depot))) return CommandResult.Fail("That engine cannot run on this depot's rail.");
            }
            else if (!string.IsNullOrEmpty(cargo) && Cargo.Content.Cargo(cargo) == null) return CommandResult.Fail("There is no wagon for that cargo.");
            return CommandResult.Success;
        }

        private void NewTrain(TileCoord depot, List<Wagon> vehicles)
        {
            var train = new Train(vehicles[0].Engine, 0, depot)
            {
                Id = nextVehicleId++, Owner = acting.Id, Number = NextNumber(VehicleKind.Train), yearSeconds = YearSeconds,
            };
            train.Arrange(vehicles);
            trains.Add(train);
        }

        /// <summary>Pays for one new vehicle.</summary>
        private CommandResult BuyOne(TileCoord depot, Wagon vehicle)
        {
            var may = MayBuy(depot, vehicle.Engine, vehicle.CargoId);
            if (!may.Ok) return may;
            var allowed = MayChange(Map.OwnerAt(depot));
            if (!allowed.Ok) return allowed;
            vehicle.Price = Price(BasePrice(vehicle));
            return Pay(BasePrice(vehicle), FinanceCategory.Vehicles);
        }

        private CommandResult BuyOnto(Train train, Wagon vehicle)
        {
            if (!CanRearrange(train)) return Running();
            if (train.Units + Pieces(vehicle) > MaxVehicles) return TooLong();
            var result = BuyOne(train.Depot, vehicle);
            if (result.Ok) train.Add(vehicle);
            return result;
        }

        /// <summary>Buys a carriage (an empty cargo) or wagon onto the end of a train.</summary>
        public CommandResult BuyWagon(Train train, string cargo) => BuyOnto(train, new Wagon(cargo));

        /// <summary>Buys another engine onto the end of a train. Their power adds up.</summary>
        public CommandResult BuyExtraEngine(Train train, EngineType engine) =>
            engine == null ? CommandResult.Fail("That engine is not available yet.") : BuyOnto(train, new Wagon(engine, "", 0));

        /// <summary>Buys a carriage or wagon that joins no train yet.</summary>
        public CommandResult BuyLooseWagon(TileCoord depot, string cargo)
        {
            if (!IsDepot(depot)) return CommandResult.Fail("Wagons are bought in a depot.");
            var vehicle = new Wagon(cargo);
            var result = BuyOne(depot, vehicle);
            if (result.Ok) Leave(depot, new List<Wagon> { vehicle });
            return result;
        }

        private void Leave(TileCoord depot, List<Wagon> vehicles)
        {
            if (vehicles.Count == 0) return;
            if (!loose.TryGetValue(depot, out var list)) loose.Add(depot, list = new List<Wagon>());
            list.AddRange(vehicles);
        }

        private void Forget(TileCoord depot, List<Wagon> list)
        {
            if (list.Count == 0) loose.Remove(depot);
        }

        /// <summary>Moves one vehicle along its train. An engine must still lead afterwards.</summary>
        public CommandResult MoveVehicle(Train train, int from, int to)
        {
            if (!CanRearrange(train)) return Running();
            if (from < 0 || from >= train.Cars || to < 0 || to >= train.Cars) return CommandResult.Fail("There is no such place in the train.");
            var vehicles = train.Vehicles();
            var moved = vehicles[from];
            vehicles.RemoveAt(from);
            vehicles.Insert(to, moved);
            if (!vehicles[0].IsEngine) return CommandResult.Fail("A train is led by an engine.");
            train.Arrange(vehicles);
            return CommandResult.Success;
        }

        /// <summary>
        /// Takes a vehicle, or with <paramref name="chain"/> it and all behind it, out of a train's
        /// list of vehicles. Returns null if there is no such vehicle.
        /// </summary>
        private static List<Wagon> Take(List<Wagon> vehicles, int index, bool chain)
        {
            if (index < 0 || index >= vehicles.Count) return null;
            int count = chain ? vehicles.Count - index : 1;
            var taken = vehicles.GetRange(index, count);
            vehicles.RemoveRange(index, count);
            return taken;
        }

        /// <summary>Moves the first engine, if there is one, to the front.</summary>
        private static bool Lead(List<Wagon> vehicles)
        {
            int first = vehicles.FindIndex(v => v.IsEngine);
            if (first < 0) return false;
            var engine = vehicles[first];
            vehicles.RemoveAt(first);
            vehicles.Insert(0, engine);
            return true;
        }

        /// <summary>What stays of a train. With no engine left it is a train no more.</summary>
        private void Keep(Train train, List<Wagon> vehicles)
        {
            if (Lead(vehicles))
            {
                train.Arrange(vehicles);
                train.TrimRiders(Seats(train));
                return;
            }
            trains.Remove(train);
            Leave(train.Depot, vehicles);
        }

        /// <summary>
        /// Takes vehicles off a train. Those with an engine among them make a new train; carriages
        /// and wagons alone are left loose in the depot.
        /// </summary>
        public CommandResult DetachVehicles(Train train, int index, bool chain = false)
        {
            if (!CanRearrange(train)) return Running();
            var vehicles = train.Vehicles();
            var taken = Take(vehicles, index, chain);
            if (taken == null) return CommandResult.Fail("There is no such vehicle in the train.");
            if (vehicles.Count == 0 && Lead(taken) && index == 0) return CommandResult.Fail("That is the whole train.");
            var depot = train.Depot;
            Keep(train, vehicles);
            if (Lead(taken)) NewTrain(depot, taken);
            else Leave(depot, taken);
            return CommandResult.Success;
        }

        /// <summary>Sells a vehicle of a train, or with <paramref name="chain"/> it and all behind it.</summary>
        public CommandResult SellVehiclesOfTrain(Train train, int index, bool chain = false)
        {
            if (!CanRearrange(train)) return Running();
            var vehicles = train.Vehicles();
            var sold = Take(vehicles, index, chain);
            if (sold == null) return CommandResult.Fail("There is no such vehicle in the train.");
            foreach (var vehicle in sold) Company.Earn(train.ValueOf(vehicle.Price, vehicle.Age), FinanceCategory.Vehicles);
            if (vehicles.Count == 0) trains.Remove(train);
            else Keep(train, vehicles);
            return CommandResult.Success;
        }

        /// <summary>Puts a loose vehicle on the end of a train, or every one there is room for.</summary>
        public CommandResult AttachLoose(Train train, int index, bool all = false)
        {
            if (!CanRearrange(train)) return Running();
            if (!loose.TryGetValue(train.Depot, out var list) || (!all && (index < 0 || index >= list.Count)))
            {
                return CommandResult.Fail("There is no such vehicle in the depot.");
            }
            var allowed = MayChange(Map.OwnerAt(train.Depot));
            if (!allowed.Ok) return allowed;
            if (train.Units + Pieces(list[all ? 0 : index]) > MaxVehicles) return TooLong();
            if (all) index = 0;
            do
            {
                train.Add(list[index]);
                list.RemoveAt(index);
            }
            while (all && list.Count > 0 && train.Units + Pieces(list[index]) <= MaxVehicles);
            Forget(train.Depot, list);
            return CommandResult.Success;
        }

        /// <summary>Puts another train on the end of this one. The other's orders are dropped.</summary>
        public CommandResult JoinTrains(Train train, Train other)
        {
            if (train == other) return CommandResult.Fail("That is the same train.");
            if (!CanRearrange(train) || !CanRearrange(other)) return Running();
            if (!train.Depot.Equals(other.Depot)) return CommandResult.Fail("Both trains have to be in the same depot.");
            if (train.Units + other.Units > MaxVehicles) return TooLong();
            foreach (var vehicle in other.Vehicles()) train.Add(vehicle);
            trains.Remove(other);
            return CommandResult.Success;
        }

        /// <summary>
        /// Moves a vehicle, or with <paramref name="chain"/> it and all behind it, between two
        /// trains in one depot, or to and from the loose vehicles there (no train). It goes in at
        /// <paramref name="at"/>, or on the end if that is past it.
        /// </summary>
        public CommandResult TransferVehicles(TileCoord depot, Train from, int index, bool chain, Train to, int at)
        {
            if (!IsDepot(depot)) return CommandResult.Fail("There is no depot here.");
            var allowed = MayChange(Map.OwnerAt(depot));
            if (!allowed.Ok) return allowed;
            if (from == null && to == null) return CommandResult.Fail("Pick a train to put it on.");
            if ((from != null && !CanRearrange(from)) || (to != null && !CanRearrange(to))) return Running();
            if ((from != null && !from.Depot.Equals(depot)) || (to != null && !to.Depot.Equals(depot))) return CommandResult.Fail("Both trains have to be in the same depot.");
            if (to == null) return DetachVehicles(from, index, chain);
            if (from == to)
            {
                if (at == index) return CommandResult.Success;
                if (!chain) return MoveVehicle(from, index, Math.Min(at, from.Cars - 1));
                return CommandResult.Fail("A train cannot be put on itself.");
            }

            var source = from != null ? from.Vehicles() : new List<Wagon>(LooseWagons(depot));
            var target = to.Vehicles();
            var taken = Take(source, index, chain);
            if (taken == null) return CommandResult.Fail("There is no such vehicle in the depot.");
            int units = to.Units;
            foreach (var vehicle in taken) units += Pieces(vehicle);
            if (units > MaxVehicles) return TooLong();
            // In front of the leading engine only another engine can go.
            at = Math.Max(taken[0].IsEngine ? 0 : 1, Math.Min(at, target.Count));
            target.InsertRange(at, taken);

            if (from == null)
            {
                loose[depot].RemoveRange(index, taken.Count);
                Forget(depot, loose[depot]);
            }
            else if (source.Count == 0) trains.Remove(from);
            else Keep(from, source);
            to.Arrange(target);
            return CommandResult.Success;
        }

        /// <summary>Sells a loose vehicle, or all of them in a depot.</summary>
        public CommandResult SellLoose(TileCoord depot, int index, bool all = false)
        {
            if (!loose.TryGetValue(depot, out var list) || (!all && (index < 0 || index >= list.Count)))
            {
                return CommandResult.Fail("There is no such vehicle in the depot.");
            }
            var allowed = MayChange(Map.OwnerAt(depot));
            if (!allowed.Ok) return allowed;
            if (all) index = 0;
            do
            {
                Company.Earn(LooseValue(list[index]), FinanceCategory.Vehicles);
                list.RemoveAt(index);
            }
            while (all && list.Count > 0);
            Forget(depot, list);
            return CommandResult.Success;
        }

        /// <summary>What a loose vehicle would sell for.</summary>
        public double LooseValue(Wagon vehicle) => vehicle.Price * DeterministicMath.Pow(0.85, (int)(vehicle.Age / YearSeconds));
    }
}
