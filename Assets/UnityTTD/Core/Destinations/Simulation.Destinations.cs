using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityTTD.Core
{
    /// <summary>
    /// Cargo that travels to chosen destinations, which OpenTTD calls cargo distribution. The
    /// vehicles' orders make a map of where each kind of cargo can be carried. What waits at a
    /// station picks a destination on that map, boards only vehicles that bring it closer, and
    /// changes vehicle on the way where it has to.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>A way this much longer than the shortest will do.</summary>
        private const float Detour = 1.25f;
        /// <summary>A destination this far away draws half as much as one next door.</summary>
        private const float HalfDistance = 32f;
        /// <summary>
        /// This many units choose their destination together: fewer the more accurate the sharing
        /// is set to be.
        /// </summary>
        private int Party => Math.Max(1, 80 / Math.Max(1, Settings.destinationAccuracy));

        private GameRandom routingRandom;

        /// <summary>The route maps drawn so far in this step. Cleared each step, as orders change.</summary>
        private readonly Dictionary<string, RouteMap> routes = new Dictionary<string, RouteMap>();

        private sealed class RouteMap
        {
            public readonly List<TileCoord> Places = new List<TileCoord>();
            public readonly Dictionary<TileCoord, List<TileCoord>> Legs = new Dictionary<TileCoord, List<TileCoord>>();
            private readonly Dictionary<TileCoord, Dictionary<TileCoord, int>> distances = new Dictionary<TileCoord, Dictionary<TileCoord, int>>();
            private readonly Dictionary<TileCoord, Dictionary<TileCoord, float>> widths = new Dictionary<TileCoord, Dictionary<TileCoord, float>>();
            /// <summary>How many units a second the vehicles on each leg can move.</summary>
            private readonly Dictionary<(TileCoord, TileCoord), float> capacities = new Dictionary<(TileCoord, TileCoord), float>();

            public void Add(TileCoord from, TileCoord to, float capacity)
            {
                if (from.Equals(to)) return;
                capacities.TryGetValue((from, to), out float had);
                capacities[(from, to)] = had + capacity;
                if (!Legs.TryGetValue(from, out var next))
                {
                    Legs[from] = next = new List<TileCoord>();
                    Places.Add(from);
                }
                if (!next.Contains(to)) next.Add(to);
            }

            /// <summary>The shortest way by these legs to everywhere that can be reached.</summary>
            public Dictionary<TileCoord, int> From(TileCoord start)
            {
                if (distances.TryGetValue(start, out var found)) return found;
                found = distances[start] = new Dictionary<TileCoord, int> { { start, 0 } };
                var width = widths[start] = new Dictionary<TileCoord, float> { { start, float.MaxValue } };
                var open = new List<TileCoord> { start };
                while (open.Count > 0)
                {
                    int best = 0;
                    for (int i = 1; i < open.Count; i++)
                    {
                        if (found[open[i]] < found[open[best]]) best = i;
                    }
                    var place = open[best];
                    open.RemoveAt(best);
                    if (!Legs.TryGetValue(place, out var next)) continue;
                    foreach (var to in next)
                    {
                        int distance = found[place] + place.ManhattanDistance(to);
                        float through = Math.Min(width[place], capacities[(place, to)]);
                        if (found.TryGetValue(to, out var known) && known <= distance)
                        {
                            // Of two ways as short, the roomier counts.
                            if (known == distance && through > width[to]) width[to] = through;
                            continue;
                        }
                        width[to] = through;
                        found[to] = distance;
                        if (!open.Contains(to)) open.Add(to);
                    }
                }
                return found;
            }

            /// <summary>What the narrowest leg of the shortest way there can move.</summary>
            public float Width(TileCoord start, TileCoord end)
            {
                From(start);
                return widths[start][end];
            }
        }

        private const string Mail = "mail";
        /// <summary>A destination with next to no room still draws this much of what it would.</summary>
        private const float LeastDraw = 0.25f;

        private const string Valuables = "valuables";

        /// <summary>How cargo of this kind picks where to go.</summary>
        public Distribution SharingOf(string cargoId)
        {
            Distribution Of(bool shared, bool symmetric) => !shared ? Distribution.Manual : symmetric ? Distribution.Symmetric : Distribution.Asymmetric;
            if (cargoId == Delivery.Passengers) return Of(Settings.passengerDestinations, !Settings.passengerAsymmetric);
            if (cargoId == Mail) return Of(Settings.mailDestinations, Settings.mailSymmetric);
            if (cargoId == Valuables && Settings.valuablesSharing > 0) return (Distribution)Math.Min(2, Settings.valuablesSharing - 1);
            return Of(Settings.cargoDestinations, Settings.cargoSymmetric);
        }

        public bool HasDestinations(string cargoId) => SharingOf(cargoId) != Distribution.Manual;

        /// <summary>
        /// How much a place sends of a cargo itself, which draws cargo back to it when sharing is
        /// symmetric: the houses it reaches, or the output of the industries there.
        /// </summary>
        private float SupplyOf(string cargoId, TileCoord place)
        {
            if (cargoId == Delivery.Passengers)
            {
                float size = 1f;
                foreach (var house in housesInReach.Values)
                {
                    if (house.InReach.Exists(s => PlaceOf(s).Equals(place))) size++;
                }
                return size;
            }
            var station = Cargo.StationAt(place);
            if (station == null) return 0f;
            float supply = 0f;
            if ((Cargo.Content.Cargo(cargoId)?.perHouse ?? 0) > 0)
            {
                foreach (var tile in station.Catchment)
                {
                    if (Map.Contains(tile) && Map[tile] == TileType.House) supply++;
                }
                return supply;
            }
            foreach (var industry in Cargo.Near(station))
            {
                if (industry.Produces(cargoId)) supply += Math.Max(1, industry.Rate);
            }
            return supply;
        }

        /// <summary>The station a bus stop or platform belongs to, named by its first part.</summary>
        private TileCoord PlaceOf(Station station)
        {
            foreach (var stop in stops)
            {
                if (stop.SameStationAs(station)) return stop.Tile;
            }
            foreach (var other in railStations)
            {
                if (other.SameStationAs(station)) return other.Tile;
            }
            return station.Tile;
        }

        private TileCoord? PassengerPlace(Station station) => station == null ? (TileCoord?)null : PlaceOf(station);

        /// <summary>The place an order of this vehicle stands for, or null if it is not a station for the cargo.</summary>
        private TileCoord? PlaceAt(object vehicle, TileCoord tile, string cargoId)
        {
            bool people = cargoId == Delivery.Passengers;
            switch (vehicle)
            {
                case Bus _:
                    return PassengerPlace(StopAt(tile));
                case Truck _:
                    return Cargo.StationAt(tile)?.Place;
                case Train _:
                    var rail = RailStationAt(tile);
                    return people ? PassengerPlace(rail) : rail?.Cargo?.Place;
                case Ship _:
                    var dock = DockAt(tile);
                    return people ? PassengerPlace(dock) : dock?.Cargo.Place;
                case Aircraft _:
                    var airport = LandingPlaceAt(tile);
                    return people ? PassengerPlace(airport) : airport?.Cargo.Place;
                default:
                    return null;
            }
        }

        private RouteMap Routes(string cargoId)
        {
            if (routes.TryGetValue(cargoId, out var map)) return map;
            map = routes[cargoId] = new RouteMap();
            bool people = cargoId == Delivery.Passengers;

            // The capacity of a leg is what its vehicles can carry, as often as they come round.
            void Follow(object vehicle, OrderList orders, int capacity, float speed)
            {
                var calls = new List<TileCoord>();
                foreach (var order in orders.All)
                {
                    if (order.Kind != OrderKind.Station) continue;
                    var place = PlaceAt(vehicle, order.Tile, cargoId);
                    if (place.HasValue) calls.Add(place.Value);
                }
                int round = 0;
                for (int i = 0; i < calls.Count; i++) round += calls[i].ManhattanDistance(calls[(i + 1) % calls.Count]);
                if (round == 0) return;
                for (int i = 0; i < calls.Count; i++) map.Add(calls[i], calls[(i + 1) % calls.Count], capacity * speed / round);
            }

            if (people)
            {
                foreach (var bus in buses) FollowRoad(bus, bus.Capacity(Settings));
                foreach (var tram in trams) FollowRoad(tram, tram.Capacity(Settings));
            }
            else
            {
                foreach (var truck in trucks)
                {
                    if (truck.CargoId == cargoId) FollowRoad(truck, truck.Capacity);
                }
            }
            void FollowRoad(RoadVehicle vehicle, int capacity)
            {
                // A vehicle stopped in a depot carries nobody anywhere.
                if (!vehicle.Parked) Follow(vehicle, vehicle.Orders, capacity, vehicle.CruiseSpeed(Settings));
            }
            foreach (var train in trains)
            {
                if (!train.Started) continue;
                int capacity = people ? train.EngineSeats : cargoId == "mail" ? train.EngineMailRoom : 0;
                foreach (var wagon in train.Wagons)
                {
                    if (people ? wagon.IsCarriage : !wagon.IsCarriage && wagon.CargoId == cargoId) capacity += WagonCapacity(wagon, train.RailType);
                }
                if (capacity > 0) Follow(train, train.Orders, capacity, train.TopSpeed);
            }
            string held = people ? null : cargoId;
            foreach (var ship in ships)
            {
                if (ship.Started && ship.CargoId == held) Follow(ship, ship.Orders, ship.Capacity, ship.Type.tilesPerSecond);
            }
            foreach (var plane in aircraft)
            {
                if (plane.Started && plane.CargoId == held) Follow(plane, plane.Orders, plane.Capacity, plane.Type.tilesPerSecond);
                else if (plane.Started && cargoId == "mail" && plane.MailCapacity > 0) Follow(plane, plane.Orders, plane.MailCapacity, plane.Type.tilesPerSecond);
            }
            return map;
        }

        /// <summary>
        /// Where cargo waiting at a place might go, with how much each draws. People go to where
        /// more houses are; other cargo goes to whatever takes it. Nearer draws more, and so does a
        /// way there with more room.
        /// </summary>
        internal List<KeyValuePair<TileCoord, float>> Destinations(string cargoId, TileCoord here)
        {
            var map = Routes(cargoId);
            var result = new List<KeyValuePair<TileCoord, float>>();
            var distances = map.From(here);
            bool symmetric = SharingOf(cargoId) == Distribution.Symmetric;
            float back = Math.Max(0, Math.Min(100, Settings.returnSize)) / 100f;
            float far = Math.Max(0, Settings.distanceEffect) / 100f;
            foreach (var place in map.Places)
            {
                if (place.Equals(here) || !distances.TryGetValue(place, out int distance)) continue;
                if (cargoId != Delivery.Passengers)
                {
                    var station = Cargo.StationAt(place);
                    if (station == null || !Cargo.Accepts(station, cargoId)) continue;
                }
                // Asymmetric sharing draws the same to every taker; symmetric by what it sends back.
                float draw = 1f;
                if (symmetric) draw += (SupplyOf(cargoId, place) - 1f) * back;
                if (draw <= 0f) continue;
                result.Add(new KeyValuePair<TileCoord, float>(place, draw / (1f + far * distance / HalfDistance)));
            }
            float roomiest = 0f;
            foreach (var destination in result) roomiest = Math.Max(roomiest, map.Width(here, destination.Key));
            for (int i = 0; i < result.Count; i++)
            {
                var place = result[i].Key;
                float draw = LeastDraw + (1f - LeastDraw) * map.Width(here, place) / roomiest;
                result[i] = new KeyValuePair<TileCoord, float>(place, result[i].Value * draw);
            }
            return result;
        }

        /// <summary>
        /// Gives everything waiting at a place somewhere to go, and frees what can no longer get
        /// where it was going.
        /// </summary>
        /// <param name="fresh">Units that have not chosen yet. Those that do are taken from it.</param>
        private void ChooseDestinations(string cargoId, TileCoord here, TileCoord station, List<CargoPacket> waiting,
            ref float fresh, float freshSeconds)
        {
            var distances = Routes(cargoId).From(here);
            var choosing = new List<CargoPacket>();
            for (int i = 0; i < waiting.Count; i++)
            {
                var packet = waiting[i];
                if (packet.Bound && !packet.Destination.Equals(here) && distances.ContainsKey(packet.Destination)) continue;
                choosing.Add(new CargoPacket(packet.Units, packet.Origin, packet.Seconds) { FeederShare = packet.FeederShare });
                waiting.RemoveAt(i--);
            }
            var destinations = Destinations(cargoId, here);
            if (destinations.Count == 0)
            {
                foreach (var packet in choosing) CargoPacket.Add(waiting, packet.Units, packet.Origin, packet.Seconds, null, packet.FeederShare);
                return;
            }
            int units = (int)fresh;
            if (units > 0)
            {
                fresh -= units;
                choosing.Add(new CargoPacket(units, station, freshSeconds));
            }
            float total = 0f;
            foreach (var destination in destinations) total += destination.Value;
            foreach (var packet in choosing)
            {
                for (float left = packet.Units; left > 0f; left -= Party)
                {
                    double pick = routingRandom.NextDouble() * total;
                    int chosen = 0;
                    while (chosen < destinations.Count - 1 && (pick -= destinations[chosen].Value) > 0) chosen++;
                    float party = Math.Min(left, Party);
                    CargoPacket.Add(waiting, party, packet.Origin, packet.Seconds, destinations[chosen].Key,
                        packet.FeederShare * party / packet.Units);
                }
            }
        }

        /// <summary>The place of the next call after this one.</summary>
        private TileCoord? NextPlace(object vehicle, OrderList orders, TileCoord here, string cargoId)
        {
            var all = orders.All;
            for (int i = 0; i < all.Count; i++)
            {
                var order = all[(orders.Index + i) % all.Count];
                if (order.Kind != OrderKind.Station) continue;
                var place = PlaceAt(vehicle, order.Tile, cargoId);
                if (place.HasValue && !place.Value.Equals(here)) return place;
            }
            return null;
        }

        private CallPlan Plan(object vehicle, OrderList orders, TileCoord here, string cargoId)
        {
            var map = Routes(cargoId);
            var next = NextPlace(vehicle, orders, here, cargoId);
            var distances = map.From(here);
            return new CallPlan
            {
                Routed = true,
                Here = here,
                Reachable = distances.ContainsKey,
                Onward = destination =>
                {
                    if (!next.HasValue || !distances.TryGetValue(destination, out int direct)) return false;
                    if (!map.From(next.Value).TryGetValue(destination, out int after)) return false;
                    return after < direct && here.ManhattanDistance(next.Value) + after <= direct * Detour;
                },
            };
        }

        /// <summary>The plan for people at a stop or station, after those waiting have chosen where to go.</summary>
        internal CallPlan PassengerCall(object vehicle, OrderList orders, Station station)
        {
            if (station != null) NoteCall(vehicle, orders);
            bool takes = station == null || TakesPeople(station);
            if (!HasDestinations(Delivery.Passengers) || station == null) return takes ? CallPlan.Plain : CallPlan.NobodyNear;
            var here = PlaceOf(station);
            station.ChooseDestinations((List<CargoPacket> waiting, ref float fresh) =>
                ChooseDestinations(Delivery.Passengers, here, station.Tile, waiting, ref fresh, 0f));
            var plan = Plan(vehicle, orders, here, Delivery.Passengers);
            plan.Accepted = takes;
            return plan;
        }

        /// <summary>
        /// As in OpenTTD, a station takes passengers only with enough people living in its reach:
        /// two small houses will do, or one tall building. An airport has its own terminal, and an
        /// oil rig its own crew.
        /// </summary>
        private bool TakesPeople(Station station)
        {
            if (station is Airport || station.Owner == Nobody) return true;
            var seen = new HashSet<TileCoord>();
            int acceptance = 0;
            foreach (var part in Parts())
            {
                if (part.Whole != station.Whole) continue;
                if (part is Airport) return true;
                part.Catchment(Settings, out int lowX, out int lowY, out int highX, out int highY);
                for (int y = lowY; y <= highY; y++)
                {
                    for (int x = lowX; x <= highX; x++)
                    {
                        var tile = new TileCoord(x, y);
                        if (!Map.Contains(tile) || !seen.Add(tile)) continue;
                        if (Map[tile] == TileType.Headquarters) return true;
                        if (Map.IsFinishedHouse(tile)) acceptance += HouseOn(tile).AcceptsMail;
                        if (acceptance >= PeopleAcceptanceNeeded) return true;
                    }
                }
            }
            return false;
        }

        private const int PeopleAcceptanceNeeded = 4;

        /// <summary>The same for one kind of cargo.</summary>
        internal CallPlan CargoCall(object vehicle, OrderList orders, CargoStation station, string cargoId)
        {
            if (station != null) NoteCall(vehicle, orders);
            if (!HasDestinations(cargoId) || station == null) return CallPlan.Plain;
            station.ChooseDestinations(cargoId, (List<CargoPacket> waiting, ref float fresh, float seconds) =>
                ChooseDestinations(cargoId, station.Place, station.Place, waiting, ref fresh, seconds));
            return Plan(vehicle, orders, station.Place, cargoId);
        }
    }
}
