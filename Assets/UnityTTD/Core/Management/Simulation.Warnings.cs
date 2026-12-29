using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// What a player is warned of, as OpenTTD does it: vehicles that are lost, lose money, grow
    /// old, wait in a depot or have bad orders, stations that start or stop accepting cargo, and
    /// industries about to close. Computer companies are told nothing.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>Younger vehicles have not had long enough to earn their keep.</summary>
        private const int ProfitMinimumDays = 730;
        /// <summary>Orders are looked over this often, which leaves time to finish changing them.</summary>
        private const int OrderCheckDays = 20;
        private const int AcceptanceCheckDays = 8;

        private enum OrderFault { None, TooFew, Duplicate, BadStop }

        private void DailyWarnings()
        {
            int day = (int)(Calendar.EconomyDate - DateTime.MinValue).TotalDays;
            foreach (var vehicle in Vehicles)
            {
                if (companies[vehicle.Owner].Computer) continue;
                var upkeep = UpkeepFor(vehicle);
                WarnIfLost(vehicle, upkeep);
                if (upkeep.NewlyParked)
                {
                    upkeep.NewlyParked = false;
                    Warn(vehicle, $"is waiting in the {(vehicle.Kind == VehicleKind.Aircraft ? "hangar" : "depot")}.");
                }
                WarnIfOld(vehicle, upkeep);
                if (day % OrderCheckDays == 0) WarnOfOrders(vehicle, upkeep);
            }
            if (day % AcceptanceCheckDays == 0) CheckAcceptance();
        }

        private static Upkeep UpkeepFor(IVehicle vehicle) =>
            vehicle is RoadVehicle road ? road.OwnUpkeep : vehicle is Train train ? train.Upkeep : ((Craft)vehicle).Upkeep;

        private static string CalledBy(IVehicle vehicle) => vehicle.Name ?? $"{vehicle.Kind} {vehicle.Number}";

        private void Warn(IVehicle vehicle, string what) =>
            Post(NewsKind.Advice, $"{CalledBy(vehicle)} {what}", WhereIs(vehicle), vehicle.Owner);

        private TileCoord? WhereIs(IVehicle vehicle)
        {
            switch (vehicle)
            {
                case RoadVehicle road:
                    road.GetSegment(out var from, out _, out _);
                    return from;
                case Train train:
                    if (train.State == TrainState.InDepot || train.Path.Count == 0) return train.Depot;
                    return train.Path[Math.Max(0, Math.Min(train.Path.Count - 1, (int)train.Head))].Tile;
                case Ship ship: return ship.Tile;
                case Aircraft plane: return new TileCoord((int)plane.X, (int)plane.Y);
                default: return null;
            }
        }

        private void WarnIfLost(IVehicle vehicle, Upkeep upkeep)
        {
            bool lost = vehicle is Ship ship
                ? ship.Started && ship.State == CraftState.Lost && ship.Orders.All.Count > 0
                : upkeep.Lost && ((IHasOrders)vehicle).Orders.All.Count > 0;
            if (lost && !upkeep.LostTold) Warn(vehicle, "is lost.");
            upkeep.LostTold = lost;
        }

        private int AgeDaysOf(IVehicle vehicle) =>
            vehicle is RoadVehicle road ? road.AgeDays
            : vehicle is Train train ? (int)(train.Age / Settings.daySeconds)
            : ((Craft)vehicle).AgeDays;

        private int LifeYearsOf(IVehicle vehicle) =>
            vehicle is RoadVehicle ? Settings.roadVehicleLifeYears
            : vehicle is Train ? Settings.trainLifeYears
            : vehicle is Ship ? Settings.shipLifeYears
            : Settings.aircraftLifeYears;

        private bool Running(IVehicle vehicle) =>
            vehicle is RoadVehicle road ? !road.Parked && !road.Halted
            : vehicle is Train train ? train.Started && train.State != TrainState.Crashed
            : ((Craft)vehicle).Started && !(vehicle is Aircraft plane && plane.Crashed);

        /// <summary>A year before the end of its life, at the end, and every year after.</summary>
        private void WarnIfOld(IVehicle vehicle, Upkeep upkeep)
        {
            int past = AgeDaysOf(vehicle) - (LifeYearsOf(vehicle) - 1) * 365;
            int stage = past < 0 ? 0 : 1 + past / 365;
            if (stage <= upkeep.AgeStageTold)
            {
                // One that has been renewed starts over.
                upkeep.AgeStageTold = stage;
                return;
            }
            if (!Running(vehicle)) return;
            upkeep.AgeStageTold = stage;
            // Autorenew will see to it.
            if (companies[vehicle.Owner].Autorenew) return;
            Warn(vehicle, stage == 1 ? "is getting old." : stage == 2 ? "is getting very old."
                : "is getting very old and urgently needs replacing.");
        }

        private void WarnOfOrders(IVehicle vehicle, Upkeep upkeep)
        {
            if (!Running(vehicle)) return;
            var fault = FaultIn(vehicle);
            if (fault != OrderFault.None && (int)fault != upkeep.OrderFaultTold)
            {
                Warn(vehicle, fault == OrderFault.TooFew ? "has too few orders."
                    : fault == OrderFault.Duplicate ? "has duplicate orders."
                    : "has an invalid stop in its orders.");
            }
            upkeep.OrderFaultTold = (int)fault;
        }

        private OrderFault FaultIn(IVehicle vehicle)
        {
            var orders = ((IHasOrders)vehicle).Orders.All;
            int stops = 0;
            foreach (var order in orders)
            {
                if (order.Kind != OrderKind.Station) continue;
                stops++;
                if (!CanServe(vehicle, order.Tile)) return OrderFault.BadStop;
            }
            if (orders.Count > 1)
            {
                var first = orders[0];
                var last = orders[orders.Count - 1];
                if (first.Kind == OrderKind.Station && last.Kind == OrderKind.Station && first.Tile.Equals(last.Tile))
                    return OrderFault.Duplicate;
            }
            return stops < 2 ? OrderFault.TooFew : OrderFault.None;
        }

        private bool CanServe(IVehicle vehicle, TileCoord tile)
        {
            switch (vehicle)
            {
                case Truck _: return TruckStopAt(tile) != null;
                case RoadVehicle _: return StopAt(tile) != null;
                case Train _: return RailStationAt(tile) != null;
                case Ship _: return DockAt(tile) != null;
                default: return LandingPlaceAt(tile) != null;
            }
        }

        private void WarnOfLosses()
        {
            foreach (var vehicle in Vehicles)
            {
                if (companies[vehicle.Owner].Computer || vehicle.ProfitThisYear >= 0 || AgeDaysOf(vehicle) < ProfitMinimumDays) continue;
                Warn(vehicle, "lost money last year.");
            }
        }

        private void WarnOfClosure(Industry industry)
        {
            var town = NearestTown(industry.Tile).Name;
            var name = industry.Type.name.ToLowerInvariant();
            Post(NewsKind.Industry, industry.LivesOnSupplies
                ? $"Supply problems cause the {name} near {town} to announce imminent closure!"
                : $"The {name} near {town} announces imminent closure!", industry.Tile);
        }

        /// <summary>A station that the player owns, with the parts that take cargo in.</summary>
        private sealed class Acceptor
        {
            public string Name;
            public int Owner;
            public readonly List<CargoStation> Parts = new List<CargoStation>();
        }

        private void CheckAcceptance()
        {
            var places = new List<TileCoord>();
            var found = new Dictionary<TileCoord, Acceptor>();
            void Add(CargoStation part, int owner, Func<string> name)
            {
                if (part == null || owner == Nobody || companies[owner].Computer) return;
                if (!found.TryGetValue(part.Place, out var one))
                {
                    found.Add(part.Place, one = new Acceptor { Owner = owner, Name = name() });
                    places.Add(part.Place);
                }
                one.Parts.Add(part);
            }
            foreach (var station in railStations) Add(station.Cargo, station.Owner, () => StationName(station));
            foreach (var dock in docks) Add(dock.Cargo, dock.Owner, () => StationName(dock));
            foreach (var airport in airports) Add(airport.Cargo, airport.Owner, () => StationName(airport));
            foreach (var stop in truckStops) Add(stop.Cargo, stop.Owner, () => TruckStopName(stop));

            foreach (var place in places)
            {
                var station = found[place];
                var takes = new List<string>();
                foreach (var cargo in Cargo.Content.cargo)
                {
                    foreach (var part in station.Parts)
                    {
                        if (!Cargo.Accepts(part, cargo.id)) continue;
                        takes.Add(cargo.id);
                        break;
                    }
                }
                var first = station.Parts[0];
                var before = first.Accepted;
                first.Accepted = string.Join(",", takes);
                if (before == null || before == first.Accepted) continue;
                var had = before.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                TellAcceptance(station, place, takes.FindAll(id => Array.IndexOf(had, id) < 0), "now accepts");
                TellAcceptance(station, place, new List<string>(had).FindAll(id => !takes.Contains(id)), "no longer accepts");
            }
        }

        private void TellAcceptance(Acceptor station, TileCoord place, List<string> cargoes, string what)
        {
            if (cargoes.Count == 0) return;
            var names = cargoes.ConvertAll(id => (Cargo.Content.Cargo(id)?.name ?? id).ToLowerInvariant());
            Post(NewsKind.Advice, $"{station.Name} {what}: {string.Join(", ", names)}.", place, station.Owner);
        }
    }
}
