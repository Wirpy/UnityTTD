using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    // What each part of the game puts in a save, and how it takes it back. It is all in this one
    // file. A test fails when a class gains a field that is not listed as saved or worked out.

    public partial class Simulation
    {
        internal SaveNode ToSave(bool withMap = true)
        {
            var node = new SaveNode();
            node.Set("rules", RulesVersion);
            node.Set("settings", SaveFields.Write(Settings));
            node.Set("content", SaveFields.Write(Cargo.Content));
            if (withMap) node.Set("map", Map.ToSave());
            node.Set("calendar", Calendar.ToSave());
            node.Set("company", companies[0].ToSave());
            node.SetNodes("otherCompanies", companies.GetRange(1, companies.Count - 1), c => c.ToSave());
            node.Set("nextVehicleId", nextVehicleId);
            node.SetNodes("towns", Towns, t => t.ToSave());
            var townList = new List<Town>(Towns);

            // Stops and platforms that are one station share their people and rating.
            var groups = new List<Station>();
            foreach (var station in Stations) groups.Add(station);
            node.SetNodes("stations", groups, s => s.QueueToSave());
            SaveNode Part(Station s)
            {
                var part = new SaveNode();
                part.Set("town", townList.IndexOf(s.Town));
                part.Set("tile", s.Tile);
                part.Set("owner", s.Owner);
                part.Set("station", groups.FindIndex(s.SameStationAs));
                return part;
            }
            node.SetNodes("busStops", stops, Part);
            var cargoStations = new List<CargoStation>(Cargo.Stations);
            node.SetNodes("railStations", railStations, s =>
            {
                var part = Part(s);
                part.Set("cargo", cargoStations.IndexOf(s.Cargo));
                s.PlatformsToSave(part);
                return part;
            });

            node.SetNodes("townRoads", townRoads, pair =>
            {
                var road = new SaveNode();
                road.Set("tile", pair.Key);
                road.Set("town", townList.IndexOf(pair.Value));
                return road;
            });
            node.Set("growthRandom", unchecked((long)growth.State));
            node.Set("landscapeRandom", unchecked((long)landscape.State));

            node.Set("cargo", Cargo.ToSave());
            node.SetList("truckStops", truckStops, s => (object)(long)cargoStations.IndexOf(s.Cargo));
            node.SetList("truckStopOwners", truckStops, s => (object)(long)s.Owner);

            node.SetTiles("roadDepots", roadDepots);
            node.SetNodes("railDepots", depots, pair =>
            {
                var depot = new SaveNode();
                depot.Set("tile", pair.Key);
                depot.Set("door", pair.Value.ToString());
                return depot;
            });
            node.SetNodes("signals", signals, pair =>
            {
                var signal = new SaveNode();
                signal.Set("tile", pair.Key);
                signal.Set("facing", pair.Value.Facing.ToString());
                signal.Set("oneWay", pair.Value.OneWay);
                signal.Set("type", pair.Value.Type.ToString());
                signal.Set("semaphore", pair.Value.Semaphore);
                return signal;
            });
            node.SetNodes("secondSignals", secondSignals, pair =>
            {
                var signal = new SaveNode();
                signal.Set("tile", pair.Key);
                signal.Set("facing", pair.Value.Facing.ToString());
                signal.Set("oneWay", pair.Value.OneWay);
                signal.Set("type", pair.Value.Type.ToString());
                signal.Set("semaphore", pair.Value.Semaphore);
                return signal;
            });

            node.SetTiles("signalledSpans", signalledSpans);
            node.SetTiles("semaphoreSpans", semaphoreSpans);
            node.SetTiles("railWaypoints", railWaypoints);
            node.SetTiles("roadWaypoints", roadWaypoints);
            ScriptsToSave(node);
            node.SetNodes("buses", buses, bus =>
            {
                var saved = new SaveNode();
                bus.ToSave(saved);
                saved.Set("model", bus.Type.name);
                return saved;
            });
            node.SetNodes("trucks", trucks, truck =>
            {
                var saved = new SaveNode();
                saved.Set("cargo", truck.CargoId);
                truck.ToSave(saved);
                saved.Set("model", truck.Type.name);
                return saved;
            });
            SaveTransport(node, Part);
            node.SetNodes("curves", curves, c => c.ToSave());
            var spanList = new List<Span>(Map.Spans);
            node.SetNodes("trains", trains, t => t.ToSave(spanList));
            node.SetNodes("looseWagons", loose, pair =>
            {
                var saved = new SaveNode();
                saved.Set("tile", pair.Key);
                saved.SetNodes("wagons", pair.Value, w => w.ToSave());
                return saved;
            });

            node.SetNodes("signs", signs, sign =>
            {
                var saved = new SaveNode();
                saved.Set("id", sign.Id);
                saved.Set("owner", sign.Owner);
                saved.Set("tile", sign.Tile);
                saved.Set("text", sign.Text);
                return saved;
            });
            node.SetTiles("lowLand", lowLand);
            node.Set("untilFlood", untilFlood);
            node.Set("wantedIndustries", wantedIndustries);
            node.Set("builderRandom", unchecked((long)builder.State));
            node.Set("breakdownRandom", unchecked((long)breakdownRandom.State));
            ManagementToSave(node);
            node.Set("rivalRandom", unchecked((long)rivalRandom.State));
            node.Set("nextRivalDay", nextRivalDay);
            node.SetNodes("rivalPlans", rivalPlans, plan => plan.ToSave());
            node.Set("routingRandom", unchecked((long)routingRandom.State));
            node.Set("economy", Economy.ToSave());
            node.SetList("goalStates", goalStates, state => (object)(long)state);
            node.SetNodes("roadWorks", Map.roadWorks, pair =>
            {
                var saved = new SaveNode();
                saved.Set("tile", pair.Key);
                saved.Set("days", pair.Value);
                return saved;
            });
            SubmarinesToSave(node);
            FiguresToSave(node);
            node.Set("daysToDisaster", daysToDisaster);
            node.Set("disasterRandom", unchecked((long)disasterRandom.State));
            return node;
        }

        private void SubmarinesToSave(SaveNode node) => node.SetNodes("submarines", submarines, boat =>
        {
            var saved = new SaveNode();
            saved.Set("from", boat.From);
            saved.Set("to", boat.To);
            saved.Set("progress", boat.Progress);
            saved.Set("headingX", boat.HeadingX);
            saved.Set("headingY", boat.HeadingY);
            saved.Set("daysLeft", boat.DaysLeft);
            saved.Set("big", boat.Big);
            return saved;
        });

        private void SubmarinesFromSave(SaveNode node)
        {
            foreach (var saved in node.GetNodes("submarines"))
            {
                submarines.Add(new Submarine
                {
                    From = saved.GetTile("from"),
                    To = saved.GetTile("to"),
                    Progress = saved.GetFloat("progress"),
                    HeadingX = saved.GetInt("headingX"),
                    HeadingY = saved.GetInt("headingY"),
                    DaysLeft = saved.GetFloat("daysLeft"),
                    Big = saved.GetBool("big"),
                });
            }
        }

        internal static Simulation FromSave(SaveNode node) => new Simulation(node, null);

        /// <summary>
        /// A copy to try things out on, sharing nothing with this game that can change. Far quicker
        /// than saving and loading: the map is copied as it is, and the rest is never written out.
        /// </summary>
        public Simulation Copy() => Snapshot()();

        /// <summary>
        /// The two halves of <see cref="Copy"/>. This one reads the game, and must run where the
        /// game does. What it returns makes the copy, and can be run on another thread. The map of
        /// a copy that is finished with can be given back, to be written over.
        /// </summary>
        public Func<Simulation> Snapshot(GameMap spare = null)
        {
            var node = ToSave(false);
            var map = Map.Copy(spare);
            return () => new Simulation(node, map);
        }

        private static EngineType[] WithNewEngines(EngineType[] saved)
        {
            var engines = new List<EngineType>(saved);
            foreach (var current in EngineType.Defaults())
            {
                var old = engines.Find(e => e.name == current.name);
                if (old != null)
                {
                    old.power = current.power;
                    old.weight = current.weight;
                }
                else if (current.railType != RailType.Rail) engines.Add(current);
            }
            return engines.ToArray();
        }

        /// <summary>A way to start a vehicle from, which its own restore then replaces.</summary>
        private static List<TileCoord> Path(SaveNode saved) => saved.GetTiles(saved.Has("path") ? "path" : "route");

        private Simulation(SaveNode node, GameMap map)
        {
            Settings = SaveFields.Read<GameSettings>(node.GetNode("settings"));
            if (!node.Has("rules")) CorrectPrices(Settings);
            // A save from before there were kinds of rail lists the engines without their weight or power.
            if (map == null && !node.GetNode("map").Has("railTypes")) Settings.engines = WithNewEngines(Settings.engines);
            Settings.ships = CraftType.UpToDate(Settings.ships, CraftType.Ships());
            Settings.planes = CraftType.UpToDate(Settings.planes, CraftType.Planes());
            AddModelFigures(Settings);
            Map = map ?? GameMap.FromSave(node.GetNode("map"));
            Calendar = new Calendar(Settings.startYear, Settings.daySeconds);
            Calendar.Restore(node.GetNode("calendar"));
            Map.BuildYear = Calendar.Date.Year;
            acting = new Company(0);
            acting.Restore(node.GetNode("company"));
            companies.Add(acting);
            foreach (var saved in node.GetNodes("otherCompanies"))
            {
                var company = new Company(0) { Id = companies.Count };
                company.Restore(saved);
                companies.Add(company);
            }

            var towns = new List<Town>();
            foreach (var saved in node.GetNodes("towns")) towns.Add(Town.FromSave(saved));
            Towns = towns;

            // The first part of each station brings its people and rating; later ones join it.
            var queues = new List<SaveNode>(node.GetNodes("stations"));
            var firstParts = new Dictionary<int, Station>();
            void Restore(Station part, SaveNode saved)
            {
                int group = saved.GetInt("station");
                if (firstParts.TryGetValue(group, out var first)) part.Join(first);
                else
                {
                    part.RestoreQueue(queues[group]);
                    firstParts.Add(group, part);
                }
            }
            foreach (var saved in node.GetNodes("busStops"))
            {
                var stop = new BusStop(towns[saved.GetInt("town")], saved.GetTile("tile"));
                stop.Owner = saved.GetInt("owner");
                Restore(stop, saved);
                stops.Add(stop);
            }
            foreach (var saved in node.GetNodes("railStations"))
            {
                var station = new RailStation(towns[saved.GetInt("town")], saved.GetTile("tile"));
                station.RestorePlatforms(saved);
                station.Owner = saved.GetInt("owner");
                Restore(station, saved);
                railStations.Add(station);
            }

            var content = SaveFields.Read<Content>(node.GetNode("content"));
            if (!node.Has("rules") && Settings.climate == "temperate") CorrectIndustries(content);
            Cargo = new CargoNetwork(content, HousesNear, Settings) { OriginalChanges = IndustryChangesAMonth, RatingBonus = TruckStopBonus };
            Cargo.Restore(node.GetNode("cargo"));
            ListenForSupplies();
            ConnectHeadquarters();
            foreach (var index in node.GetList("truckStops"))
            {
                truckStops.Add(new TruckStop(Cargo.Stations[Convert.ToInt32(index)]));
            }
            int rail = 0;
            foreach (var saved in node.GetNodes("railStations"))
            {
                var station = railStations[rail++];
                if (saved.Has("cargo")) station.Cargo = Cargo.Stations[saved.GetInt("cargo")];
                else
                {
                    // A save from before trains carried cargo.
                    station.Cargo = Cargo.AddStation(station.Tile, Settings.stationCatchmentTiles);
                    foreach (var tile in station.Tiles) station.Cargo.Cover(tile);
                }
            }
            var stopOwners = node.GetList("truckStopOwners");
            for (int i = 0; i < stopOwners.Count; i++) truckStops[i].Owner = Convert.ToInt32(stopOwners[i]);

            RestoreTransport(node, towns, Restore);
            roadDepots.AddRange(node.GetTiles("roadDepots"));
            foreach (var saved in node.GetNodes("railDepots")) depots.Add(saved.GetTile("tile"), saved.GetEnum<Side>("door"));
            foreach (var saved in node.GetNodes("signals"))
            {
                signals.Add(saved.GetTile("tile"), new Signal(saved.GetEnum<Side>("facing"), saved.GetBool("oneWay"),
                    saved.GetEnum("type", SignalType.Path), saved.GetBool("semaphore")));
            }
            if (node.Has("secondSignals"))
            {
            foreach (var saved in node.GetNodes("secondSignals"))
            {
                secondSignals.Add(saved.GetTile("tile"), new Signal(saved.GetEnum<Side>("facing"), saved.GetBool("oneWay"),
                    saved.GetEnum("type", SignalType.Path), saved.GetBool("semaphore")));
            }
            }

            if (node.Has("signalledSpans")) signalledSpans.AddRange(node.GetTiles("signalledSpans"));
            if (node.Has("semaphoreSpans")) semaphoreSpans.AddRange(node.GetTiles("semaphoreSpans"));
            if (node.Has("railWaypoints")) railWaypoints.AddRange(node.GetTiles("railWaypoints"));
            if (node.Has("roadWaypoints")) roadWaypoints.AddRange(node.GetTiles("roadWaypoints"));
            foreach (var saved in node.GetNodes("curves")) curves.Add(TrackCurve.FromSave(saved));
            curveNodes = null;

            foreach (var saved in node.GetNodes("buses"))
            {
                var bus = new Bus(Path(saved), StopAt);
                if (!saved.Has("orders"))
                {
                    // A save from before buses had orders went back and forth between two stops.
                    bus.Orders.Add(new Order(stops[saved.GetInt("from")].Tile));
                    bus.Orders.Add(new Order(stops[saved.GetInt("to")].Tile));
                }
                bus.Restore(saved);
                // A save from before there was a choice has the first of each.
                bus.Type = RoadType(saved.GetString("model")) ?? SameShape("", 1);
                Connect(bus);
                buses.Add(bus);
            }
            foreach (var saved in node.GetNodes("trucks"))
            {
                var truck = new Truck(Path(saved), saved.GetString("cargo"), Cargo, 0);
                if (!saved.Has("orders"))
                {
                    var from = truckStops[saved.GetInt("from")];
                    truck.Orders.Add(new Order(from.Tile) { FullLoad = saved.GetBool("fullLoad") });
                    truck.Orders.Add(new Order(truckStops[saved.GetInt("to")].Tile));
                }
                truck.Restore(saved);
                truck.Type = RoadType(saved.GetString("model")) ?? SameShape(truck.CargoId, 1);
                Connect(truck);
                trucks.Add(truck);
            }
            foreach (var saved in node.GetNodes("trains"))
            {
                var train = Train.FromSave(saved, Settings, Map);
                // A save from before trains had ids numbers them in order.
                if (train.Id == 0) train.Id = trains.Count + 1;
                trains.Add(train);
            }
            foreach (var saved in node.GetNodes("looseWagons"))
            {
                var vehicles = new List<Wagon>();
                foreach (var wagon in saved.GetNodes("wagons")) vehicles.Add(Wagon.FromSave(wagon, Settings, 0, 0f));
                loose.Add(saved.GetTile("tile"), vehicles);
            }
            nextVehicleId = node.GetInt("nextVehicleId", trains.Count + 1);
            // A save from before road vehicles had ids numbers them after the trains.
            foreach (var vehicle in RoadVehicles)
            {
                if (vehicle.Id == 0) vehicle.Id = nextVehicleId++;
            }

            if (node.Has("lowLand"))
            {
                foreach (var tile in node.GetTiles("lowLand")) lowLand.Add(tile);
            }
            untilFlood = node.GetFloat("untilFlood");
            foreach (var saved in node.GetNodes("signs")) signs.Add(new Sign(saved.GetInt("id"), saved.GetTile("tile"), saved.GetString("text")) { Owner = saved.GetInt("owner") });
            wantedIndustries = node.GetFloat("wantedIndustries", Cargo.Industries.Count);
            builder = new GameRandom(0) { State = unchecked((ulong)node.GetLong("builderRandom")) };
            breakdownRandom = new GameRandom(0) { State = unchecked((ulong)node.GetLong("breakdownRandom")) };
            // A save from before these has neither, and starts them as a new game would.
            StartEconomy();
            if (node.Has("economy")) Economy.Restore(node.GetNode("economy"));
            StartDisasters();
            StartGoals();
            // The companies themselves were restored above.
            rivalRandom = new GameRandom(0) { State = unchecked((ulong)node.GetLong("rivalRandom")) };
            foreach (var saved in node.GetNodes("rivalPlans")) rivalPlans.Add(RivalAttempt.FromSave(saved));
            if (node.Has("nextRivalDay")) nextRivalDay = node.GetLong("nextRivalDay");
            else ScheduleRival();
            routingRandom = new GameRandom(unchecked(Settings.seed * 149 + 31));
            if (node.Has("routingRandom")) routingRandom.State = unchecked((ulong)node.GetLong("routingRandom"));
            var states = node.GetList("goalStates");
            for (int i = 0; i < goalStates.Length && i < states.Count; i++) goalStates[i] = (GoalState)Convert.ToInt32(states[i]);
            if (node.Has("disasterRandom"))
            {
                daysToDisaster = node.GetInt("daysToDisaster");
                disasterRandom.State = unchecked((ulong)node.GetLong("disasterRandom"));
            }
            foreach (var saved in node.GetNodes("roadWorks")) Map.roadWorks[saved.GetTile("tile")] = saved.GetInt("days");
            SubmarinesFromSave(node);
            UpdateHousesInReach();
            RestoreFigures(node);
            RestoreTowns(node);
            landscape = LandscapeRandom(Settings.seed);
            if (node.Has("landscapeRandom")) landscape.State = unchecked((ulong)node.GetLong("landscapeRandom"));
            RestoreManagement(node);
            RestoreScripts(node);
        }

        /// <summary>A save from before towns grew gets the streets and dice of a new game.</summary>
        private void RestoreTowns(SaveNode node)
        {
            growth = GrowthRandom(Settings.seed);
            if (node.Has("townRoads"))
            {
                foreach (var saved in node.GetNodes("townRoads")) townRoads.Add(saved.GetTile("tile"), Towns[saved.GetInt("town")]);
                growth.State = unchecked((ulong)node.GetLong("growthRandom"));
            }
            else
            {
                MarkTownStreets();
                foreach (var town in Towns) DecideGrowth(town);
            }
        }
    }

    public partial class Economy
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("prices", PriceFactor);
            node.Set("payments", PaymentFactor);
            node.Set("fluct", fluct);
            node.Set("random", unchecked((long)random.State));
            return node;
        }

        internal void Restore(SaveNode node)
        {
            PriceFactor = node.GetDouble("prices");
            PaymentFactor = node.GetDouble("payments");
            fluct = node.GetInt("fluct");
            random.State = unchecked((ulong)node.GetLong("random"));
        }
    }

    public partial class GameMap
    {
        /// <summary>
        /// One byte for each tile. The tile types are listed by name and the bytes point into
        /// that list, so that new types can be added anywhere.
        /// </summary>
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("size", Width);
            node.Set("rows", Height);
            node.SetList("tileTypes", Enum.GetNames(typeof(TileType)), name => (object)name);
            var kinds = new List<TileType>((TileType[])Enum.GetValues(typeof(TileType)));
            var types = new byte[tiles.Length];
            var pieces = new byte[tiles.Length];
            for (int i = 0; i < tiles.Length; i++)
            {
                types[i] = (byte)kinds.IndexOf(tiles[i]);
                pieces[i] = (byte)track[i];
            }
            node.Set("tiles", types);
            node.Set("tram", Array.ConvertAll(tram, there => there ? (byte)1 : (byte)0));
            node.Set("canal", Array.ConvertAll(canal, there => there ? (byte)1 : (byte)0));
            node.Set("owner", owner);
            node.Set("roadOwner", roadOwner);
            node.Set("tramOwner", tramOwner);
            node.Set("cover", cover);
            node.SetNodes("species", species, pair =>
            {
                var saved = new SaveNode();
                saved.Set("tile", pair.Key);
                saved.Set("kind", pair.Value);
                return saved;
            });
            node.SetNodes("saplings", saplings, pair =>
            {
                var saved = new SaveNode();
                saved.Set("tile", pair.Key);
                saved.Set("months", pair.Value);
                return saved;
            });
            node.Set("track", pieces);
            node.Set("railTypes", (byte[])railTypes.Clone());
            node.SetNodes("bays", bays, pair =>
            {
                var saved = new SaveNode();
                saved.Set("tile", pair.Key);
                saved.Set("door", pair.Value.ToString());
                return saved;
            });
            node.SetNodes("oneWay", oneWay, pair =>
            {
                var saved = new SaveNode();
                saved.Set("tile", pair.Key);
                saved.Set("way", pair.Value.ToString());
                return saved;
            });

            // One byte for each corner.
            var corners = new byte[heights.Length];
            for (int i = 0; i < heights.Length; i++) corners[i] = heights[i];
            node.Set("heights", corners);

            node.SetNodes("spans", spans, span =>
            {
                var saved = new SaveNode();
                saved.Set("a", span.A);
                saved.Set("b", span.B);
                saved.Set("tunnel", span.Tunnel);
                saved.Set("road", span.Road);
                saved.Set("water", span.Water);
                saved.Set("level", span.Level);
                if (!span.Tunnel) saved.Set("bridge", span.Bridge.ToString());
                return saved;
            });
            if (HasFreeTrack)
            {
                node.SetNodes("freeTrack", FreeTracks, free =>
                {
                    var saved = new SaveNode();
                    saved.Set("tile", free.Tile);
                    saved.Set("piece", (int)free.Piece);
                    saved.Set("heightA", free.HeightA);
                    saved.Set("heightB", free.HeightB);
                    saved.Set("rail", free.RailType.ToString());
                    saved.Set("owner", free.Owner);
                    if (free.Signal is Signal signal)
                    {
                        saved.Set("facing", signal.Facing.ToString());
                        saved.Set("oneWay", signal.OneWay);
                        saved.Set("signal", signal.Type.ToString());
                        saved.Set("semaphore", signal.Semaphore);
                    }
                    return saved;
                });
            }
            if (HasFreeRoads)
            {
                node.SetNodes("freeRoad", FreeRoads, free =>
                {
                    var saved = new SaveNode();
                    saved.Set("tile", free.Tile);
                    saved.Set("piece", (int)free.Piece);
                    saved.Set("heightA", free.HeightA);
                    saved.Set("heightB", free.HeightB);
                    saved.Set("owner", free.Owner);
                    saved.Set("tram", free.Tram);
                    saved.Set("tramOwner", free.TramOwner);
                    return saved;
                });
            }
            var years = new SortedDictionary<int, List<TileCoord>>();
            foreach (var pair in houseYears)
            {
                if (!years.TryGetValue(pair.Value, out var tiles)) years.Add(pair.Value, tiles = new List<TileCoord>());
                tiles.Add(new TileCoord(pair.Key % Width, pair.Key / Width));
            }
            node.SetNodes("houseYears", years, pair =>
            {
                var saved = new SaveNode();
                saved.Set("year", pair.Key);
                saved.SetTiles("tiles", pair.Value);
                return saved;
            });
            node.SetTiles("foundations", foundations);
            foreach (var side in Track.Sides)
            {
                var climbing = new List<TileCoord>();
                foreach (var pair in ramps)
                {
                    if (pair.Value == side) climbing.Add(pair.Key);
                }
                node.SetTiles("ramps" + side, climbing);
            }
            node.SetNodes("buildings", Buildings, building =>
            {
                var saved = new SaveNode();
                saved.Set("tile", building.Tile);
                saved.Set("kind", building.Kind.ToString());
                saved.Set("width", building.Width);
                saved.Set("depth", building.Depth);
                saved.Set("age", building.Age);
                saved.Set("rebuilt", building.Rebuilt);
                return saved;
            });
            return node;
        }

        internal static GameMap FromSave(SaveNode node)
        {
            // Maps saved before the sides could differ are square.
            var map = new GameMap(node.GetInt("size"), node.GetInt("rows", node.GetInt("size")));
            var names = node.GetList("tileTypes");
            var types = node.GetBytes("tiles");
            var pieces = node.GetBytes("track");
            if (types.Length != map.tiles.Length || pieces.Length != map.track.Length) throw new FormatException("The map is incomplete.");
            for (int i = 0; i < types.Length; i++)
            {
                map.tiles[i] = (TileType)Enum.Parse(typeof(TileType), (string)names[types[i]]);
                map.track[i] = (TrackPieces)pieces[i];
                if (map.tiles[i] == TileType.House) map.houseTiles.Add(i);
                if (map.track[i] != TrackPieces.None) map.trackTiles.Add(i);
            }

            var kindsOfRail = node.GetBytes("railTypes");
            if (kindsOfRail != null)
            {
                if (kindsOfRail.Length != map.railTypes.Length) throw new FormatException("The map is incomplete.");
                Array.Copy(kindsOfRail, map.railTypes, kindsOfRail.Length);
            }
            foreach (var saved in node.GetNodes("bays")) map.SetBay(saved.GetTile("tile"), saved.GetEnum<Side>("door"));
            if (node.Has("oneWay"))
            {
                foreach (var saved in node.GetNodes("oneWay")) map.SetOneWay(saved.GetTile("tile"), saved.GetEnum<Side>("way"));
            }
            // A save from before there were companies to tell apart: all that was built is the first one's.
            var owners = node.GetBytes("owner");
            var roadOwners = node.GetBytes("roadOwner");
            for (int i = 0; i < map.tiles.Length; i++)
            {
                if (owners != null) map.owner[i] = owners[i];
                else if (map.track[i] != TrackPieces.None || map.tiles[i] == TileType.RoadDepot || map.tiles[i] == TileType.RailDepot) map.owner[i] = 1;
                if (roadOwners != null) map.roadOwner[i] = roadOwners[i];
            }
            var rails = node.GetBytes("tram");
            var dug = node.GetBytes("canal");
            var tramOwners = node.GetBytes("tramOwner");
            for (int i = 0; i < map.tiles.Length; i++)
            {
                map.tram[i] = rails != null && rails[i] != 0;
                map.canal[i] = dug != null && dug[i] != 0;
                if (tramOwners != null) map.tramOwner[i] = tramOwners[i];
            }

            var ground = node.GetBytes("cover");
            if (ground != null) Array.Copy(ground, map.cover, map.cover.Length);
            if (node.Has("species")) foreach (var saved in node.GetNodes("species")) map.SetSpecies(saved.GetTile("tile"), saved.GetInt("kind"));
            foreach (var saved in node.GetNodes("saplings")) map.saplings[saved.GetTile("tile")] = saved.GetInt("months");

            // A save from before there were hills has neither, and is flat.
            var corners = node.GetBytes("heights");
            if (corners != null)
            {
                if (corners.Length != map.heights.Length) throw new FormatException("The map is incomplete.");
                for (int i = 0; i < corners.Length; i++) map.heights[i] = corners[i];
            }
            foreach (var saved in node.GetNodes("spans"))
            {
                map.AddSpan(new Span(saved.GetTile("a"), saved.GetTile("b"), saved.GetBool("tunnel"), saved.GetBool("road"), saved.GetInt("level"),
                    // Bridges saved before there were kinds never slowed anyone, so they stay fast.
                    saved.GetEnum("bridge", saved.GetBool("tunnel") ? BridgeKind.Wooden : BridgeKind.FastCantilever), saved.GetBool("water")));
            }
            foreach (var saved in node.GetNodes("freeTrack"))
            {
                var free = new FreeTrack(saved.GetTile("tile"), (TrackPieces)saved.GetInt("piece"), saved.GetInt("heightA"), saved.GetInt("heightB"),
                    saved.GetEnum("rail", RailType.Rail), saved.GetInt("owner"));
                if (saved.Has("signal"))
                {
                    free.Signal = new Signal(saved.GetEnum<Side>("facing"), saved.GetBool("oneWay"), saved.GetEnum("signal", SignalType.Path), saved.GetBool("semaphore"));
                }
                map.AddFreeTrack(free);
            }
            foreach (var saved in node.GetNodes("freeRoad"))
            {
                map.AddFreeRoad(new FreeRoad(saved.GetTile("tile"), (TrackPieces)saved.GetInt("piece"), saved.GetInt("heightA"), saved.GetInt("heightB"), saved.GetInt("owner"))
                {
                    Tram = saved.GetBool("tram"),
                    TramOwner = saved.GetInt("tramOwner"),
                });
            }
            foreach (var saved in node.GetNodes("houseYears"))
            {
                int year = saved.GetInt("year");
                foreach (var tile in saved.GetTiles("tiles")) map.houseYears[tile.Y * map.Width + tile.X] = year;
            }
            foreach (var tile in node.GetTiles("foundations")) map.SetFoundation(tile, true);
            foreach (var side in Track.Sides)
            {
                foreach (var tile in node.GetTiles("ramps" + side)) map.SetRamp(tile, side);
            }
            foreach (var saved in node.GetNodes("buildings"))
            {
                var building = new Building(saved.GetTile("tile"), saved.GetEnum<BuildingKind>("kind"),
                    saved.GetInt("width", 1), saved.GetInt("depth", 1), saved.GetFloat("age")) { Rebuilt = saved.GetInt("rebuilt") };
                foreach (var tile in TilesOf(building)) map.buildings[tile.Y * map.Width + tile.X] = building;
                map.buildingCorners.Add(building.Tile.Y * map.Width + building.Tile.X);
            }
            return map;
        }
    }

    public partial class TrackCurve
    {
        /// <summary>The legs follow from how the curve was planned; which pieces it laid do not.</summary>
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("start", Legs[0].Tile);
            node.Set("heading", Heading.ToString());
            node.Set("left", Left);
            node.Set("size", Size);
            if (SBend) node.Set("sBend", true);
            node.SetNodes("added", Added, pair =>
            {
                var saved = new SaveNode();
                saved.Set("tile", pair.Item1);
                saved.Set("piece", (long)pair.Item2);
                return saved;
            });
            return node;
        }

        internal static TrackCurve FromSave(SaveNode node)
        {
            TileCoord start = node.GetTile("start");
            var heading = node.GetEnum<Side>("heading");
            var curve = node.GetBool("sBend") ? PlanSBend(start, heading, node.GetBool("left"), node.GetInt("size"))
                : Plan(start, heading, node.GetBool("left"), node.GetInt("size"));
            foreach (var saved in node.GetNodes("added")) curve.Added.Add((saved.GetTile("tile"), (TrackPieces)saved.GetInt("piece")));
            return curve;
        }
    }

    public partial class Town
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("name", Name);
            node.Set("centre", Centre);
            node.Set("houses", Houses);
            node.Set("city", City);
            node.Set("layout", Layout.ToString());
            node.Set("rating", Rating);
            node.SetList("otherRatings", new ArraySegment<int>(ratings, 1, ratings.Length - 1), r => (object)(long)r);
            node.Set("growing", Growing);
            node.SetList("statues", statues, s => (object)s);
            node.SetList("unwanted", unwanted, m => (object)(long)m);
            node.Set("fundedMonths", FundedMonths);
            node.Set("roadWorkMonths", RoadWorkMonths);
            node.Set("exclusiveMonths", ExclusiveMonths);
            node.Set("exclusiveCompany", ExclusiveCompany);
            node.Set("progress", Progress);
            node.Set("rebuildIn", RebuildIn);
            node.Set("figures", Figures.ToSave());
            node.SetNodes("supplied", Supplied, pair =>
            {
                var saved = new SaveNode();
                saved.Set("cargo", pair.Key);
                saved.Set("month", pair.Value);
                return saved;
            });
            return node;
        }

        internal static Town FromSave(SaveNode node)
        {
            var town = new Town(node.GetString("name"), node.GetTile("centre"))
            {
                Houses = node.GetInt("houses"),
                City = node.GetBool("city"),
                Layout = node.GetEnum("layout", RoadLayout.BetterRoads),
                Rating = node.GetInt("rating", InitialRating),
                Growing = node.GetBool("growing"),
                FundedMonths = node.GetInt("fundedMonths"),
                RoadWorkMonths = node.GetInt("roadWorkMonths"),
                Progress = node.GetFloat("progress"),
                RebuildIn = node.GetFloat("rebuildIn", 10f),
            };
            town.GrantExclusive(node.GetInt("exclusiveCompany"), node.GetInt("exclusiveMonths"));
            var others = node.GetList("otherRatings");
            for (int i = 0; i < others.Count && i + 1 < town.ratings.Length; i++) town.ratings[i + 1] = Convert.ToInt32(others[i]);
            var built = node.GetList("statues");
            for (int i = 0; i < built.Count && i < town.statues.Length; i++) town.statues[i] = (bool)built[i];
            var shunned = node.GetList("unwanted");
            for (int i = 0; i < shunned.Count && i < town.unwanted.Length; i++) town.unwanted[i] = Convert.ToInt32(shunned[i]);
            town.Figures.Restore(node.GetNode("figures"));
            foreach (var saved in node.GetNodes("supplied")) town.Supplied[saved.GetString("cargo")] = saved.GetInt("month");
            return town;
        }
    }

    public partial class Calendar
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("date", Date.Ticks);
            node.Set("stepsToday", stepsToday);
            node.Set("economy", EconomyDate.Ticks);
            node.Set("carry", carry);
            return node;
        }

        internal void Restore(SaveNode node)
        {
            Date = new DateTime(node.GetLong("date"));
            stepsToday = node.GetInt("stepsToday");
            // Saves from before there were two dates have the one.
            EconomyDate = node.Has("economy") ? new DateTime(node.GetLong("economy")) : Date;
            carry = node.Has("carry") ? node.GetInt("carry") : 0;
        }
    }

    public partial class Company
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("name", Name);
            node.Set("foundedAs", FoundedAs);
            node.Set("manager", Manager);
            if (face >= 0) node.Set("face", face);
            if (secondColour.HasValue) node.Set("secondColour", secondColour.Value.ToString());
            LiveriesToSave(node);
            node.Set("money", Money);
            node.Set("loan", Loan);
            node.Set("totalEarned", TotalEarned);
            node.Set("totalSpent", TotalSpent);
            node.Set("computer", Computer);
            node.Set("closed", Closed);
            node.Set("monthsInTrouble", MonthsInTrouble);
            node.Set("colour", Colour.ToString());
            if (Headquarters.HasValue) node.Set("headquarters", Headquarters.Value);
            node.Set("headquartersLevel", HeadquartersLevel);
            node.SetNodes("years", years, y => y.ToSave());
            ManagementToSave(node);
            return node;
        }

        internal void Restore(SaveNode node)
        {
            Name = node.GetString("name", Name);
            FoundedAs = node.GetString("foundedAs", Name);
            Manager = node.GetString("manager", "");
            face = node.Has("face") ? node.GetInt("face") : -1;
            secondColour = node.Has("secondColour") ? node.GetEnum("secondColour", CompanyColour.DarkBlue) : (CompanyColour?)null;
            LiveriesFromSave(node);
            Money = node.GetDouble("money");
            Loan = node.GetDouble("loan");
            TotalEarned = node.GetDouble("totalEarned");
            TotalSpent = node.GetDouble("totalSpent");
            Computer = node.GetBool("computer");
            Closed = node.GetBool("closed");
            MonthsInTrouble = node.GetInt("monthsInTrouble");
            Colour = node.GetEnum("colour", CompanyColour.DarkBlue);
            Headquarters = node.Has("headquarters") ? node.GetTile("headquarters") : (TileCoord?)null;
            HeadquartersLevel = node.GetInt("headquartersLevel");
            years.Clear();
            foreach (var saved in node.GetNodes("years")) years.Add(YearlyFinances.FromSave(saved));
            RestoreManagement(node);
        }
    }

    public partial class Company
    {
        private void LiveriesToSave(SaveNode node)
        {
            foreach (var pair in liveries) node.Set("livery" + pair.Key, pair.Value.ToString());
        }

        private void LiveriesFromSave(SaveNode node)
        {
            liveries.Clear();
            foreach (VehicleKind kind in Enum.GetValues(typeof(VehicleKind)))
            {
                if (node.Has("livery" + kind)) liveries[kind] = node.GetEnum("livery" + kind, CompanyColour.DarkBlue);
            }
        }
    }

    public partial class YearlyFinances
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("year", Year);
            foreach (FinanceCategory category in Enum.GetValues(typeof(FinanceCategory)))
            {
                node.Set(category.ToString(), this[category]);
            }
            foreach (TransportGroup group in Enum.GetValues(typeof(TransportGroup)))
            {
                node.Set("fares" + group, fares[(int)group]);
                node.Set("running" + group, running[(int)group]);
            }
            return node;
        }

        internal static YearlyFinances FromSave(SaveNode node)
        {
            var year = new YearlyFinances(node.GetInt("year"));
            foreach (FinanceCategory category in Enum.GetValues(typeof(FinanceCategory)))
            {
                year.amounts[(int)category] = node.GetDouble(category.ToString());
            }
            foreach (TransportGroup group in Enum.GetValues(typeof(TransportGroup)))
            {
                year.fares[(int)group] = node.GetDouble("fares" + group);
                year.running[(int)group] = node.GetDouble("running" + group);
            }
            return year;
        }
    }

    public abstract partial class Station
    {
        /// <summary>The people and rating shared by all parts of a station.</summary>
        internal SaveNode QueueToSave()
        {
            var node = new SaveNode();
            node.Set("waiting", queue.Waiting);
            node.Set("name", queue.Name);
            if (queue.NamePlace.HasValue) node.Set("namePlace", queue.NamePlace.Value);
            node.Set("sincePickup", queue.SincePickup);
            node.Set("sinceRating", queue.SinceRating);
            node.Set("vehicleAgeYears", queue.VehicleAgeYears);
            node.Set("vehicleSpeed", queue.VehicleSpeed);
            node.Set("rating", queue.Rating);
            node.Set("byShip", queue.ByShip);
            node.Set("served", queue.Served);
            node.SetPackets("transfers", queue.Transfers);
            node.Set("history", queue.History.ToSave());
            return node;
        }

        internal void RestoreQueue(SaveNode node)
        {
            queue.Waiting = node.GetFloat("waiting");
            queue.Name = node.GetString("name");
            queue.NamePlace = node.Has("namePlace") ? node.GetTile("namePlace") : (TileCoord?)null;
            queue.SincePickup = node.GetFloat("sincePickup");
            queue.SinceRating = node.GetFloat("sinceRating");
            queue.VehicleAgeYears = node.GetInt("vehicleAgeYears");
            queue.VehicleSpeed = node.GetInt("vehicleSpeed");
            queue.Rating = node.GetInt("rating", StationRating.Initial);
            queue.ByShip = node.Has("byShip") && node.GetBool("byShip");
            queue.Served = node.GetBool("served");
            node.GetPackets("transfers", queue.Transfers);
            queue.History.Restore(node.GetNode("history"));
        }
    }

    public partial class RailStation
    {
        internal void PlatformsToSave(SaveNode node) => node.SetNodes("platforms", platformLength, pair =>
        {
            var part = new SaveNode();
            part.Set("tile", pair.Key);
            part.Set("length", pair.Value);
            if (levels.TryGetValue(pair.Key, out var level)) part.Set("level", level);
            return part;
        });

        internal void RestorePlatforms(SaveNode node)
        {
            foreach (var part in node.GetNodes("platforms"))
            {
                var tile = part.GetTile("tile");
                platformLength[tile] = part.GetInt("length");
                if (part.Has("level")) levels[tile] = part.GetInt("level");
                minX = Math.Min(minX, tile.X);
                minY = Math.Min(minY, tile.Y);
                maxX = Math.Max(maxX, tile.X);
                maxY = Math.Max(maxY, tile.Y);
            }
            TilesChanged?.Invoke();
        }
    }

    public partial class CargoNetwork
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.SetNodes("industries", industries, i => i.ToSave());
            node.SetNodes("closed", closed, i => i.ToSave());
            node.SetNodes("stations", stations, s => s.ToSave());
            node.SetList("news", news, line => (object)line);
            node.Set("untilProduction", untilProduction);
            node.Set("untilRating", untilRating);
            node.Set("untilMonth", untilMonth);
            node.Set("months", months);
            node.Set("random", unchecked((long)random.State));
            return node;
        }

        internal void Restore(SaveNode node)
        {
            foreach (var saved in node.GetNodes("industries")) Stand(Industry.FromSave(saved, Content));
            foreach (var saved in node.GetNodes("closed")) closed.Add(Industry.FromSave(saved, Content));
            var parts = new List<(int order, CargoStation station, TileCoord first)>();
            foreach (var saved in node.GetNodes("stations"))
            {
                var station = CargoStation.FromSave(saved);
                stations.Add(station);
                if (saved.Has("joined")) parts.Add((saved.GetInt("part"), station, saved.GetTile("joined")));
            }
            parts.Sort((a, b) => a.order.CompareTo(b.order));
            foreach (var part in parts) part.station.Join(StationAt(part.first));
            foreach (var line in node.GetList("news")) news.Add((string)line);
            untilProduction = node.GetFloat("untilProduction", ProductionSeconds);
            untilRating = node.GetFloat("untilRating", ratingSeconds);
            untilMonth = node.GetFloat("untilMonth", monthSeconds);
            months = node.GetInt("months");
            random.State = unchecked((ulong)node.GetLong("random"));
        }
    }

    public partial class Industry
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("type", Type.id);
            node.Set("tile", Tile);
            node.SetTiles("cells", Cells);
            node.Set("rate", Rate);
            node.Set("received", Received);
            node.Set("delivered", delivered);
            node.Set("madeThisMonth", madeThisMonth);
            node.Set("sentThisMonth", sentThisMonth);
            node.Set("monthsIdle", monthsIdle);
            node.Set("transported", Transported);
            node.Set("wreckedMonths", wreckedMonths);
            if (Closing) node.Set("closing", Closing);
            node.Set("left", left);
            node.Set("leftAlso", leftAlso);
            node.Set("figures", Figures.ToSave());
            return node;
        }

        internal static Industry FromSave(SaveNode node, Content content)
        {
            var id = node.GetString("type");
            var type = Array.Find(content.industries, t => t.id == id);
            if (type == null) throw new FormatException($"There is no industry called {id}.");

            var tile = node.GetTile("tile");
            var shape = node.GetTiles("cells").ConvertAll(c => c.Offset(-tile.X, -tile.Y));
            var industry = new Industry(type, tile, shape)
            {
                Rate = node.GetInt("rate"),
                Received = node.GetInt("received"),
                delivered = node.GetInt("delivered"),
                madeThisMonth = node.GetInt("madeThisMonth"),
                sentThisMonth = node.GetInt("sentThisMonth"),
                monthsIdle = node.GetFloat("monthsIdle"),
                Transported = node.GetFloat("transported"),
                wreckedMonths = node.GetInt("wreckedMonths"),
                Closing = node.GetBool("closing"),
                left = node.GetFloat("left"),
                leftAlso = node.GetFloat("leftAlso"),
            };
            industry.Figures.Restore(node.GetNode("figures"));
            return industry;
        }
    }

    public partial class CargoStation
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("tile", Tile);
            node.Set("reach", Reach);
            node.Set("low", Low);
            node.Set("high", High);
            if (!IsFirst)
            {
                // What is waiting is written once, with the oldest part.
                node.Set("joined", Place);
                node.Set("part", shared.Parts.IndexOf(this));
                return node;
            }
            node.Set("periodsSinceUnload", shared.PeriodsSinceUnload);
            node.Set("name", shared.Name);
            if (shared.NamePlace.HasValue) node.Set("namePlace", shared.NamePlace.Value);
            if (shared.Accepted != null) node.Set("accepts", shared.Accepted);
            // In the order they were first seen, which is the order ratings draw random numbers.
            node.SetNodes("goods", goods, pair =>
            {
                var saved = new SaveNode();
                saved.Set("cargo", pair.Key);
                saved.Set("waiting", pair.Value.Waiting);
                saved.Set("fraction", pair.Value.Fraction);
                saved.Set("ageSeconds", pair.Value.AgeSeconds);
                saved.Set("rating", pair.Value.Rating);
                saved.Set("served", pair.Value.Served);
                saved.Set("periodsSincePickup", pair.Value.PeriodsSincePickup);
                saved.Set("vehicleAgeYears", pair.Value.VehicleAgeYears);
                saved.Set("vehicleSpeed", pair.Value.VehicleSpeed);
                saved.Set("byShip", pair.Value.ByShip);
                saved.SetPackets("transfers", pair.Value.Transfers);
                saved.Set("history", pair.Value.History.ToSave());
                return saved;
            });
            return node;
        }

        internal static CargoStation FromSave(SaveNode node)
        {
            var station = new CargoStation(node.GetTile("tile"), node.GetInt("reach"));
            if (node.Has("low")) station.Cover(node.GetTile("low"));
            if (node.Has("high")) station.Cover(node.GetTile("high"));
            station.shared.PeriodsSinceUnload = node.GetInt("periodsSinceUnload", ForgetAfterPeriods);
            station.shared.Name = node.GetString("name");
            if (node.Has("namePlace")) station.shared.NamePlace = node.GetTile("namePlace");
            if (node.Has("accepts")) station.shared.Accepted = node.GetString("accepts");
            foreach (var saved in node.GetNodes("goods"))
            {
                var goods = new Goods
                {
                    Waiting = saved.GetInt("waiting"),
                    Fraction = saved.GetInt("fraction"),
                    AgeSeconds = saved.GetFloat("ageSeconds"),
                    Rating = saved.GetInt("rating", StationRating.Initial),
                    Served = saved.GetBool("served"),
                    PeriodsSincePickup = saved.GetInt("periodsSincePickup"),
                    VehicleAgeYears = saved.GetFloat("vehicleAgeYears"),
                    VehicleSpeed = saved.GetInt("vehicleSpeed"),
                    ByShip = saved.Has("byShip") && saved.GetBool("byShip"),
                };
                saved.GetPackets("transfers", goods.Transfers);
                goods.History.Restore(saved.GetNode("history"));
                station.goods.Add(saved.GetString("cargo"), goods);
            }
            return station;
        }
    }

    public abstract partial class RoadVehicle
    {
        internal void ToSave(SaveNode node)
        {
            node.SetTiles("path", path);
            node.Set("orders", Orders.ToSave());
            if (passing.HasValue) node.Set("passing", passing.Value);
            if (bay.HasValue) { node.Set("bay", bay.Value); node.Set("bayFor", bayFor); }
            node.Set("phase", phase.ToString());
            node.Set("position", Position);
            node.Set("stopped", Stopped);
            node.Set("value", Value);
            node.Set("calling", calling);
            node.Set("leaving", leaving);
            node.Set("servicing", servicing);
            node.Set("noDepotDay", NoDepotDay);
            node.Set("halted", Halted);
            node.Set("stoppingAtDepot", StoppingAtDepot);
            node.Set("replan", replan);
            node.Set("id", Id);
            node.Set("owner", Owner);
            node.Set("blocked", blocked);
            node.Set("retry", retry);
            node.Set("pace", pace);
            node.Set("pullingAway", pullingAway);
            node.Set("speedNow", speedNow);
            node.Set("passingLeft", passingLeft);
            node.Set("passingId", passingId);
            upkeep.ToSave(node);
            node.Set("daysOwned", daysOwned);
            node.Set("number", Number);
            node.Set("group", GroupId);
            node.Set("profit", ProfitThisYear);
            node.Set("lastProfit", ProfitLastYear);
            SaveMore(node);
        }

        internal void Restore(SaveNode node)
        {
            Stopped = node.GetBool("stopped");
            Value = node.GetDouble("value");
            Id = node.GetInt("id");
            Owner = node.GetInt("owner");
            blocked = node.GetFloat("blocked");
            pace = node.GetFloat("pace", 1f);
            pullingAway = node.GetBool("pullingAway");
            speedNow = node.GetFloat("speedNow");
            passingLeft = node.GetFloat("passingLeft");
            passingId = node.GetInt("passingId");
            upkeep.Restore(node);
            daysOwned = node.GetInt("daysOwned");
            Number = node.GetInt("number");
            GroupId = node.GetInt("group");
            ProfitThisYear = node.GetDouble("profit");
            ProfitLastYear = node.GetDouble("lastProfit");
            if (node.Has("orders"))
            {
                Orders.Restore(node.GetNode("orders"));
                path = node.GetTiles("path");
                phase = node.GetEnum("phase", Phase.Driving);
                Position = node.GetFloat("position");
                calling = node.GetBool("calling");
                leaving = node.GetBool("leaving");
                servicing = node.GetBool("servicing");
                NoDepotDay = node.GetLong("noDepotDay");
                Halted = node.GetBool("halted");
                StoppingAtDepot = node.GetBool("stoppingAtDepot");
                replan = node.GetBool("replan");
                retry = node.GetFloat("retry");
                passing = node.Has("passing") ? node.GetTile("passing") : (TileCoord?)null;
                bay = node.Has("bay") ? node.GetTile("bay") : (TileCoord?)null;
                bayFor = bay.HasValue ? node.GetTile("bayFor") : default;
            }
            else RestoreWithoutOrders(node);
            RestoreMore(node);
        }

        /// <summary>
        /// A save from before vehicles had orders drove one path forwards and backwards. Turn the
        /// path the way it was going, and pick up the orders from there.
        /// </summary>
        private void RestoreWithoutOrders(SaveNode node)
        {
            var way = node.Has("path") ? node.GetTiles("path") : node.GetTiles("route");
            bool forward = node.GetBool("forward", true);
            float position = node.GetFloat("position");
            string was = node.GetString("phase");
            bool held = node.GetBool("held");
            // Held at a stop, it was about to leave the way it had not yet driven.
            if (held) forward = !forward;
            if (!forward)
            {
                way.Reverse();
                position = way.Count - 1 - position;
            }
            path = way;
            Position = Math.Max(0f, Math.Min(way.Count - 1, position));
            phase = was == "GoingHome" ? Phase.GoingHome : was == "InDepot" ? Phase.InDepot : Phase.Driving;
            leaving = was == "LeavingDepot";
            servicing = was == "ToService";
            Orders.SkipTo(forward && !leaving ? 1 : 0);
            if (held)
            {
                phase = Phase.AtStop;
                calling = true;
                Position = way.Count - 1;
                Orders.SkipTo(way[way.Count - 1].Equals(Orders.All[0].Tile) ? 0 : 1);
            }
            else if (was == "FromService")
            {
                // Coming back from a depot: find the way to the next stop afresh.
                replan = true;
                phase = Phase.AtStop;
                Position = way.Count - 1;
            }
        }

        protected private abstract void SaveMore(SaveNode node);
        protected private abstract void RestoreMore(SaveNode node);
    }

    public sealed partial class Upkeep
    {
        /// <summary>Written among the vehicle's own values, as it was before trains had it too.</summary>
        internal void ToSave(SaveNode node)
        {
            node.Set("reliability", reliability);
            node.Set("daysSinceService", daysSinceService);
            node.Set("breakdownRisk", breakdownRisk);
            node.Set("dayTimer", dayTimer);
            node.Set("untilBreakdown", untilBreakdown);
            node.Set("repairTime", repairTime);
            node.Set("brokenFor", brokenFor);
            node.Set("best", best);
            node.Set("fresh", fresh);
            if (Interval > 0) node.Set("serviceEvery", Interval);
            if (IntervalIsPercent) node.Set("servicePercent", IntervalIsPercent);
            if (breakdowns > 0) node.Set("breakdowns", breakdowns);
            if (Lost) node.Set("lost", Lost);
            if (NewlyParked) node.Set("newlyParked", NewlyParked);
            if (LostTold) node.Set("lostTold", LostTold);
            if (AgeStageTold > 0) node.Set("ageTold", AgeStageTold);
            if (OrderFaultTold > 0) node.Set("faultTold", OrderFaultTold);
            if (!string.IsNullOrEmpty(Name)) node.Set("vehicleName", Name);
        }

        internal void Restore(SaveNode node)
        {
            reliability = node.GetInt("reliability", NewReliability);
            best = node.GetInt("best", NewReliability);
            fresh = node.GetBool("fresh");
            Interval = node.GetInt("serviceEvery");
            IntervalIsPercent = node.GetBool("servicePercent");
            breakdowns = node.GetInt("breakdowns");
            Lost = node.GetBool("lost");
            NewlyParked = node.GetBool("newlyParked");
            LostTold = node.GetBool("lostTold");
            AgeStageTold = node.GetInt("ageTold");
            OrderFaultTold = node.GetInt("faultTold");
            Name = node.GetString("vehicleName", null);
            daysSinceService = node.GetInt("daysSinceService");
            breakdownRisk = node.GetInt("breakdownRisk");
            dayTimer = node.GetFloat("dayTimer");
            untilBreakdown = node.GetFloat("untilBreakdown");
            repairTime = node.GetFloat("repairTime");
            brokenFor = node.GetFloat("brokenFor");
        }
    }

    public partial class Bus
    {
        protected private override void SaveMore(SaveNode node)
        {
            node.Set("untilLoad", untilLoad);
            node.Set("age", age);
            node.Set("transferred", transferred);
            node.SetPackets("aboardPackets", aboard);
        }

        protected private override void RestoreMore(SaveNode node)
        {
            untilLoad = node.GetFloat("untilLoad");
            age = node.GetFloat("age");
            transferred = node.GetBool("transferred");
            if (node.Has("aboardPackets")) node.GetPackets("aboardPackets", aboard);
            else
            {
                // Older saves kept a number of people who all boarded at the stop behind.
                var origin = Orders.All[(Orders.Index + Orders.All.Count - 1) % Orders.All.Count].Tile;
                CargoPacket.Add(aboard, node.GetInt("passengers"), origin, node.GetFloat("aboard"));
            }
        }
    }

    public partial class Truck
    {
        protected private override void SaveMore(SaveNode node)
        {
            node.Set("untilSlice", untilSlice);
            node.Set("ageSeconds", ageSeconds);
            node.Set("unloading", unloading);
            node.Set("transferred", transferred);
            node.Set("daySeconds", daySeconds);
            node.SetPackets("aboardPackets", aboard);
            if (RefitTo != null) node.Set("refitTo", RefitTo);
        }

        protected private override void RestoreMore(SaveNode node)
        {
            untilSlice = node.GetFloat("untilSlice");
            ageSeconds = node.GetFloat("ageSeconds");
            unloading = node.GetBool("unloading");
            transferred = node.GetBool("transferred");
            daySeconds = node.GetFloat("daySeconds", 2f);
            RefitTo = node.GetString("refitTo");
            if (node.Has("aboardPackets")) node.GetPackets("aboardPackets", aboard);
            else CargoPacket.Add(aboard, node.GetInt("load"), Orders.All[0].Tile, node.GetFloat("cargoSeconds"));
        }
    }

    public partial class OrderList
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("index", Index);
            node.Set("late", LateSeconds);
            node.Set("elapsed", elapsed);
            node.Set("autofill", autofill);
            node.Set("atPlace", atPlace);
            if (nearest.HasValue) node.Set("nearestDepot", nearest.Value);
            node.Set("startPending", startPending);
            node.Set("startIn", startIn);
            node.Set("unbunching", Unbunching);
            node.Set("unbunchSettled", UnbunchSettled);
            node.Set("unbunchDay", UnbunchDay.ToString(System.Globalization.CultureInfo.InvariantCulture));
            node.Set("roundTrip", RoundTripDays);
            node.SetNodes("orders", orders, order =>
            {
                var saved = new SaveNode();
                saved.Set("tile", order.Tile);
                saved.Set("kind", order.Kind.ToString());
                saved.Set("load", order.Load.ToString());
                saved.Set("unload", order.Unload.ToString());
                saved.Set("depotChoice", order.Depot.ToString());
                saved.Set("variable", order.Variable.ToString());
                saved.Set("compare", order.Compare.ToString());
                saved.Set("value", order.Value);
                saved.Set("jumpTo", order.JumpTo);
                saved.Set("waitDays", order.WaitDays);
                saved.Set("travelDays", order.TravelDays);
                saved.Set("nearest", order.Nearest);
                saved.Set("refit", order.Refit);
                saved.Set("onTheWay", order.CallsOnTheWay);
                saved.Set("stopAt", order.StopAt.ToString());
                saved.Set("speedLimit", order.SpeedLimit);
                return saved;
            });
            return node;
        }

        internal void Restore(SaveNode node)
        {
            foreach (var saved in node.GetNodes("orders"))
            {
                var kind = saved.GetEnum("kind", saved.GetBool("depot") ? OrderKind.Depot : OrderKind.Station);
                orders.Add(new Order(saved.GetTile("tile"), kind)
                {
                    Load = saved.GetEnum("load", saved.GetBool("fullLoad") ? LoadChoice.Full : LoadChoice.IfPossible),
                    Unload = saved.GetEnum("unload", UnloadChoice.IfAccepted),
                    Depot = saved.GetEnum("depotChoice", DepotChoice.Go),
                    Variable = saved.GetEnum("variable", ConditionVariable.LoadPercentage),
                    Compare = saved.GetEnum("compare", Comparator.Equal),
                    Value = saved.GetInt("value"),
                    JumpTo = saved.GetInt("jumpTo"),
                    WaitDays = saved.GetInt("waitDays"),
                    TravelDays = saved.GetInt("travelDays"),
                    Nearest = saved.GetBool("nearest"),
                    Refit = saved.Has("refit") ? saved.GetString("refit") : "",
                    CallsOnTheWay = saved.GetBool("onTheWay"),
                    StopAt = saved.GetEnum("stopAt", PlatformStop.FarEnd),
                    SpeedLimit = saved.GetInt("speedLimit"),
                });
            }
            Index = node.GetInt("index");
            LateSeconds = node.GetFloat("late");
            elapsed = node.GetFloat("elapsed");
            autofill = node.GetInt("autofill");
            atPlace = node.GetBool("atPlace");
            nearest = node.Has("nearestDepot") ? node.GetTile("nearestDepot") : (TileCoord?)null;
            startPending = node.GetBool("startPending");
            startIn = node.GetInt("startIn");
            Unbunching = node.GetBool("unbunching");
            UnbunchSettled = node.GetBool("unbunchSettled");
            UnbunchDay = node.Has("unbunchDay") ? long.Parse(node.GetString("unbunchDay"), System.Globalization.CultureInfo.InvariantCulture) : 0;
            RoundTripDays = node.GetInt("roundTrip");
        }
    }

    public partial class Train
    {
        internal SaveNode ToSave(List<Span> spans)
        {
            var node = new SaveNode();
            node.Set("engine", SaveFields.Write(Engine));
            node.Set("id", Id);
            node.Set("owner", Owner);
            node.Set("carriages", Carriages);
            node.SetNodes("wagons", wagons, w => w.ToSave());
            node.Set("price", Price);
            node.Set("depot", Depot);
            node.Set("state", State.ToString());
            node.Set("started", Started);
            node.SetPackets("riding", Riding);
            node.SetNodes("engineMail", new[] { EngineMail }, mail => mail.ToSave());
            node.Set("head", Head);
            node.Set("age", Age);
            node.Set("untilLoad", UntilLoad);
            node.Set("transferred", Transferred);
            node.Set("pace", Pace);
            node.Set("forced", Forced);
            node.Set("stuckSeconds", StuckSeconds);
            node.Set("backingOff", BackingOff);
            node.Set("held", Held);
            node.Set("reckless", Reckless);
            node.Set("servicing", Servicing);
            node.Set("wreck", Wreck);
            node.Set("leadFlipped", LeadFlipped);
            Upkeep.ToSave(node);
            if (HeadingToDepot.HasValue) node.Set("headingToDepot", HeadingToDepot.Value);
            if (CalledAt.HasValue) node.Set("calledAt", CalledAt.Value);
            node.Set("onTheWayCall", OnTheWayCall);
            node.Set("orders", Orders.ToSave());
            node.Set("number", Number);
            node.Set("group", GroupId);
            node.Set("profit", ProfitThisYear);
            node.Set("lastProfit", ProfitLastYear);
            node.SetNodes("path", Path, leg =>
            {
                var saved = new SaveNode();
                saved.Set("tile", leg.Tile);
                saved.Set("in", leg.In.ToString());
                saved.Set("out", leg.Out.ToString());
                if (leg.Span != null) saved.Set("span", spans.IndexOf(leg.Span));
                if (leg.Free != null)
                {
                    saved.Set("heightA", leg.Free.HeightA);
                    saved.Set("heightB", leg.Free.HeightB);
                }
                return saved;
            });
            return node;
        }

        internal static Train FromSave(SaveNode node, GameSettings settings, GameMap map)
        {
            var engine = Wagon.ReadEngine(node.GetNode("engine"), settings);
            // Before trains carried cargo, every car was a passenger carriage.
            var wagons = node.Has("wagons") ? new List<SaveNode>(node.GetNodes("wagons")) : new List<SaveNode>();
            int cars = node.GetInt("carriages");
            int total = node.GetInt("price"), rest = total;
            // A save from before each car had its own price shares the train's out.
            int share = Math.Min(settings.carriagePrice, total / (cars + 1));
            var behind = new List<Wagon>();
            for (int i = 0; i < cars; i++)
            {
                var wagon = i < wagons.Count ? Wagon.FromSave(wagons[i], settings, share, node.GetFloat("age")) : new Wagon("", share) { Age = node.GetFloat("age") };
                rest -= wagon.Price;
                behind.Add(wagon);
            }
            var train = new Train(engine, rest, node.GetTile("depot"))
            {
                Id = node.GetInt("id"),
                Owner = node.GetInt("owner"),
                State = node.GetEnum("state", TrainState.InDepot),
                Started = node.GetBool("started"),
                Head = node.GetFloat("head"),
                Age = node.GetFloat("age"),
                UntilLoad = node.GetFloat("untilLoad"),
                Transferred = node.GetBool("transferred"),
                Pace = node.GetFloat("pace", engine.tilesPerSecond),
                Forced = node.GetBool("forced"),
                StuckSeconds = node.GetFloat("stuckSeconds"),
                BackingOff = node.GetBool("backingOff"),
                Held = node.GetBool("held"),
                Reckless = node.GetBool("reckless"),
                Servicing = node.GetBool("servicing"),
                Wreck = node.GetFloat("wreck"),
                HeadingToDepot = node.Has("headingToDepot") ? node.GetTile("headingToDepot") : (TileCoord?)null,
                CalledAt = node.Has("calledAt") ? node.GetTile("calledAt") : (TileCoord?)null,
                OnTheWayCall = node.GetBool("onTheWayCall"),
                LeadFlipped = node.GetBool("leadFlipped"),
            };
            train.Orders.Restore(node.GetNode("orders"));
            train.Number = node.GetInt("number");
            train.GroupId = node.GetInt("group");
            train.ProfitThisYear = node.GetDouble("profit");
            train.ProfitLastYear = node.GetDouble("lastProfit");
            train.Upkeep.Restore(node);
            if (node.Has("riding")) node.GetPackets("riding", train.Riding);
            else CargoPacket.Add(train.Riding, node.GetInt("passengers"), node.GetTile("loadedAt"), node.GetFloat("aboard"));
            foreach (var wagon in behind) train.Add(wagon);
            if (node.Has("engineMail"))
            {
                foreach (var saved in node.GetNodes("engineMail"))
                {
                    var mail = Wagon.FromSave(saved, settings, 0, 0f);
                    train.EngineMail.Aboard.AddRange(mail.Aboard);
                    train.EngineMail.Unloading = mail.Unloading;
                    train.EngineMail.Transferred = mail.Transferred;
                }
            }
            foreach (var leg in node.GetNodes("path"))
            {
                var span = leg.Has("span") ? map.Spans[leg.GetInt("span")] : null;
                var tile = leg.GetTile("tile");
                Side entry = leg.GetEnum<Side>("in"), exit = leg.GetEnum<Side>("out");
                if (leg.Has("heightA"))
                {
                    var free = map.FreeTrackAt(tile, Track.Joining(entry, exit), leg.GetInt("heightA"), leg.GetInt("heightB"));
                    if (free == null) throw new FormatException("A train is on track that is not there.");
                    train.Path.Add(new RailLeg(tile, entry, exit, free));
                }
                else train.Path.Add(new RailLeg(tile, entry, exit, span));
            }
            return train;
        }
    }

    public partial class Wagon
    {
        internal SaveNode ToSave()
        {
            var saved = new SaveNode();
            saved.Set("cargo", CargoId);
            if (IsEngine) saved.Set("engine", SaveFields.Write(Engine));
            saved.Set("price", Price);
            saved.Set("age", Age);
            saved.SetPackets("aboard", Aboard);
            saved.Set("unloading", Unloading);
            saved.Set("transferred", Transferred);
            saved.Set("flipped", Flipped);
            return saved;
        }

        /// <summary>A save from before each vehicle had its own price and age gives these instead.</summary>
        internal static Wagon FromSave(SaveNode node, GameSettings settings, int price, float age)
        {
            var wagon = new Wagon(node.Has("engine") ? ReadEngine(node.GetNode("engine"), settings) : null,
                node.GetString("cargo"), node.GetInt("price", price))
            {
                Age = node.GetFloat("age", age),
                Unloading = node.GetBool("unloading"),
                Transferred = node.GetBool("transferred"),
                Flipped = node.GetBool("flipped"),
            };
            if (node.Has("aboard")) node.GetPackets("aboard", wagon.Aboard);
            else CargoPacket.Add(wagon.Aboard, node.GetInt("load"), node.GetTile("from"), node.GetFloat("seconds"));
            return wagon;
        }

        /// <summary>The engine in the game's list, or the saved copy if the list no longer has it.</summary>
        internal static EngineType ReadEngine(SaveNode node, GameSettings settings)
        {
            var saved = SaveFields.Read<EngineType>(node);
            return Array.Find(settings.engines, e => e.name == saved.name) ?? saved;
        }
    }

    internal static class SavePackets
    {
        public static void SetPackets(this SaveNode node, string name, List<CargoPacket> packets) => node.SetNodes(name, packets, packet =>
        {
            var saved = new SaveNode();
            saved.Set("units", packet.Units);
            saved.Set("origin", packet.Origin);
            saved.Set("seconds", packet.Seconds);
            if (packet.Bound) saved.Set("destination", packet.Destination);
            if (packet.FeederShare != 0) saved.Set("feederShare", packet.FeederShare);
            return saved;
        });

        public static void GetPackets(this SaveNode node, string name, List<CargoPacket> packets)
        {
            if (!node.Has(name)) return;
            foreach (var saved in node.GetNodes(name))
            {
                {
                    var packet = new CargoPacket(saved.GetFloat("units"), saved.GetTile("origin"), saved.GetFloat("seconds"));
                    packet.FeederShare = saved.GetDouble("feederShare");
                    packet.Bound = saved.Has("destination");
                    if (packet.Bound) packet.Destination = saved.GetTile("destination");
                    packets.Add(packet);
                }
            }
        }
    }
}
