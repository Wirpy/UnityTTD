using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Airports and aircraft. Aircraft fly straight to where they are going, over anything.</summary>
    public partial class Simulation
    {
        /// <summary>How high aircraft fly, in levels above sea level.</summary>
        private const float PlaneAltitude = 12f;
        private const float HelicopterAltitude = 8f;
        private const float TaxiSpeed = 0.8f;
        /// <summary>How far short of the runway an aircraft starts coming down, in tiles.</summary>
        private const float ApproachLength = 4f;
        private const float HoldingRadius = 2.5f;

        private readonly List<Airport> airports = new List<Airport>();
        private readonly List<Aircraft> aircraft = new List<Aircraft>();

        public IReadOnlyList<Airport> Airports => airports;
        public IReadOnlyList<Aircraft> Aircraft => aircraft;

        internal Aircraft AircraftWithId(int id) => aircraft.Find(a => a.Id == id);

        public Airport AirportAt(TileCoord tile) => airports.Find(a => a.Covers(tile));

        public bool CanBuild(AirportType type)
        {
            int year = Calendar.Date.Year;
            return Settings.allVehicles || year >= type.FromYear && year <= type.ToYear;
        }

        public int AirportPrice(AirportType type) => type.Width * type.Depth * Settings.airportTileCost;

        /// <summary>The noise a town puts up with: more the bigger it is, less the harsher its council.</summary>
        public int AllowedNoise(Town town)
        {
            int housesPerStep = Settings.townCouncilTolerance <= 0 ? 40 : Settings.townCouncilTolerance == 1 ? 100 : 200;
            // Any town with people in it lets a small airfield be built.
            return town.Houses == 0 ? 0 : town.Houses / housesPerStep + 3;
        }

        /// <summary>The noise the town hears from the airports it has now.</summary>
        public int TownNoise(Town town)
        {
            int noise = 0;
            foreach (var airport in airports)
            {
                if (airport.Town == town) noise += NoiseAt(airport.Type, airport.Corner, town);
            }
            return noise;
        }

        /// <summary>
        /// What an airport adds to a town's noise. As in OpenTTD, distance takes some away, and a
        /// harsher council needs more distance for it.
        /// </summary>
        public int NoiseAt(AirportType type, TileCoord corner, Town town)
        {
            if (type.Noise < 2) return type.Noise;
            int x = Math.Max(corner.X, Math.Min(town.Centre.X, corner.X + type.Width - 1));
            int y = Math.Max(corner.Y, Math.Min(town.Centre.Y, corner.Y + type.Depth - 1));
            int quieter = town.Centre.ManhattanDistance(new TileCoord(x, y)) / (8 + 4 * Math.Max(0, Settings.townCouncilTolerance));
            return Math.Max(1, type.Noise - quieter);
        }

        /// <summary>Builds an airport with this tile as its corner of lowest x and y.</summary>
        public CommandResult BuildAirport(TileCoord corner, AirportType type)
        {
            if (!CanBuild(type)) return CommandResult.Fail($"A {type.Name.ToLowerInvariant()} cannot be built this year.");
            int cost = AirportPrice(type), height = 0, trees = 0;
            for (int y = 0; y < type.Depth; y++)
            {
                for (int x = 0; x < type.Width; x++)
                {
                    var tile = corner.Offset(x, y);
                    if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
                    if (!OpenForCompany(tile)) return CommandResult.Fail("An airport needs open ground.");
                    if (x == 0 && y == 0) height = Map.TileHeight(tile);
                    if (!Map.IsFlat(tile) || Map.TileHeight(tile) != height) return CommandResult.Fail(NeedsFlat);
                    if (Map.UnderBridge(tile)) return CommandResult.Fail("A bridge is in the way.");
                    if (Map[tile] == TileType.Trees) trees++;
                }
            }
            var town = NearestTown(corner);
            var allowed = AllowsNewStation(corner);
            if (!allowed.Ok) return allowed;
            if (Settings.airportNoise)
            {
                if (TownNoise(town) + NoiseAt(type, corner, town) > AllowedNoise(town))
                {
                    return CommandResult.Fail($"{town.Name}'s council says that would be too noisy. Build further out, or something smaller.");
                }
            }
            else if (CouncilsObject && airports.FindAll(a => a.Town == town).Count >= Settings.airportsPerTown)
            {
                return CommandResult.Fail($"{town.Name}'s council will not allow another airport.");
            }
            var result = Pay(cost + trees * Settings.clearTreesCost);
            if (!result.Ok) return result;

            var centre = corner.Offset(type.Width / 2, type.Depth / 2);
            int reach = type.Catchment + Math.Max(type.Width, type.Depth) / 2;
            var airport = new Airport(town, Cargo.AddStation(centre, reach), type, corner) { Owner = acting.Id };
            foreach (var tile in airport.Tiles)
            {
                if (Map[tile] == TileType.Trees) TreesCleared(tile);
                Map.SetOwner(tile, Nobody);
                Map[tile] = TileType.Airport;
            }
            airports.Add(airport);
            JoinNeighbours(airport, airport.Tiles);
            JoinCargo(airport.Cargo, airport.Owner, airport.Tiles);
            UpdateHousesInReach();
            return result;
        }

        public CommandResult RemoveAirport(TileCoord tile)
        {
            var airport = AirportAt(tile);
            if (airport == null) return CommandResult.Fail("There is no airport there.");
            var allowed = MayChange(airport.Owner);
            if (!allowed.Ok) return allowed;
            foreach (var plane in aircraft)
            {
                if (plane.At.Equals(airport.Tile)) return CommandResult.Fail("An aircraft is there, or on its way there.");
            }
            var result = Pay(airport.Width * airport.Depth * Settings.removeAirportTileCost);
            if (!result.Ok) return result;
            airports.Remove(airport);
            Cargo.RemoveStation(airport.Cargo);
            foreach (var covered in airport.Tiles) Map[covered] = TileType.Grass;
            UpdateHousesInReach();
            return result;
        }

        private static bool Takes(Airport airport, CraftType type) => type.helicopter || !airport.Type.HelicoptersOnly;

        /// <summary>Buys an aircraft in the hangar of the airport on this tile.</summary>
        public CommandResult BuyAircraft(TileCoord tile, CraftType type, string cargoId = null)
        {
            var airport = AirportAt(tile);
            if (airport == null || !airport.Type.HasHangar) return CommandResult.Fail("Aircraft are bought at an airport with a hangar.");
            if (!Takes(airport, type)) return CommandResult.Fail("Only helicopters can use that.");
            var allowed = MayChange(airport.Owner);
            if (!allowed.Ok) return allowed;
            var check = CanFit(type, cargoId);
            if (check.Ok) check = RoomFor(VehicleKind.Aircraft);
            if (!check.Ok) return check;
            var result = Pay(type.price, FinanceCategory.Vehicles);
            if (!result.Ok) return result;
            var plane = new Aircraft(type, cargoId, airport.Tile, Price(type.price)) { Id = nextVehicleId++, Owner = acting.Id, Number = NextNumber(VehicleKind.Aircraft) };
            Park(plane, airport);
            aircraft.Add(plane);
            return result;
        }

        private void Park(Aircraft plane, Airport airport)
        {
            airport.Hangar(out var x, out var y);
            plane.At = airport.Tile;
            plane.Depot = airport.Tile;
            plane.Phase = FlightPhase.Hangar;
            plane.State = CraftState.InDepot;
            plane.Gate = -1;
            plane.OnRunway = false;
            plane.X = x;
            plane.Y = y;
            plane.Altitude = Map.TileHeight(airport.Corner);
            plane.Upkeep.Repair();
            plane.Upkeep.Service(Settings);
        }

        /// <summary>A plane with a fault flies at this share of its speed.</summary>
        private const float FaultySpeed = 0.5f;
        private const float WreckageSeconds = 45f;
        /// <summary>One landing in so many ends in a crash.</summary>
        private const int LandingsPerCrash = 100000, ShortRunwayLandingsPerCrash = 1300;

        /// <summary>
        /// Rolls for a crash as a plane touches down. As in OpenTTD, jets on short runways are
        /// in far greater danger than anything else, and helicopters are safe.
        /// </summary>
        private bool Crashes(Aircraft plane, Airport airport)
        {
            if (plane.Type.jet && airport.Type.ShortRunway) return breakdownRandom.Next(ShortRunwayLandingsPerCrash) == 0;
            if (Settings.planeCrashes <= 0) return false;
            return breakdownRandom.Next(Settings.planeCrashes == 1 ? LandingsPerCrash * 2 : LandingsPerCrash) == 0;
        }

        /// <summary>
        /// Wrecks a plane at the airport it is landing on: all aboard die, what was waiting there
        /// is lost and the airport's rating collapses.
        /// </summary>
        internal void Crash(Aircraft plane, Airport airport)
        {
            int dead = 2 + (plane.CargoId == null ? plane.Load : 0);
            plane.Hold.Clear();
            plane.MailHold.Clear();
            plane.Phase = FlightPhase.Crashed;
            plane.State = CraftState.Moving;
            plane.Wreck = WreckageSeconds;
            plane.Started = false;
            plane.HeadingToDepot = null;
            plane.Servicing = false;
            plane.OnRunway = true;
            plane.Gate = -1;
            plane.Altitude = Map.TileHeight(airport.Corner);
            airport.Wipe();
            airport.Cargo.Wipe();
            string runway = plane.Type.jet && airport.Type.ShortRunway ? " on a short runway" : "";
            Cargo.Announce($"Plane crash{runway}! {dead} die at {airport.Town.Name} airport.", NewsKind.Accident, airport.Corner);
        }

        /// <summary>Adds an airport to the orders, or its hangar if that is where the click was.</summary>
        public CommandResult AddAircraftOrder(Aircraft plane, TileCoord tile)
        {
            var airport = AirportAt(tile);
            if (airport == null) return AddRigOrder(plane, tile);
            var allowed = MayChange(airport.Owner);
            if (!allowed.Ok) return allowed;
            if (!Takes(airport, plane.Type)) return CommandResult.Fail("Only helicopters can use a heliport.");
            airport.Hangar(out var x, out var y);
            bool hangar = airport.Type.HasHangar && tile.Equals(new TileCoord((int)x, (int)y));
            plane.Orders.Add(new Order(airport.Tile, hangar ? OrderKind.Depot : OrderKind.Station));
            return CommandResult.Success;
        }

        public CommandResult StartStopAircraft(Aircraft plane)
        {
            if (plane.Crashed) return CommandResult.Fail("It has crashed.");
            if (plane.Started)
            {
                plane.Started = false;
                plane.Servicing = false;
                return CommandResult.Success;
            }
            plane.Orders.RestartClock();
            if (plane.Orders.All.Count == 0) return CommandResult.Fail("Give the aircraft orders first.");
            plane.Started = true;
            return CommandResult.Success;
        }

        /// <summary>Sends an aircraft to the nearest hangar, where it stops.</summary>
        public CommandResult SendAircraftToHangar(Aircraft plane)
        {
            if (plane.Crashed) return CommandResult.Fail("It has crashed.");
            if (plane.State == CraftState.InDepot) return CommandResult.Fail("It is already in a hangar.");
            Airport best = null;
            foreach (var airport in airports)
            {
                if (!airport.Type.HasHangar || !Takes(airport, plane.Type) || airport.Owner != plane.Owner || airport.Closed) continue;
                if (best == null || Far(plane, airport) < Far(plane, best)) best = airport;
            }
            if (best == null) return CommandResult.Fail("There is no open hangar to go to.");
            plane.Servicing = false;
            plane.HeadingToDepot = best.Tile;
            plane.Started = true;
            return CommandResult.Success;
        }

        private static float Far(Aircraft plane, Airport airport) =>
            Math.Abs(plane.X - airport.Tile.X) + Math.Abs(plane.Y - airport.Tile.Y);

        public CommandResult SellAircraft(Aircraft plane)
        {
            if (plane.State != CraftState.InDepot) return CommandResult.Fail("It has to be stopped in a hangar to be sold.");
            if (aircraft.Remove(plane)) Company.Earn(plane.Value, FinanceCategory.Vehicles);
            return CommandResult.Success;
        }

        /// <summary>The airport the aircraft should be at next, skipping orders to ones since removed.</summary>
        private HubStation AircraftTarget(Aircraft plane, out bool hangar)
        {
            hangar = true;
            if (plane.HeadingToDepot.HasValue)
            {
                var home = AirportAt(plane.HeadingToDepot.Value);
                if (home != null) return home;
                plane.HeadingToDepot = null;
            }
            for (int i = 0; i < plane.Orders.All.Count; i++)
            {
                plane.Orders.Resolve(o => Holds(o, plane));
                if (plane.Orders.Current.Nearest && AirportAt(plane.Orders.Current.Tile) == null) plane.Orders.Unsettle();
                if (!plane.Orders.Settle(() => NearestHangar(plane)))
                {
                    plane.Orders.Advance();
                    continue;
                }
                var order = plane.Orders.Current;
                if (order.Kind == OrderKind.Conditional) break;
                // A hangar only wanted for a service that is not due is passed by.
                if (order.IsDepot && order.Depot == DepotChoice.ServiceIfNeeded && !plane.Upkeep.Due(Settings, Settings.aircraftServiceDays))
                {
                    plane.Orders.Advance();
                    continue;
                }
                var airport = LandingPlaceAt(order.Tile);
                if (airport != null && (airport is Airport one ? Takes(one, plane.Type) : plane.Type.helicopter))
                {
                    hangar = order.IsDepot;
                    return airport;
                }
                plane.Orders.Advance();
            }
            hangar = false;
            return null;
        }

        /// <summary>The first of these runways nobody is on, or -1.</summary>
        private int FreeRunway(Airport airport, int[] rows, Aircraft asking)
        {
            if (airport.ClosedDays > 0) return -1;
            foreach (int row in rows)
            {
                if (!aircraft.Exists(a => a != asking && a.OnRunway && a.Runway == row && a.At.Equals(airport.Tile))) return row;
            }
            return -1;
        }

        /// <summary>The first gate nobody has taken, or -1.</summary>
        private int FreeGate(Airport airport, Aircraft asking)
        {
            for (int gate = 0; gate < airport.Type.Gates; gate++)
            {
                if (!aircraft.Exists(a => a != asking && a.Gate == gate && a.At.Equals(airport.Tile))) return gate;
            }
            return -1;
        }

        /// <summary>Moves towards a point over the ground, and says whether it got there.</summary>
        private static bool Move(Aircraft plane, float x, float y, float altitude, float speed)
        {
            float dx = x - plane.X, dy = y - plane.Y;
            float far = (float)Math.Sqrt(dx * dx + dy * dy);
            float step = speed * StepSeconds;
            float share = far <= step ? 1f : step / far;
            // Height changes over the whole leg, or straight up and down when there is no ground to cover.
            float rise = altitude - plane.Altitude;
            float climb = far <= step ? speed * 2f * StepSeconds : Math.Abs(rise) * share;
            plane.Altitude += Math.Max(-climb, Math.Min(climb, rise));
            if (far > 0.001f)
            {
                plane.HeadingX = dx / far;
                plane.HeadingY = dy / far;
            }
            plane.X += dx * share;
            plane.Y += dy * share;
            return far <= step && Math.Abs(altitude - plane.Altitude) < 0.01f;
        }

        private void StepAircraft()
        {
            for (int i = aircraft.Count - 1; i >= 0; i--)
            {
                if (aircraft[i].Crashed && (aircraft[i].Wreck -= StepSeconds) <= 0f) aircraft.RemoveAt(i);
            }
            foreach (var plane in aircraft)
            {
                if (plane.Crashed) continue;
                acting = companies[plane.Owner];
                plane.Grow(StepSeconds);
                double cost = plane.Type.runningCostPerYear * RunningFactor * (StepSeconds / (Settings.daySeconds * 365.0));
                Company.SpendRunning(VehicleKind.Aircraft, cost);
                plane.ProfitThisYear -= cost;
                if (plane.Started && plane.State != CraftState.InDepot) plane.Orders.Clock(StepSeconds);
                if (plane.State != CraftState.InDepot)
                {
                    bool airborne = plane.Phase == FlightPhase.TakingOff || plane.Phase == FlightPhase.Flying
                        || plane.Phase == FlightPhase.Holding || plane.Phase == FlightPhase.Landing;
                    // A fault is only mended in a hangar, so there is no waiting it out.
                    plane.Upkeep.Wear(StepSeconds, Settings, breakdownRandom, !airborne, !airborne,
                        Upkeep.DeclineAt(plane.AgeDays, Settings.aircraftLifeYears));
                }
                Fly(plane);
            }
        }

        private void Fly(Aircraft plane)
        {
            var airport = AirportAt(plane.At);
            var target = AircraftTarget(plane, out bool hangar);
            float speed = Math.Min(plane.Type.tilesPerSecond / Math.Max(1, Math.Min(4, Settings.planeSpeedDivisor)), OrderedSpeed(plane.Orders)) * (plane.BrokenDown ? FaultySpeed : 1f);
            if (airport == null)
            {
                FlyAtRig(plane, target, speed);
                return;
            }
            float ground = Map.TileHeight(airport.Corner);
            float x, y;

            switch (plane.Phase)
            {
                case FlightPhase.Hangar:
                    if (!plane.Started || target == null) return;
                    if (target == airport && hangar)
                    {
                        // Already where it was sent. An order to stop here has nothing left to do.
                        if (plane.HeadingToDepot.HasValue)
                        {
                            plane.HeadingToDepot = null;
                            plane.Started = false;
                        }
                        else if (plane.Orders.All.Count > 1) plane.Orders.Advance();
                        return;
                    }
                    int gate = FreeGate(airport, plane);
                    if (gate < 0) return;
                    plane.Gate = gate;
                    plane.State = CraftState.Moving;
                    plane.Phase = FlightPhase.ToGate;
                    return;

                case FlightPhase.ToGate:
                    airport.Gate(plane.Gate, out x, out y);
                    if (!Move(plane, x, y, ground, TaxiSpeed)) return;
                    plane.Phase = FlightPhase.AtGate;
                    plane.State = CraftState.AtStation;
                    plane.Arrived();
                    if (target == airport && !hangar) plane.Orders.Arrived(Settings.daySeconds);
                    return;

                case FlightPhase.AtGate:
                    if (!plane.Started || target == null) return;
                    if (target == airport)
                    {
                        if (hangar)
                        {
                            plane.State = CraftState.Moving;
                            plane.Phase = FlightPhase.ToHangar;
                            return;
                        }
                        double earned = 0;
                        RefitCraft(plane, plane.Orders.Current, airport.Cargo);
                        var plan = plane.CargoId == null ? PassengerCall(plane, plane.Orders, airport) : CargoCall(plane, plane.Orders, airport.Cargo, plane.CargoId);
                        var mail = plane.MailCapacity > 0 ? CargoCall(plane, plane.Orders, airport.Cargo, "mail") : null;
                        bool done = plane.Serve(StepSeconds, airport, Cargo, Settings, plan, ref earned, mail);
                        CraftEarns(plane, earned);
                        if (done && !plane.HeadingToDepot.HasValue && plane.Orders.MayLeave(Settings.daySeconds))
                        {
                            plane.Orders.Leaving(Settings.daySeconds);
                            plane.Orders.Advance();
                            // Into the hangar for a service or repair, and then on its way.
                            if (plane.BrokenDown || plane.Upkeep.Due(Settings, Settings.aircraftServiceDays))
                            {
                                plane.Servicing = true;
                                plane.State = CraftState.Moving;
                                plane.Phase = FlightPhase.ToHangar;
                            }
                        }
                        return;
                    }
                    if (plane.Type.helicopter)
                    {
                        plane.Gate = -1;
                        plane.At = target.Tile;
                        plane.State = CraftState.Moving;
                        plane.Phase = FlightPhase.TakingOff;
                        return;
                    }
                    int leaving = FreeRunway(airport, airport.TakeoffRows, plane);
                    if (leaving < 0) return;
                    plane.Runway = leaving;
                    plane.OnRunway = true;
                    plane.Gate = -1;
                    plane.State = CraftState.Moving;
                    plane.Phase = FlightPhase.ToRunway;
                    return;

                case FlightPhase.ToRunway:
                    airport.RunwayStart(out x, out y, plane.Runway);
                    if (Move(plane, x, y, ground, TaxiSpeed)) plane.Phase = FlightPhase.TakingOff;
                    return;

                case FlightPhase.TakingOff:
                    if (plane.Type.helicopter)
                    {
                        // Straight up from the pad it is leaving, then away.
                        if (Move(plane, plane.X, plane.Y, HelicopterAltitude, speed)) plane.Phase = FlightPhase.Flying;
                        return;
                    }
                    airport.RunwayEnd(out x, out y, plane.Runway);
                    if (!Move(plane, x, y, ground, Math.Max(TaxiSpeed, speed * 0.6f))) return;
                    plane.OnRunway = false;
                    if (target != null) plane.At = target.Tile;
                    plane.Phase = FlightPhase.Flying;
                    return;

                case FlightPhase.Flying:
                case FlightPhase.Holding:
                    // Orders can change in the air.
                    if (target != null && target != airport)
                    {
                        plane.At = target.Tile;
                        plane.Phase = FlightPhase.Flying;
                        return;
                    }
                    float altitude = plane.Type.helicopter ? HelicopterAltitude : PlaneAltitude;
                    if (plane.Type.helicopter) airport.Gate(0, out x, out y);
                    else
                    {
                        airport.RunwayStart(out x, out y);
                        x -= ApproachLength;
                    }
                    if (plane.Phase == FlightPhase.Flying)
                    {
                        if (!Move(plane, x, y, altitude, speed)) return;
                        plane.Phase = FlightPhase.Holding;
                        plane.Circle = 0f;
                    }
                    int free = FreeGate(airport, plane);
                    int landing = plane.Type.helicopter ? 0 : FreeRunway(airport, airport.LandingRows, plane);
                    // Nothing comes down at a closed airport. It circles until the airport opens or the orders change.
                    if (!airport.Closed && free >= 0 && landing >= 0)
                    {
                        plane.Runway = landing;
                        plane.Gate = free;
                        plane.OnRunway = !plane.Type.helicopter;
                        plane.Phase = FlightPhase.Landing;
                        return;
                    }
                    plane.Circle += speed * 0.5f * StepSeconds / HoldingRadius;
                    Move(plane, x + HoldingRadius * (float)DeterministicMath.Sin(plane.Circle),
                        y + HoldingRadius * (1f - (float)DeterministicMath.Cos(plane.Circle)), altitude, speed);
                    return;

                case FlightPhase.Landing:
                    if (plane.Type.helicopter) airport.Gate(plane.Gate, out x, out y);
                    else airport.RunwayStart(out x, out y, plane.Runway);
                    if (!Move(plane, x, y, ground, plane.Type.helicopter ? speed : Math.Max(TaxiSpeed, speed * 0.6f))) return;
                    if (plane.Type.helicopter)
                    {
                        plane.Phase = FlightPhase.ToGate;
                        return;
                    }
                    if (Crashes(plane, airport)) Crash(plane, airport);
                    else plane.Phase = FlightPhase.Rolling;
                    return;

                case FlightPhase.Rolling:
                    airport.RunwayEnd(out x, out y, plane.Runway);
                    if (!Move(plane, x, y, ground, Math.Max(TaxiSpeed, speed * 0.4f))) return;
                    plane.OnRunway = false;
                    plane.Phase = FlightPhase.ToGate;
                    return;

                case FlightPhase.ToHangar:
                    airport.Hangar(out x, out y);
                    if (!Move(plane, x, y, ground, TaxiSpeed)) return;
                    bool stop = plane.HeadingToDepot.HasValue;
                    Park(plane, airport);
                    if (stop)
                    {
                        plane.HeadingToDepot = null;
                        // One called in to be replaced carries on; one the player sent in stops.
                        plane.Started = plane.Servicing;
                        plane.Upkeep.NewlyParked = !plane.Started;
                        plane.Servicing = false;
                    }
                    else if (plane.Servicing) plane.Servicing = false;
                    else
                    {
                        if (plane.Orders.Current?.Depot == DepotChoice.Stop)
                        {
                            plane.Started = false;
                            plane.Upkeep.NewlyParked = true;
                        }
                        else if (plane.Orders.Current?.Depot == DepotChoice.Unbunch)
                        {
                            plane.Started = false;
                            plane.Orders.StartUnbunching();
                        }
                        RefitCraft(plane, plane.Orders.Current, null);
                        plane.Orders.Arrived(Settings.daySeconds);
                        plane.Orders.Leaving(Settings.daySeconds);
                        plane.Orders.Advance();
                    }
                    CraftInDepot(plane);
                    return;
            }
        }
    }
}
