using System;
using System.Collections.Generic;
using System.Linq;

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
        private readonly SortedDictionary<TileCoord, Side> depots = new SortedDictionary<TileCoord, Side>(TileOrder.ByRow);
        private readonly SortedDictionary<TileCoord, Signal> signals = new SortedDictionary<TileCoord, Signal>(TileOrder.ByRow);

        public IReadOnlyList<Train> Trains => trains;
        /// <summary>Each rail depot and the side its door faces.</summary>
        public IReadOnlyDictionary<TileCoord, Side> Depots => depots;
        public IReadOnlyDictionary<TileCoord, Signal> Signals => signals;

        public bool IsDepot(TileCoord tile) => depots.ContainsKey(tile);

        /// <summary>Whether road traffic must wait before driving onto this level crossing.</summary>
        public bool CrossingClosed(TileCoord tile) =>
            Map.IsCrossing(tile)
            && trains.Exists(t => t.State != TrainState.InDepot && t.IsNear(tile, Settings.crossingClosesTilesAhead));

        /// <summary>Builds a depot, turning its door towards track beside it.</summary>
        public CommandResult BuildDepot(TileCoord tile, RailType railType = RailType.Rail, Side? wanted = null)
        {
            if (!Available(railType)) return NotYet();
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            var type = Map[tile];
            if (!OpenForCompany(tile)) return CommandResult.Fail("A depot needs open ground.");
            if (Map.UnderBridge(tile)) return CommandResult.Fail("A bridge is in the way.");
            bool founded = !Map.IsFlat(tile) && TryFound(tile);
            if (!Map.IsFlat(tile)) return CommandResult.Fail(NeedsFlat);

            var door = wanted ?? DepotDoor(tile);
            if (founded && wanted == null && !ReachesTop(tile, door))
            {
                foreach (var side in Track.Sides)
                {
                    if (!ReachesTop(tile, side)) continue;
                    door = side;
                    break;
                }
            }
            // The way out of a depot on a foundation has to be from its high side, as in OpenTTD.
            if (founded && !ReachesTop(tile, door))
            {
                Map.SetFoundation(tile, false);
                return CommandResult.Fail(WrongSlope);
            }

            var result = Pay(Settings.depotCost + (founded ? Settings.foundationCost : 0)
                + (type == TileType.Trees ? Settings.clearTreesCost : GrassCost(tile)));
            if (!result.Ok)
            {
                if (founded) Map.SetFoundation(tile, false);
                return result;
            }
            if (type == TileType.Trees) TreesCleared(tile);
            Map[tile] = TileType.RailDepot;
            Map.SetRailType(tile, railType);
            Map.SetOwner(tile, acting.Id);
            depots[tile] = door;
            return result;
        }

        /// <summary>The side a depot built here would open to by itself: towards track leading in, or beside it.</summary>
        public Side DepotDoor(TileCoord tile)
        {
            foreach (var side in Track.Sides)
            {
                if (LeadsInto(tile, side)) return side;
            }
            foreach (var side in Track.Sides)
            {
                var next = Track.Next(tile, side);
                if (Map.Contains(next) && Map[next] == TileType.Rail) return side;
            }
            return Side.South;
        }

        private CommandResult RemoveDepot(TileCoord tile)
        {
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            if (trains.Exists(t => t.State == TrainState.InDepot ? t.Depot.Equals(tile) : t.Uses(tile)))
            {
                return CommandResult.Fail("A train is in the depot.");
            }
            if (loose.ContainsKey(tile)) return CommandResult.Fail("Sell the vehicles left in the depot first.");
            var result = Pay(Settings.removeDepotCost);
            if (!result.Ok) return result;
            depots.Remove(tile);
            Map.SetRailType(tile, RailType.Rail);
            Map.SetOwner(tile, Nobody);
            Map[tile] = TileType.Grass;
            return result;
        }

        public int TrainPrice(EngineType engine, int carriages) => Price(BaseTrainPrice(engine, carriages));

        private int BaseTrainPrice(EngineType engine, int carriages) => engine.price + carriages * Settings.carriagePrice;

        /// <summary>The price with each vehicle named by its cargo, an empty name meaning a passenger carriage.</summary>
        public int TrainPrice(EngineType engine, IReadOnlyList<string> wagons) => Price(BaseTrainPrice(engine, wagons));

        private int BaseTrainPrice(EngineType engine, IReadOnlyList<string> wagons)
        {
            int price = engine.price;
            foreach (var id in wagons) price += string.IsNullOrEmpty(id) ? Settings.carriagePrice : Cargo.Content.Cargo(id)?.wagonCost ?? 0;
            return price;
        }

        public int WagonCapacity(Wagon wagon, RailType rail = RailType.Rail) =>
            wagon.IsEngine ? 0 : (wagon.IsCarriage ? Settings.carriageCapacity : Cargo.Content.Cargo(wagon.CargoId).wagonCapacity)
                // Monorail and maglev vehicles hold more, as in OpenTTD.
                + (rail == RailType.Monorail ? 5 : rail == RailType.Maglev ? 7 : 0);

        /// <summary>What one more wagon for this cargo would hold; no cargo is a passenger carriage.</summary>
        public int WagonCapacity(string cargoId, RailType rail) => WagonCapacity(new Wagon(cargoId), rail);

        /// <summary>How many people a train has room for, in its engines and carriages.</summary>
        public int Seats(Train train) =>
            train.EngineSeats + train.PassengerCarriages * WagonCapacity(new Wagon(""), train.RailType);

        /// <summary>Buys a passenger train. It stays in the depot until it has orders and is started.</summary>
        public CommandResult BuyTrain(TileCoord depot, EngineType engine, int carriages)
        {
            var wagons = new List<string>();
            for (int i = 0; i < Math.Min(carriages, MaxVehicles); i++) wagons.Add("");
            return BuyTrain(depot, engine, wagons);
        }

        /// <summary>Buys a train with these carriages and wagons, named by their cargo. It may have none.</summary>
        public CommandResult BuyTrain(TileCoord depot, EngineType engine, IReadOnlyList<string> wagons)
        {
            if (engine == null) return CommandResult.Fail("That engine is not available yet.");
            var vehicles = new List<Wagon> { new Wagon(engine, "", 0) };
            if (wagons != null)
            {
                foreach (var id in wagons) vehicles.Add(new Wagon(id));
            }
            return BuyConsist(depot, vehicles);
        }

        /// <summary>Buys new vehicles like these as one train. The first must be an engine.</summary>
        private CommandResult BuyConsist(TileCoord depot, List<Wagon> wanted)
        {
            if (!IsDepot(depot)) return CommandResult.Fail("Trains are bought in a depot.");
            int pieces = 0;
            foreach (var like in wanted) pieces += Pieces(like);
            if (pieces > MaxVehicles) return TooLong();
            var room = RoomFor(VehicleKind.Train);
            if (!room.Ok) return room;
            var vehicles = new List<Wagon>();
            int basePrice = 0;
            foreach (var like in wanted)
            {
                var may = MayBuy(depot, like.Engine, like.CargoId);
                if (!may.Ok) return may;
                var vehicle = new Wagon(like.Engine, like.CargoId, 0);
                vehicle.Price = Price(BasePrice(vehicle));
                basePrice += BasePrice(vehicle);
                vehicles.Add(vehicle);
            }
            var allowed = MayChange(Map.OwnerAt(depot));
            if (!allowed.Ok) return allowed;
            var result = Pay(basePrice, FinanceCategory.Vehicles);
            if (result.Ok)
            {
                // The price of the whole is rounded once, and any odd coin counts towards the engine.
                vehicles[0].Price = Price(basePrice);
                for (int i = 1; i < vehicles.Count; i++) vehicles[0].Price -= vehicles[i].Price;
                NewTrain(depot, vehicles);
            }
            return result;
        }

        /// <summary>Sells a train that is in a depot. It is worth 15% less for each year of age.</summary>
        public CommandResult SellTrain(Train train)
        {
            if (train.State != TrainState.InDepot) return CommandResult.Fail("A train has to be in a depot to be sold.");
            trains.Remove(train);
            Company.Earn(train.Price * DeterministicMath.Pow(0.85, train.AgeYears(Settings)), FinanceCategory.Vehicles);
            return CommandResult.Success;
        }

        /// <summary>Adds a call at a station or depot to the end of a train's orders.</summary>
        public CommandResult AddOrder(Train train, TileCoord tile)
        {
            OrderKind kind;
            if (IsDepot(tile)) kind = OrderKind.Depot;
            else if (IsRailWaypoint(tile)) kind = OrderKind.Waypoint;
            else if (RailStationAt(tile) != null) kind = OrderKind.Station;
            else return CommandResult.Fail("Pick a train station, a rail waypoint or a rail depot.");
            var allowed = MayChange(Map.OwnerAt(tile));
            if (!allowed.Ok) return allowed;
            train.Orders.Add(new Order(tile, kind));
            Changed(train);
            return CommandResult.Success;
        }

        public CommandResult RemoveOrder(Train train, int index) => RemoveOrder((IHasOrders)train, index);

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
            if (train.State == TrainState.Crashed) return CommandResult.Fail("It has crashed.");
            if (!train.Started)
            {
                if (train.Orders.All.Count == 0) return CommandResult.Fail("Give the train orders first.");
                train.Started = true;
                train.Orders.RestartClock();
                if (train.State == TrainState.Stopped) train.State = TrainState.Running;
                return CommandResult.Success;
            }

            train.Started = false;
            train.HeadingToDepot = null;
            train.Servicing = false;
            if (train.State != TrainState.InDepot) train.State = TrainState.Stopped;
            return CommandResult.Success;
        }

        /// <summary>Sends a train to the nearest depot it can reach, to stop there.</summary>
        public CommandResult SendToDepot(Train train)
        {
            if (train.State == TrainState.InDepot) return CommandResult.Fail("The train is already in a depot.");
            if (train.State == TrainState.Crashed) return CommandResult.Fail("It has crashed.");
            var route = WayToRailDepot(train);
            if (route == null) return CommandResult.Fail("No depot can be reached.");
            train.HeadingToDepot = route[route.Count - 1].Tile;
            train.Servicing = false;
            train.Started = true;
            if (train.State == TrainState.Stopped || train.State == TrainState.Loading) train.State = TrainState.Running;
            return CommandResult.Success;
        }

        /// <summary>The way ahead of a train, or else behind it, to the nearest depot.</summary>
        private List<RailLeg> WayToRailDepot(Train train)
        {
            var from = train.Path[Math.Min(train.Path.Count - 1, (int)train.Head)];
            var following = FollowingFor(train);
            Func<RailLeg, bool> depot = leg => leg.OnGround && IsDepot(leg.Tile);
            var route = RailPathFinder.Find(from, following, depot);
            if (route != null) return route;
            // Perhaps there is one behind.
            return RailPathFinder.Find(train.Path[0].Backwards(), following, depot);
        }

        /// <summary>
        /// What a leg adds to a way, weighted as OpenTTD's pathfinder is, in tenths of a tile:
        /// its length, a turn, a climb, running through a station and a red signal close ahead.
        /// </summary>
        private int LegCost(Train train, RailLeg start, RailLeg from, RailLeg to, Func<RailLeg, bool> arrived)
        {
            int cost = to.In == Track.Opposite(to.Out) ? RailPathFinder.StraightLeg : 7;
            if (Heading(from) != Heading(to)) cost += 10;
            if (!to.OnGround) return cost;
            if (from.OnGround && Map.TileHeight(to.Tile) > Map.TileHeight(from.Tile)) cost += 20;
            if (RailStationAt(to.Tile) != null && !arrived(to)) cost += 30;
            if (start.Tile.ManhattanDistance(to.Tile) <= 10 && SignalOn(to, out var signal) && !IsGreen(to, signal, train)) cost += 100;
            return cost;
        }

        private static (int, int) Heading(RailLeg leg)
        {
            Track.Offset(Track.Opposite(leg.In), out int x, out int y);
            Track.Offset(leg.Out, out int x2, out int y2);
            return (x + x2, y + y2);
        }

        private Func<RailLeg, IEnumerable<RailLeg>> FollowingFor(Train train) => leg => Following(leg, train.RailType);

        /// <summary>The legs a train can take after this one, obeying bends, depot doors and one-way signals.</summary>
        private IEnumerable<RailLeg> Following(RailLeg leg, RailType engine)
        {
            // A depot is the end of the line.
            if (leg.OnGround && IsDepot(leg.Tile) && leg.Out != depots[leg.Tile]) yield break;

            var tile = Track.Next(leg.Tile, leg.Out);
            if (!Map.Contains(tile)) yield break;
            var entry = Track.Opposite(leg.Out);

            // On a bridge or in a tunnel the way goes straight on, past whatever is below or above.
            var span = leg.Span;
            var start = leg.OnGround ? Map.SpanAt(leg.Tile) : null;
            if (start != null && !start.Road && !start.Water && start.Inward(leg.Tile) == leg.Out)
            {
                // A signalled span is one way, from the end its signals face.
                if (IsSignalled(start, out var entrance) && !entrance.Equals(leg.Tile)) yield break;
                span = start;
            }
            if (span != null)
            {
                if (!tile.Equals(span.FarEnd(leg.Out)))
                {
                    if (!RailTypes.Runs(engine, Map.RailTypeAt(span.A))) yield break;
                    yield return new RailLeg(tile, entry, leg.Out, span);
                    yield break;
                }
            }

            // Raised or sunken track carries on wherever it meets at the same height.
            int owner = leg.Free?.Owner ?? Map.OwnerAt(leg.Span != null ? leg.Span.A : leg.Tile);
            if (Map.HasFreeTrack)
            {
                int twice = leg.Free != null ? 2 * leg.Free.HeightAt(leg.Out) : span != null ? -1 : EdgeHeight2(leg.Tile, leg.Out);
                foreach (var free in Map.FreeTrackAt(tile))
                {
                    if (!free.Has(entry) || 2 * free.HeightAt(entry) != twice || free.Owner != owner || !RailTypes.Runs(engine, free.RailType)) continue;
                    var next = new RailLeg(tile, entry, free.Other(entry), free);
                    if (free.Signal is Signal guard && guard.OneWay && guard.Facing != next.Out) continue;
                    if (!Track.IsRightAngle(leg, next)) yield return next;
                }
            }
            // Ground track only carries on from raised track that comes down to it.
            if (leg.Free != null && EdgeHeight2(tile, entry) != 2 * leg.Free.HeightAt(leg.Out)) yield break;
            // An end cannot be driven into from underneath.
            if (span == null && (Map.SpanAt(tile)?.Inward(tile) == entry || leg.Free == null && !Map.Joins(leg.Tile, tile))) yield break;

            // Track of different companies does not connect.
            if (Map.OwnerAt(tile) != owner) yield break;
            if (!RailTypes.Runs(engine, Map.RailTypeAt(tile))) yield break;

            if (depots.TryGetValue(tile, out var door))
            {
                if (entry == door) yield return new RailLeg(tile, entry, Track.Opposite(entry));
                yield break;
            }

            foreach (var exit in Track.Exits(Map.TrackAt(tile), entry))
            {
                var next = new RailLeg(tile, entry, exit);
                if (Track.IsRightAngle(leg, next)) continue;
                if (SignalFor(tile, exit, out var signal) && signal.OneWay && signal.Facing != exit) continue;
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
                    if (held.Tile.Equals(leg.Tile) && held.SameLevel(leg) && Track.Overlap(held.Piece, leg.Piece)) return false;
                }
            }
            return true;
        }

        /// <summary>Where the train is going now, or null if it has no usable order.</summary>
        private TileCoord? Destination(Train train)
        {
            if (train.HeadingToDepot.HasValue) return train.HeadingToDepot;
            // Skip orders whose station, waypoint or depot has been removed, and unneeded services.
            for (int i = 0; i < train.Orders.All.Count; i++)
            {
                train.Orders.Resolve(o => Holds(o, train));
                if (train.Orders.Current.Nearest && !IsDepot(train.Orders.Current.Tile)) train.Orders.Unsettle();
                if (!train.Orders.Settle(() => NearestRailDepot(train)))
                {
                    train.Orders.Advance();
                    continue;
                }
                var order = train.Orders.Current;
                if (order.Kind == OrderKind.Conditional) return null;
                bool there = order.Kind == OrderKind.Depot ? IsDepot(order.Tile)
                        && (order.Depot != DepotChoice.ServiceIfNeeded || train.Upkeep.Due(Settings))
                    : order.Kind == OrderKind.Waypoint ? IsRailWaypoint(order.Tile)
                    : RailStationAt(order.Tile) != null;
                if (there) return order.Tile;
                train.Orders.Advance();
            }
            return null;
        }

        /// <summary>A station is reached at the far end of one of its platforms.</summary>
        private Func<RailLeg, bool> Arrival(TileCoord destination)
        {
            var station = RailStationAt(destination);
            if (station == null)
            {
                // A waypoint over several tracks is passed on any of them.
                var tiles = RailWaypointTiles(destination);
                if (tiles.Count == 0) tiles.Add(destination);
                return leg => leg.OnGround && tiles.Contains(leg.Tile);
            }
            return leg => station.Holds(leg) && !station.GoesOn(leg);
        }

        /// <summary>
        /// Reserves the next stretch towards the destination: up to a signal or the destination
        /// itself. Returns false if there is no way there or the way is taken.
        /// </summary>
        private bool Extend(Train train, Func<RailLeg, bool> arrived, out bool noWay)
        {
            var last = train.Path[train.Path.Count - 1];
            var following = FollowingFor(train);
            // Prefer a way no other train is using, such as an empty platform.
            Func<RailLeg, RailLeg, int> cost = (from, to) => LegCost(train, last, from, to, arrived);
            var route = RailPathFinder.Find(last, leg => Free(following(leg), train), arrived, cost)
                ?? RailPathFinder.Find(last, following, arrived, cost);
            noWay = route == null;
            if (noWay) return false;

            int count = 0;
            while (count < route.Count)
            {
                var leg = route[count];
                if (!train.Forced)
                {
                    if (!IsFree(leg, train)) return false;
                    if (SignalOn(leg, out var here) && here.IsBlock && here.Applies(leg.Out)
                        && !IsGreen(leg, here, train)) return false;
                }
                count++;
                if (count < route.Count && HasSignalBefore(route[count])) break;
            }
            // A train told to pass a signal goes as far as the next one without looking.
            train.Reckless = train.Forced;
            train.Forced = false;
            train.StuckSeconds = 0f;
            train.BackingOff = false;
            train.Path.AddRange(route.GetRange(0, count));
            return true;
        }

        /// <summary>Whether a train has to stop short of this leg until it may go on.</summary>
        private bool HasSignalBefore(RailLeg leg)
        {
            if (leg.Span != null) return SpanSignalBefore(leg);
            return SignalOn(leg, out var signal) && signal.Applies(leg.Out);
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
            for (int i = 0; i < trains.Count; i++)
            {
                var train = trains[i];
                acting = companies[train.Owner];
                train.Age += StepSeconds;
                CargoPacket.Age(train.Riding, StepSeconds);
                CargoPacket.Age(train.EngineMail.Aboard, StepSeconds);
                foreach (var wagon in train.Wagons)
                {
                    wagon.Age += StepSeconds;
                    CargoPacket.Age(wagon.Aboard, StepSeconds);
                }

                if (train.State == TrainState.Crashed)
                {
                    train.Wreck -= StepSeconds;
                    if (train.Wreck <= 0f) trains.RemoveAt(i--);
                    continue;
                }
                if (train.State == TrainState.InDepot)
                {
                    if (train.Started) Leave(train);
                    continue;
                }

                int runningCost = 0;
                foreach (var engine in train.Engines) runningCost += engine.runningCostPerYear;
                double cost = runningCost * RunningFactor / (Settings.daySeconds * 365.0) * StepSeconds;
                Company.SpendRunning(VehicleKind.Train, cost);
                train.ProfitThisYear -= cost;
                if (!train.Started)
                {
                    train.Pace = 0f;
                    continue;
                }
                train.Orders.Clock(StepSeconds);
                train.Upkeep.Wear(StepSeconds, Settings, breakdownRandom, train.State == TrainState.Loading, train.State != TrainState.Running,
                    Upkeep.DeclineAt((int)(train.Age / Settings.daySeconds), Settings.trainLifeYears));
                if (train.BrokenDown)
                {
                    train.Upkeep.Mend(StepSeconds);
                    train.Pace = 0f;
                    continue;
                }
                if (train.State == TrainState.Loading) Load(train);
                else
                {
                    ConsiderService(train);
                    Drive(train);
                }
            }
            foreach (var vehicles in loose.Values)
            {
                foreach (var vehicle in vehicles) vehicle.Age += StepSeconds;
            }
            CheckCollisions();
        }

        /// <summary>As in OpenTTD, a train due a service goes to a depot nearby on its own.</summary>
        private void ConsiderService(Train train)
        {
            // Looking for a way is slow, so only once a second.
            if (train.HeadingToDepot.HasValue || !train.Upkeep.Due(Settings) || Calendar.StepsToday % 20 != 0) return;
            if (train.Orders.Current?.Kind == OrderKind.Depot) return;
            var route = WayToRailDepot(train);
            if (route == null || route.Count > Settings.serviceSearchTiles) return;
            train.HeadingToDepot = route[route.Count - 1].Tile;
            train.Servicing = true;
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

            ReplaceInDepot(train);
            train.Held = false;
            var door = depots[train.Depot];
            if (!RailTypes.Runs(train.RailType, Map.RailTypeAt(train.Depot))) return;
            var start = new RailLeg(train.Depot, Track.Opposite(door), door);
            if (!IsFree(start, train))
            {
                train.Held = true;
                return;
            }
            train.Path.Add(start);
            bool found = Extend(train, Arrival(destination.Value), out bool noWay);
            train.Upkeep.Lost = !found && noWay;
            if (!found)
            {
                // As in OpenTTD, a train with no way to where it is going still drives out, and
                // looks for one again from further on.
                if (!noWay || !BackOff(train))
                {
                    train.Path.Clear();
                    train.Held = !noWay;
                    return;
                }
                train.BackingOff = true;
            }
            train.Head = 0.5f;
            train.Pace = 0f;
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
            int end = train.Path.Count - 1;
            bool atEnd = arrived(train.Path[end]);

            // A waypoint is passed, not stopped at: turn to the next order just before it.
            if (atEnd && IsRailWaypoint(destination.Value) && !train.HeadingToDepot.HasValue && train.Path.Count - train.Head <= 1f)
            {
                train.Orders.Arrived(Settings.daySeconds);
                train.Orders.Leaving(Settings.daySeconds);
                train.Orders.Advance();
                destination = Destination(train);
                if (!destination.HasValue) return;
                arrived = Arrival(destination.Value);
                atEnd = arrived(train.Path[end]);
            }

            // Reserve further on before the front gets to the end of what it has.
            if (!atEnd && train.Path.Count - train.Head <= 1f)
            {
                bool found = Extend(train, arrived, out bool noWay);
                train.Upkeep.Lost = !found && noWay;
                if (!found)
                {
                    if (train.Head >= train.Path.Count - 0.001f)
                    {
                        // With no way on, turn round if that finds one, at the end of a line or a
                        // station, never at a signal. Otherwise drive on and look again further on.
                        bool turned = noWay && CanTurn(train) && TurnIfThatHelps(train, arrived);
                        if (turned || !noWay || !Roam(train))
                        {
                            train.State = TrainState.Waiting;
                            train.Pace = 0f;
                            if (!noWay) WaitStuck(train);
                            return;
                        }
                    }
                }
                atEnd = arrived(train.Path[train.Path.Count - 1]);
            }

            train.State = TrainState.Running;
            float speed = Speed(train);
            if (!train.HeadingToDepot.HasValue) speed = Math.Min(speed, OrderedSpeed(train.Orders));
            speed = Math.Min(speed, BrakingSpeed(train, arrived));
            float step = speed * StepSeconds;
            bool intoDepot = atEnd && IsDepot(destination.Value);
            float short_ = intoDepot ? 0.5f : atEnd ? ShortOfFarEnd(train, destination.Value) : 0f;
            var passed = StopOnTheWay(train, destination.Value, step, out float stopAt);
            float limit = passed != null ? stopAt : train.Path.Count - short_;
            // Never backwards, if the place to stop is already behind the front.
            train.Head = Math.Max(train.Head, Math.Min(limit, train.Head + step));
            bool stopping = passed != null && train.Head >= stopAt - 0.001f;
            train.ReleaseBehind();

            if (stopping) CallAt(train, passed, onTheWay: true);
            else if (atEnd && train.Head >= train.Path.Count - short_ - 0.001f) Arrive(train, destination.Value);
        }

        private bool CanTurn(Train train)
        {
            var last = train.Path[train.Path.Count - 1];
            using (var next = Following(last, train.RailType).GetEnumerator()) return !next.MoveNext() || StationOn(last) != null;
        }

        /// <summary>
        /// Keeps a train with no way to its destination moving, as OpenTTD does: on along the line,
        /// and back again from the end of it. False if it stands where it is for now.
        /// </summary>
        private bool Roam(Train train)
        {
            train.BackingOff = true;
            if (BackOff(train)) return true;
            // Only turn where there is no track on, and there is somewhere to go the other way.
            using (var on = Following(train.Path[train.Path.Count - 1], train.RailType).GetEnumerator())
                if (on.MoveNext()) return false;
            if (TryNext(train, train.Path[0].Backwards(), out _)) train.Reverse();
            return false;
        }

        private bool TurnIfThatHelps(Train train, Func<RailLeg, bool> arrived)
        {
            if (RailPathFinder.Find(train.Path[0].Backwards(), FollowingFor(train), arrived) == null) return false;
            train.Reverse();
            return true;
        }

        /// <summary>
        /// As in OpenTTD, a train coming in to where it stops slows down: at most 120 km/h as it
        /// nears the station, less with every tile, and 25 km/h on the last.
        /// </summary>
        private float BrakingSpeed(Train train, Func<RailLeg, bool> arrived)
        {
            var last = train.Path[train.Path.Count - 1];
            if (!arrived(last) || RailStationAt(last.Tile) == null) return float.MaxValue;
            float togo = train.Path.Count - train.Head;
            if (togo > 5f) return float.MaxValue;
            return Math.Max(1f, togo) * 25f / KmhPerTilePerSecond;
        }

        private void Arrive(Train train, TileCoord destination)
        {
            train.Pace = 0f;
            if (IsDepot(destination))
            {
                train.Depot = destination;
                train.State = TrainState.InDepot;
                train.Path.Clear();
                train.Upkeep.Service(Settings);
                train.Upkeep.Repair();
                if (train.HeadingToDepot.HasValue)
                {
                    train.HeadingToDepot = null;
                    // Sent by the player it stays; gone for a service it carries on.
                    if (!train.Servicing)
                    {
                        train.Started = false;
                        train.Upkeep.NewlyParked = true;
                    }
                    train.Servicing = false;
                }
                else
                {
                    var order = train.Orders.Current;
                    if (order != null && order.IsDepot)
                    {
                        if (order.Depot == DepotChoice.Stop)
                        {
                            train.Started = false;
                            train.Upkeep.NewlyParked = true;
                        }
                        else if (order.Depot == DepotChoice.Unbunch)
                        {
                            train.Started = false;
                            train.Orders.StartUnbunching();
                        }
                        RefitWagons(train, order, null);
                    }
                    train.Orders.Arrived(Settings.daySeconds);
                    train.Orders.Leaving(Settings.daySeconds);
                    train.Orders.Advance();
                }
                ReplaceInDepot(train);
                return;
            }
            // Only a station is stopped at.
            var station = RailStationAt(destination);
            if (station != null) CallAt(train, station, onTheWay: false);
        }

        /// <summary>The tile under the front of a train standing at a station.</summary>
        private static TileCoord FrontTile(Train train) =>
            train.Path[Math.Max(0, Math.Min(train.Path.Count - 1, (int)Math.Ceiling(train.Head - 0.001f) - 1))].Tile;

        /// <summary>
        /// How far short of the far end of a platform a train pulls up, for the place its order
        /// names. One longer than the platform always goes to the far end.
        /// </summary>
        private static float ShortBy(Train train, RailStation station, TileCoord platform, PlatformStop stopAt)
        {
            float spare = Math.Max(0f, station.PlatformLength(platform) - train.Length);
            return stopAt == PlatformStop.NearEnd ? spare : stopAt == PlatformStop.Middle ? spare / 2f : 0f;
        }

        private float ShortOfFarEnd(Train train, TileCoord destination)
        {
            var station = RailStationAt(destination);
            if (station == null || !IsCurrentStop(train, station)) return 0f;
            return ShortBy(train, station, train.Path[train.Path.Count - 1].Tile, train.Orders.Current.StopAt);
        }

        /// <summary>
        /// A station to call at within this step, on the way to the destination, and where along
        /// the path the front comes to a stop there. Trains stop mid-platform on such calls.
        /// </summary>
        private RailStation StopOnTheWay(Train train, TileCoord destination, float step, out float stopAt)
        {
            stopAt = 0f;
            var order = train.Orders.Current;
            if (order == null || !order.CallsOnTheWay || train.HeadingToDepot.HasValue) return null;
            var last = train.CalledAt.HasValue ? RailStationAt(train.CalledAt.Value) : null;
            var goal = RailStationAt(destination);
            for (int i = Math.Max(0, (int)train.Head - 1); i < train.Path.Count && i <= train.Head + step + Settings.maxPlatformLength; i++)
            {
                var leg = train.Path[i];
                var station = StationOn(leg);
                if (station == null || station == goal || station == last || station.Owner != train.Owner) continue;
                // Only at the far end of a platform, in the direction of travel.
                if (station.GoesOn(leg)) continue;
                float at = i + 1 - ShortBy(train, station, leg.Tile, PlatformStop.Middle);
                if (at < train.Head || train.Head + step < at) continue;
                stopAt = at;
                return station;
            }
            return null;
        }

        private void CallAt(Train train, RailStation station, bool onTheWay)
        {
            train.Pace = train.Engine.tilesPerSecond;
            train.CalledAt = station.Tile;
            train.OnTheWayCall = onTheWay;
            var front = FrontTile(train);
            UnloadPassengers(train, station, ChoiceAt(train, station, out _));
            var unload = ChoiceAt(train, station, out _);
            if (IsCurrentStop(train, station)) train.Orders.Arrived(Settings.daySeconds);
            // Cargo comes off a few units at a time. Otherwise it stays aboard.
            foreach (var wagon in CargoCarriers(train))
            {
                wagon.Unloading = wagon.Load > 0 && unload != UnloadChoice.None;
                wagon.Transferred = false;
            }
            train.State = TrainState.Loading;
            train.UntilLoad = LoadStep(train, station, front);
        }

        private static bool IsCurrentStop(Train train, RailStation station)
        {
            var order = train.Orders.Current;
            return order != null && order.Kind == OrderKind.Station && !train.HeadingToDepot.HasValue && station.Covers(order.Tile);
        }

        /// <summary>What the current order asks of this station. A train just passing through does the usual.</summary>
        private static UnloadChoice ChoiceAt(Train train, RailStation station, out LoadChoice load)
        {
            var order = train.Orders.Current;
            bool here = order != null && order.Kind == OrderKind.Station && !train.HeadingToDepot.HasValue && station.Covers(order.Tile);
            load = here ? order.Load : LoadChoice.IfPossible;
            return here ? order.Unload : UnloadChoice.IfAccepted;
        }

        private void UnloadPassengers(Train train, RailStation station, UnloadChoice choice)
        {
            if (choice == UnloadChoice.None) return;
            var plan = PassengerCall(train, train.Orders, station);
            for (int i = 0; i < train.Riding.Count; i++)
            {
                var packet = train.Riding[i];
                var move = plan.Unloading(packet, station.Tile, choice, plan.Accepted);
                if (move == PacketMove.Keep) continue;
                station.Visit(train.AgeYears(Settings), SpeedRating(train));
                if (move == PacketMove.Transfer)
                {
                    train.ProfitThisYear += train.HandedOn(packet.Transfer(Fares.ForPassengers((int)packet.Units,
                        packet.Origin.ManhattanDistance(station.Tile), packet.Seconds, Settings), Settings) * Economy.PaymentFactor);
                    station.Receive(packet);
                    train.Transferred = true;
                }
                else
                {
                    TrainDelivers(train, new Delivery(Delivery.Passengers, packet.Origin, station.Tile, (int)packet.Units,
                        Fares.ForPassengers((int)packet.Units, packet.Origin.ManhattanDistance(station.Tile), packet.Seconds, Settings)));
                    train.ProfitThisYear -= packet.FeederShare * Economy.PaymentFactor;
                }
                train.Riding.RemoveAt(i--);
            }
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
            var front = FrontTile(train);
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
            var unload = ChoiceAt(train, station, out var load);
            // Every carriage and wagon loads at once.
            if (IsCurrentStop(train, station)) RefitWagons(train, order, station.Cargo);
            bool any = load == LoadChoice.FullAny, full = any || load == LoadChoice.Full;
            bool passengersDone = load == LoadChoice.None || LoadPassengers(train, station, full);
            bool cargoDone = LoadCargo(train, station, any ? LoadChoice.Full : load, unload);
            // For a full load of any one cargo, the others need not be full, only unloaded.
            if (any ? train.Wagons.Any(w => w.Unloading) || !AnyCargoFull(train) : !passengersDone || !cargoDone) return;

            if (order != null && order.Kind == OrderKind.Station && station.Covers(order.Tile))
            {
                if (!train.Orders.MayLeave(Settings.daySeconds)) return;
                train.Orders.Leaving(Settings.daySeconds);
                train.Orders.Advance();
            }
            // A call on the way goes straight on towards where it was heading.
            if (train.OnTheWayCall) train.State = TrainState.Running;
            else Depart(train);
            train.OnTheWayCall = false;
        }

        /// <summary>Whether every car of one of the cargoes it carries, passengers among them, is full.</summary>
        private bool AnyCargoFull(Train train)
        {
            int carriages = train.PassengerCarriages;
            if (carriages > 0 && train.Passengers >= carriages * Settings.carriageCapacity) return true;
            return train.Wagons.Where(w => !w.IsCarriage).GroupBy(w => w.CargoId)
                .Any(cargo => cargo.All(w => w.Load >= WagonCapacity(w)));
        }

        /// <summary>Takes people aboard the passenger carriages. True once there is no reason to wait.</summary>
        private bool LoadPassengers(Train train, RailStation station, bool fullLoad)
        {
            int capacity = Seats(train);
            if (capacity == 0) return true;
            int carriages = train.PassengerCarriages;
            foreach (var engine in train.Engines)
            {
                if (engine.passengers > 0) carriages++;
            }
            int space = Math.Min(carriages * Settings.trainLoadAmount, capacity - train.Passengers);
            var plan = PassengerCall(train, train.Orders, station);
            bool transfersToo = plan.Routed ? train.Orders.Current?.Unload != UnloadChoice.Transfer : !train.Transferred;
            int boarded = station.Board(train.Riding, space, train.AgeYears(Settings), SpeedRating(train), transfersToo, plan.Boards);
            return train.Passengers >= capacity || (!fullLoad && (station.Waiting == 0 || (plan.Routed && boarded < space)));
        }

        /// <summary>Unloads and loads the wagons. True once there is no reason to wait.</summary>
        private bool LoadCargo(Train train, RailStation station, LoadChoice load, UnloadChoice unload)
        {
            bool done = true;
            foreach (var wagon in CargoCarriers(train))
            {
                int capacity = wagon == train.EngineMail ? train.EngineMailRoom : WagonCapacity(wagon, train.RailType);
                if (wagon.Unloading)
                {
                    Unload(train, wagon, station, unload);
                    // An emptied wagon starts loading at the next step.
                    if (wagon.Unloading || (load != LoadChoice.None && wagon.Load < capacity)) done = false;
                    continue;
                }
                if (load == LoadChoice.None) continue;

                int wanted = Math.Min(Settings.trainLoadAmount, capacity - wagon.Load);
                var plan = CargoCall(train, train.Orders, station.Cargo, wagon.CargoId);
                bool transfersToo = plan.Routed ? unload != UnloadChoice.Transfer : !wagon.Transferred;
                int got = station.Cargo.Load(wagon.CargoId, wagon.Aboard, wanted, train.AgeYears(Settings), transfersToo, SpeedRating(train), plan.Boards);
                bool more = plan.Routed ? got == wanted : station.Cargo.Waiting(wagon.CargoId) > 0 && !wagon.Transferred;
                if (wagon.Load < capacity && (load == LoadChoice.Full || more)) done = false;
            }
            return done;
        }

        /// <summary>The wagons, and the engines' mail room if they have one.</summary>
        private static IEnumerable<Wagon> CargoCarriers(Train train)
        {
            if (train.EngineMailRoom > 0) yield return train.EngineMail;
            foreach (var wagon in train.Wagons)
            {
                if (!wagon.IsCarriage && !wagon.IsEngine) yield return wagon;
            }
        }

        private void Unload(Train train, Wagon wagon, RailStation station, UnloadChoice choice)
        {
            var plan = CargoCall(train, train.Orders, station.Cargo, wagon.CargoId);
            bool accepted = Cargo.Accepts(station.Cargo, wagon.CargoId);
            var slice = new List<CargoPacket>();
            float taken = CargoPacket.Move(wagon.Aboard, slice, Math.Min(Settings.trainLoadAmount, wagon.Load),
                p => plan.Unloading(p, station.Cargo.Place, choice, accepted) != PacketMove.Keep);
            wagon.Unloading = taken > 0f && wagon.Load > 0;
            if (taken <= 0f) return;

            var type = Cargo.Content.Cargo(wagon.CargoId);
            foreach (var packet in slice)
            {
                if (plan.Unloading(packet, station.Cargo.Place, choice, accepted) == PacketMove.Transfer)
                {
                    train.ProfitThisYear += train.HandedOn(packet.Transfer(CargoPayment.Income(type.basePayment,
                        packet.Origin.ManhattanDistance(station.Tile), (int)packet.Units, (int)(packet.Seconds / Settings.daySeconds),
                        type.fastPeriods, type.slowPeriods, Settings.cargoAgeing), Settings) * Economy.PaymentFactor);
                    station.Cargo.Receive(wagon.CargoId, packet);
                    wagon.Transferred = true;
                    continue;
                }
                int delivered = Cargo.Deliver(station.Cargo, wagon.CargoId, (int)packet.Units);
                TrainDelivers(train, new Delivery(wagon.CargoId, packet.Origin, station.Tile, delivered,
                    CargoPayment.Income(type.basePayment, packet.Origin.ManhattanDistance(station.Tile), delivered,
                        (int)(packet.Seconds / Settings.daySeconds), type.fastPeriods, type.slowPeriods, Settings.cargoAgeing)));
                if (packet.Units >= 1f) train.ProfitThisYear -= packet.FeederShare * delivered / (int)packet.Units * Economy.PaymentFactor;
            }
        }

        private void TrainDelivers(Train train, Delivery delivery)
        {
            double earned = Deliver(delivery) * Economy.PaymentFactor;
            Company.EarnFares(VehicleKind.Train, earned);
            train.ProfitThisYear += earned;
        }

        /// <summary>OpenTTD's speed numbers for trains are 56 to one tile a second.</summary>
        private static int SpeedRating(Train train) => (int)Math.Min(255f, train.TopSpeed * 56f);

        /// <summary>Leaves a station, turning round first if the way on is behind or shorter that way.</summary>
        private void Depart(Train train)
        {
            train.State = TrainState.Running;
            train.Pace = 0f;
            var destination = Destination(train);
            if (!destination.HasValue || RailStationAt(FrontTile(train))?.Covers(destination.Value) == true)
            {
                return;
            }

            var arrived = Arrival(destination.Value);
            var following = FollowingFor(train);
            var ahead = RailPathFinder.Find(train.Path[train.Path.Count - 1], following, arrived);
            var behind = RailPathFinder.Find(train.Path[0].Backwards(), following, arrived);
            if (behind != null && (ahead == null || behind.Count < ahead.Count)) train.Reverse();
        }
    }
}
