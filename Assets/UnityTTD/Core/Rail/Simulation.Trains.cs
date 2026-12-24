using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Depots, signals and trains. Trains use OpenTTD's path signalling: before moving, a train
    /// reserves its way up to the next signal, station or depot. Without signals that is the
    /// whole line to the next station, so other trains wait until it is free.
    /// </summary>
    public partial class Simulation
    {
        private readonly List<Train> trains = new List<Train>();
        private readonly Dictionary<TileCoord, Side> depots = new Dictionary<TileCoord, Side>();
        private readonly Dictionary<TileCoord, Signal> signals = new Dictionary<TileCoord, Signal>();

        public IReadOnlyList<Train> Trains => trains;
        /// <summary>Each rail depot and the side its door faces.</summary>
        public IReadOnlyDictionary<TileCoord, Side> Depots => depots;
        public IReadOnlyDictionary<TileCoord, Signal> Signals => signals;

        public bool IsDepot(TileCoord tile) => depots.ContainsKey(tile);

        /// <summary>Whether road traffic must wait before driving onto this level crossing.</summary>
        public bool CrossingClosed(TileCoord tile) =>
            Map[tile] == TileType.Road && Map.TrackAt(tile) != TrackPieces.None
            && trains.Exists(t => t.State != TrainState.InDepot && t.IsNear(tile, Settings.crossingClosesTilesAhead));

        /// <summary>Builds a depot, turning its door towards track beside it.</summary>
        public CommandResult BuildDepot(TileCoord tile)
        {
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (type != TileType.Grass && type != TileType.Trees) return CommandResult.Fail("A depot needs open ground.");
            if (Map.UnderBridge(tile)) return CommandResult.Fail("A bridge is in the way.");
            if (!Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);

            var door = Side.South;
            bool found = false;
            foreach (var side in Track.Sides)
            {
                if (!found && LeadsInto(tile, side))
                {
                    door = side;
                    found = true;
                }
            }
            foreach (var side in Track.Sides)
            {
                var next = Track.Next(tile, side);
                if (!found && Map.Contains(next) && Map[next] == TileType.Rail)
                {
                    door = side;
                    found = true;
                }
            }

            var result = Pay(Settings.depotCost + (type == TileType.Trees ? Settings.clearTreesCost : Settings.clearGrassCost));
            if (!result.Ok) return result;
            if (type == TileType.Trees) TreesCleared(tile);
            Map[tile] = TileType.RailDepot;
            Map.SetOwner(tile, acting.Id);
            depots[tile] = door;
            return result;
        }

        private CommandResult RemoveDepot(TileCoord tile)
        {
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            if (trains.Exists(t => t.State == TrainState.InDepot ? t.Depot.Equals(tile) : t.Uses(tile)))
            {
                return CommandResult.Fail("A train is in the depot.");
            }
            var result = Pay(Settings.removeDepotCost);
            if (!result.Ok) return result;
            depots.Remove(tile);
            Map.SetOwner(tile, Nobody);
            Map[tile] = TileType.Grass;
            return result;
        }

        /// <summary>
        /// Puts a path signal on plain track, or changes the one there: one-way in either
        /// direction, then two-way in either direction.
        /// </summary>
        public CommandResult BuildSignal(TileCoord tile)
        {
            if (!Map.Contains(tile) || Map[tile] != TileType.Rail || RailStationAt(tile) != null || Map.SpanAt(tile) != null
                || Track.Count(Map.TrackAt(tile)) != 1 || OnCurve(tile))
            {
                return CommandResult.Fail("A signal goes on a plain piece of track.");
            }
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            if (trains.Exists(t => t.Uses(tile))) return CommandResult.Fail("A train uses that track.");

            Track.Ends(Map.TrackAt(tile), out var a, out var b);
            if (!signals.TryGetValue(tile, out var old))
            {
                var result = Pay(Settings.signalCost);
                if (result.Ok) signals[tile] = new Signal(a, true);
                return result;
            }
            signals[tile] = old.Facing == a ? new Signal(b, old.OneWay) : new Signal(a, !old.OneWay);
            return CommandResult.Success;
        }

        private CommandResult RemoveSignal(TileCoord tile)
        {
            var result = Pay(Settings.removeSignalCost);
            if (result.Ok) signals.Remove(tile);
            return result;
        }

        public bool CanBuy(EngineType engine) => engine.year <= Calendar.Date.Year;

        public int TrainPrice(EngineType engine, int carriages) => engine.price + carriages * Settings.carriagePrice;

        /// <summary>The price with each vehicle named by its cargo, an empty name meaning a passenger carriage.</summary>
        public int TrainPrice(EngineType engine, IReadOnlyList<string> wagons)
        {
            int price = engine.price;
            foreach (var id in wagons) price += string.IsNullOrEmpty(id) ? Settings.carriagePrice : Cargo.Content.Cargo(id)?.wagonCost ?? 0;
            return price;
        }

        public int WagonCapacity(Wagon wagon) =>
            wagon.IsCarriage ? Settings.carriageCapacity : Cargo.Content.Cargo(wagon.CargoId).wagonCapacity;

        /// <summary>Buys a passenger train. It stays in the depot until it has orders and is started.</summary>
        public CommandResult BuyTrain(TileCoord depot, EngineType engine, int carriages)
        {
            var wagons = new List<string>();
            for (int i = 0; i < Math.Min(carriages, Settings.maxCarriages + 1); i++) wagons.Add("");
            return BuyTrain(depot, engine, wagons);
        }

        /// <summary>Buys a train with these carriages and wagons, named by their cargo.</summary>
        public CommandResult BuyTrain(TileCoord depot, EngineType engine, IReadOnlyList<string> wagons)
        {
            if (!IsDepot(depot)) return CommandResult.Fail("Trains are bought in a depot.");
            if (engine == null || !CanBuy(engine)) return CommandResult.Fail("That engine is not available yet.");
            if (wagons == null || wagons.Count < 1 || wagons.Count > Settings.maxCarriages) return CommandResult.Fail($"A train has 1 to {Settings.maxCarriages} carriages.");
            foreach (var id in wagons)
            {
                if (!string.IsNullOrEmpty(id) && Cargo.Content.Cargo(id) == null) return CommandResult.Fail("There is no wagon for that cargo.");
            }
            var allowed = MayChange(Map.OwnerAt(depot));
            if (!allowed.Ok) return allowed;
            int price = TrainPrice(engine, wagons);
            var result = Pay(price, FinanceCategory.Vehicles);
            if (result.Ok) trains.Add(new Train(engine, wagons, price, depot) { Id = nextTrainId++, Owner = acting.Id });
            return result;
        }

        /// <summary>Sells a train that is in a depot. It is worth 15% less for each year of age.</summary>
        public CommandResult SellTrain(Train train)
        {
            if (train.State != TrainState.InDepot) return CommandResult.Fail("A train has to be in a depot to be sold.");
            trains.Remove(train);
            Company.Earn(train.Price * Math.Pow(0.85, train.AgeYears(Settings)), FinanceCategory.Vehicles);
            return CommandResult.Success;
        }

        /// <summary>Adds a call at a station or depot to the end of a train's orders.</summary>
        public CommandResult AddOrder(Train train, TileCoord tile)
        {
            if (RailStationAt(tile) == null && !IsDepot(tile)) return CommandResult.Fail("Pick a train station or a rail depot.");
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            train.Orders.Add(new Order(tile, IsDepot(tile)));
            return CommandResult.Success;
        }

        public CommandResult RemoveOrder(Train train, int index)
        {
            if (index < 0 || index >= train.Orders.All.Count) return CommandResult.Fail("There is no such order.");
            train.Orders.Remove(index);
            return CommandResult.Success;
        }

        /// <summary>Whether to wait at an order's station until full.</summary>
        public CommandResult SetFullLoad(Train train, int index, bool fullLoad)
        {
            if (index < 0 || index >= train.Orders.All.Count) return CommandResult.Fail("There is no such order.");
            train.Orders.All[index].FullLoad = fullLoad;
            return CommandResult.Success;
        }

        /// <summary>Starts a stopped train, or stops a running one.</summary>
        public CommandResult StartStopTrain(Train train)
        {
            if (!train.Started)
            {
                if (train.Orders.All.Count == 0) return CommandResult.Fail("Give the train orders first.");
                train.Started = true;
                if (train.State == TrainState.Stopped) train.State = TrainState.Running;
                return CommandResult.Success;
            }

            train.Started = false;
            train.HeadingToDepot = null;
            if (train.State != TrainState.InDepot) train.State = TrainState.Stopped;
            return CommandResult.Success;
        }

        /// <summary>Sends a train to the nearest depot it can reach, to stop there.</summary>
        public CommandResult SendToDepot(Train train)
        {
            if (train.State == TrainState.InDepot) return CommandResult.Fail("The train is already in a depot.");
            var from = train.Path[Math.Min(train.Path.Count - 1, (int)train.Head)];
            var route = RailPathFinder.Find(from, Following, leg => leg.Span == null && IsDepot(leg.Tile));
            if (route == null)
            {
                // Perhaps there is one behind.
                var back = new RailLeg(train.Path[0].Tile, train.Path[0].Out, train.Path[0].In);
                route = RailPathFinder.Find(back, Following, leg => leg.Span == null && IsDepot(leg.Tile));
            }
            if (route == null) return CommandResult.Fail("No depot can be reached.");
            train.HeadingToDepot = route[route.Count - 1].Tile;
            train.Started = true;
            if (train.State == TrainState.Stopped || train.State == TrainState.Loading) train.State = TrainState.Running;
            return CommandResult.Success;
        }

        /// <summary>The legs a train can take after this one, obeying bends, depot doors and one-way signals.</summary>
        private IEnumerable<RailLeg> Following(RailLeg leg)
        {
            // A depot is the end of the line.
            if (leg.Span == null && IsDepot(leg.Tile) && leg.Out != depots[leg.Tile]) yield break;

            var tile = Track.Next(leg.Tile, leg.Out);
            if (!Map.Contains(tile)) yield break;
            var entry = Track.Opposite(leg.Out);

            // On a bridge or in a tunnel the way goes straight on, past whatever is below or above.
            var span = leg.Span;
            var start = span == null ? Map.SpanAt(leg.Tile) : null;
            if (start != null && !start.Road && start.Inward(leg.Tile) == leg.Out) span = start;
            if (span != null)
            {
                if (!tile.Equals(span.FarEnd(leg.Out)))
                {
                    yield return new RailLeg(tile, entry, leg.Out, span);
                    yield break;
                }
            }
            // An end cannot be driven into from underneath.
            else if (Map.SpanAt(tile)?.Inward(tile) == entry) yield break;

            // Track of different companies does not connect.
            if (Map.OwnerAt(tile) != Map.OwnerAt(leg.Span != null ? leg.Span.A : leg.Tile)) yield break;

            if (depots.TryGetValue(tile, out var door))
            {
                if (entry == door) yield return new RailLeg(tile, entry, Track.Opposite(entry));
                yield break;
            }

            foreach (var exit in Track.Exits(Map.TrackAt(tile), entry))
            {
                var next = new RailLeg(tile, entry, exit);
                if (Track.IsRightAngle(leg, next)) continue;
                if (signals.TryGetValue(tile, out var signal) && signal.OneWay && signal.Facing != exit) continue;
                yield return next;
            }
        }

        private bool IsFree(RailLeg leg, Train train)
        {
            foreach (var other in trains)
            {
                if (other == train || other.State == TrainState.InDepot) continue;
                foreach (var held in other.Path)
                {
                    if (held.Tile.Equals(leg.Tile) && held.Span == leg.Span && Track.Overlap(held.Piece, leg.Piece)) return false;
                }
            }
            return true;
        }

        /// <summary>Where the train is going now, or null if it has no usable order.</summary>
        private TileCoord? Destination(Train train)
        {
            if (train.HeadingToDepot.HasValue) return train.HeadingToDepot;
            // Skip orders whose station or depot has been removed.
            for (int i = 0; i < train.Orders.All.Count; i++)
            {
                var order = train.Orders.Current;
                if (order.IsDepot ? IsDepot(order.Tile) : RailStationAt(order.Tile) != null) return order.Tile;
                train.Orders.Advance();
            }
            return null;
        }

        /// <summary>A station is reached at the far end of one of its platforms.</summary>
        private Func<RailLeg, bool> Arrival(TileCoord destination)
        {
            var station = RailStationAt(destination);
            if (station == null) return leg => leg.Span == null && leg.Tile.Equals(destination);
            return leg => leg.Span == null && station.Covers(leg.Tile) && !station.Covers(Track.Next(leg.Tile, leg.Out));
        }

        /// <summary>
        /// Reserves the next stretch towards the destination: up to a signal or the destination
        /// itself. Returns false if there is no way there or the way is taken.
        /// </summary>
        private bool Extend(Train train, Func<RailLeg, bool> arrived, out bool noWay)
        {
            var last = train.Path[train.Path.Count - 1];
            // Prefer a way no other train is using, such as an empty platform.
            var route = RailPathFinder.Find(last, leg => Free(Following(leg), train), arrived)
                ?? RailPathFinder.Find(last, Following, arrived);
            noWay = route == null;
            if (noWay) return false;

            int count = 0;
            while (count < route.Count)
            {
                if (!IsFree(route[count], train)) return false;
                count++;
                if (count < route.Count && route[count].Span == null && signals.TryGetValue(route[count].Tile, out var signal) && signal.Facing == route[count].Out) break;
            }
            train.Path.AddRange(route.GetRange(0, count));
            return true;
        }

        private IEnumerable<RailLeg> Free(IEnumerable<RailLeg> legs, Train train)
        {
            foreach (var leg in legs)
            {
                if (IsFree(leg, train)) yield return leg;
            }
        }

        private void StepTrains()
        {
            foreach (var train in trains)
            {
                acting = companies[train.Owner];
                train.Age += StepSeconds;
                train.Aboard += StepSeconds;
                foreach (var wagon in train.Wagons)
                {
                    if (wagon.Load > 0) wagon.Seconds += StepSeconds;
                }

                if (train.State == TrainState.InDepot)
                {
                    if (train.Started) Leave(train);
                    continue;
                }

                Company.Spend(train.Engine.runningCostPerYear / (Settings.daySeconds * 365.0) * StepSeconds, FinanceCategory.RunningCosts);
                if (!train.Started) continue;
                if (train.State == TrainState.Loading) Load(train);
                else Drive(train);
            }
        }

        private void Leave(Train train)
        {
            var destination = Destination(train);
            if (!destination.HasValue) return;
            // Ordered to the depot it is already in: carry on to the next order.
            if (destination.Value.Equals(train.Depot))
            {
                train.Orders.Advance();
                return;
            }

            var door = depots[train.Depot];
            var start = new RailLeg(train.Depot, Track.Opposite(door), door);
            if (!IsFree(start, train)) return;
            train.Path.Add(start);
            if (!Extend(train, Arrival(destination.Value), out _))
            {
                train.Path.Clear();
                return;
            }
            train.Head = 0.5f;
            train.State = TrainState.Running;
        }

        private void Drive(Train train)
        {
            var destination = Destination(train);
            if (!destination.HasValue)
            {
                train.State = TrainState.Waiting;
                return;
            }

            var arrived = Arrival(destination.Value);
            float step = Math.Min(train.Engine.tilesPerSecond, BendSpeedLimit(train)) * StepSeconds;
            int end = train.Path.Count - 1;
            bool atEnd = arrived(train.Path[end]);

            // Reserve further on before the front gets to the end of what it has.
            if (!atEnd && train.Path.Count - train.Head <= 1f)
            {
                if (!Extend(train, arrived, out bool noWay))
                {
                    if (train.Head >= train.Path.Count - 0.001f)
                    {
                        // Only turn round at the end of a line, never at a signal.
                        if (noWay && CanTurn(train)) TurnIfThatHelps(train, arrived);
                        train.State = TrainState.Waiting;
                        return;
                    }
                }
                atEnd = arrived(train.Path[train.Path.Count - 1]);
            }

            train.State = TrainState.Running;
            bool intoDepot = atEnd && IsDepot(destination.Value);
            float limit = train.Path.Count - (intoDepot ? 0.5f : 0f);
            train.Head = Math.Min(limit, train.Head + step);
            train.ReleaseBehind();

            limit = train.Path.Count - (intoDepot ? 0.5f : 0f);
            if (atEnd && train.Head >= limit - 0.001f) Arrive(train, destination.Value);
        }

        private bool CanTurn(Train train)
        {
            var last = train.Path[train.Path.Count - 1];
            using (var next = Following(last).GetEnumerator()) return !next.MoveNext() || (last.Span == null && RailStationAt(last.Tile) != null);
        }

        private void TurnIfThatHelps(Train train, Func<RailLeg, bool> arrived)
        {
            var rear = train.Path[0];
            if (RailPathFinder.Find(new RailLeg(rear.Tile, rear.Out, rear.In), Following, arrived) != null) train.Reverse();
        }

        private void Arrive(Train train, TileCoord destination)
        {
            if (IsDepot(destination))
            {
                train.Depot = destination;
                train.State = TrainState.InDepot;
                train.Path.Clear();
                if (train.HeadingToDepot.HasValue)
                {
                    train.HeadingToDepot = null;
                    train.Started = false;
                }
                else train.Orders.Advance();
                return;
            }

            var station = RailStationAt(destination);
            var front = train.Path[train.Path.Count - 1].Tile;
            if (train.Passengers > 0 && !train.LoadedAt.Equals(station.Tile))
            {
                Company.Earn(Fares.ForPassengers(train.Passengers, train.LoadedAt.ManhattanDistance(station.Tile), train.Aboard, Settings));
                train.Passengers = 0;
            }
            // Cargo comes off a few units at a time, where something accepts it. Otherwise it stays aboard.
            foreach (var wagon in train.Wagons)
            {
                wagon.Unloading = wagon.Load > 0 && !wagon.From.Equals(station.Tile) && Cargo.Accepts(station.Cargo, wagon.CargoId);
            }
            train.State = TrainState.Loading;
            train.UntilLoad = LoadStep(train, station, front);
        }

        /// <summary>Loading is much slower when the train is longer than the platform.</summary>
        private float LoadStep(Train train, RailStation station, TileCoord front)
        {
            float step = Settings.trainLoadStepSeconds;
            // Measured in sixteenths of a tile, as OpenTTD does.
            float overhang = (train.Length - station.PlatformLength(front)) * 16f;
            if (overhang > 0f)
            {
                step *= 2f;
                step += overhang * step / 8f;
            }
            return step;
        }

        private void Load(Train train)
        {
            var front = train.Path[train.Path.Count - 1].Tile;
            var station = RailStationAt(front);
            if (station == null)
            {
                train.State = TrainState.Running;
                return;
            }

            train.UntilLoad -= StepSeconds;
            if (train.UntilLoad > 0f) return;
            train.UntilLoad += LoadStep(train, station, front);

            var order = train.Orders.Current;
            bool fullLoad = order != null && !order.IsDepot && order.FullLoad && !train.HeadingToDepot.HasValue;
            // Every carriage and wagon loads at once.
            bool passengersDone = LoadPassengers(train, station, fullLoad);
            bool cargoDone = LoadCargo(train, station, fullLoad);
            if (!passengersDone || !cargoDone) return;

            if (order != null && !order.IsDepot && station.Covers(order.Tile)) train.Orders.Advance();
            Depart(train);
        }

        /// <summary>Takes people aboard the passenger carriages. True once there is no reason to wait.</summary>
        private bool LoadPassengers(Train train, RailStation station, bool fullLoad)
        {
            int carriages = train.PassengerCarriages;
            if (carriages == 0) return true;
            int capacity = carriages * Settings.carriageCapacity;
            int boarded = station.Board(Math.Min(carriages * Settings.trainLoadAmount, capacity - train.Passengers), train.AgeYears(Settings),
                Speed(train));
            if (train.Passengers == 0)
            {
                train.Aboard = 0f;
                train.LoadedAt = station.Tile;
            }
            train.Passengers += boarded;
            return train.Passengers >= capacity || (station.Waiting == 0 && !fullLoad);
        }

        /// <summary>Unloads and loads the wagons. True once there is no reason to wait.</summary>
        private bool LoadCargo(Train train, RailStation station, bool fullLoad)
        {
            bool done = true;
            foreach (var wagon in train.Wagons)
            {
                if (wagon.IsCarriage) continue;
                int capacity = WagonCapacity(wagon);
                if (wagon.Unloading)
                {
                    Unload(wagon, station);
                    // An emptied wagon starts loading at the next step.
                    if (wagon.Unloading || wagon.Load < capacity) done = false;
                    continue;
                }

                int wanted = Math.Min(Settings.trainLoadAmount, capacity - wagon.Load);
                int got = station.Cargo.Load(wagon.CargoId, wanted, train.AgeYears(Settings), out var age, Speed(train));
                if (got > 0)
                {
                    if (wagon.Load == 0) wagon.From = station.Tile;
                    wagon.Seconds = (wagon.Seconds * wagon.Load + age * got) / (wagon.Load + got);
                    wagon.Load += got;
                }
                if (wagon.Load < capacity && (fullLoad || station.Cargo.Waiting(wagon.CargoId) > 0)) done = false;
            }
            return done;
        }

        private void Unload(Wagon wagon, RailStation station)
        {
            int delivered = Cargo.Deliver(station.Cargo, wagon.CargoId, Math.Min(Settings.trainLoadAmount, wagon.Load));
            wagon.Load -= delivered;
            wagon.Unloading = wagon.Load > 0 && delivered > 0;
            if (delivered == 0) return;

            var type = Cargo.Content.Cargo(wagon.CargoId);
            Company.Earn(CargoPayment.Income(type.basePayment, wagon.From.ManhattanDistance(station.Tile), delivered,
                (int)(wagon.Seconds / Settings.daySeconds), type.fastPeriods, type.slowPeriods));
        }

        /// <summary>OpenTTD's speed numbers for trains are 56 to one tile a second.</summary>
        private static int Speed(Train train) => (int)Math.Min(255f, train.Engine.tilesPerSecond * 56f);

        /// <summary>Leaves a station, turning round first if the way on is behind or shorter that way.</summary>
        private void Depart(Train train)
        {
            train.State = TrainState.Running;
            var destination = Destination(train);
            if (!destination.HasValue || RailStationAt(train.Path[train.Path.Count - 1].Tile)?.Covers(destination.Value) == true)
            {
                return;
            }

            var arrived = Arrival(destination.Value);
            var rear = train.Path[0];
            var ahead = RailPathFinder.Find(train.Path[train.Path.Count - 1], Following, arrived);
            var behind = RailPathFinder.Find(new RailLeg(rear.Tile, rear.Out, rear.In), Following, arrived);
            if (behind != null && (ahead == null || behind.Count < ahead.Count)) train.Reverse();
        }
    }
}
