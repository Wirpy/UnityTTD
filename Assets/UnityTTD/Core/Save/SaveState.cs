using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    // What each part of the game puts in a save, and how it takes it back. It is all in this one
    // file. A test fails when a class gains a field that is not listed as saved or worked out.

    public partial class Simulation
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("settings", SaveFields.Write(Settings));
            node.Set("content", SaveFields.Write(Cargo.Content));
            node.Set("map", Map.ToSave());
            node.Set("calendar", Calendar.ToSave());
            node.Set("company", companies[0].ToSave());
            node.SetNodes("otherCompanies", companies.GetRange(1, companies.Count - 1), c => c.ToSave());
            node.Set("nextTrainId", nextTrainId);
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
            node.SetNodes("railStations", railStations, s =>
            {
                var part = Part(s);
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

            node.Set("cargo", Cargo.ToSave());
            var cargoStations = new List<CargoStation>(Cargo.Stations);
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
                return signal;
            });

            node.SetNodes("buses", buses, bus =>
            {
                var saved = new SaveNode();
                saved.Set("from", stops.IndexOf(bus.From));
                saved.Set("to", stops.IndexOf(bus.To));
                bus.ToSave(saved);
                return saved;
            });
            node.SetNodes("trucks", trucks, truck =>
            {
                var saved = new SaveNode();
                saved.Set("from", truckStops.IndexOf(truck.From));
                saved.Set("to", truckStops.IndexOf(truck.To));
                saved.Set("cargo", truck.CargoId);
                saved.Set("fullLoad", truck.FullLoad);
                truck.ToSave(saved);
                return saved;
            });
            node.SetNodes("curves", curves, c => c.ToSave());
            var spanList = new List<Span>(Map.Spans);
            node.SetNodes("trains", trains, t => t.ToSave(spanList));

            node.Set("wantedIndustries", wantedIndustries);
            node.Set("builderRandom", unchecked((long)builder.State));
            node.Set("breakdownRandom", unchecked((long)breakdownRandom.State));
            node.Set("rivalRandom", unchecked((long)rivalRandom.State));
            node.Set("economy", Economy.ToSave());
            node.SetList("goalStates", goalStates, state => (object)(long)state);
            node.Set("daysToDisaster", daysToDisaster);
            node.Set("disasterRandom", unchecked((long)disasterRandom.State));
            return node;
        }

        internal static Simulation FromSave(SaveNode node) => new Simulation(node);

        private Simulation(SaveNode node)
        {
            Settings = SaveFields.Read<GameSettings>(node.GetNode("settings"));
            Map = GameMap.FromSave(node.GetNode("map"));
            Calendar = new Calendar(Settings.startYear, Settings.daySeconds);
            Calendar.Restore(node.GetNode("calendar"));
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
            Towns = towns.ToArray();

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
            Cargo = new CargoNetwork(content, HousesNear, Settings);
            Cargo.Restore(node.GetNode("cargo"));
            ListenForSupplies();
            foreach (var index in node.GetList("truckStops"))
            {
                truckStops.Add(new TruckStop(Cargo.Stations[Convert.ToInt32(index)]));
            }
            var stopOwners = node.GetList("truckStopOwners");
            for (int i = 0; i < stopOwners.Count; i++) truckStops[i].Owner = Convert.ToInt32(stopOwners[i]);

            roadDepots.AddRange(node.GetTiles("roadDepots"));
            foreach (var saved in node.GetNodes("railDepots")) depots.Add(saved.GetTile("tile"), saved.GetEnum<Side>("door"));
            foreach (var saved in node.GetNodes("signals"))
            {
                signals.Add(saved.GetTile("tile"), new Signal(saved.GetEnum<Side>("facing"), saved.GetBool("oneWay")));
            }

            foreach (var saved in node.GetNodes("curves")) curves.Add(TrackCurve.FromSave(saved));

            foreach (var saved in node.GetNodes("buses"))
            {
                var bus = new Bus(saved.GetTiles("route"), stops[saved.GetInt("from")], stops[saved.GetInt("to")]);
                bus.Restore(saved);
                buses.Add(bus);
            }
            foreach (var saved in node.GetNodes("trucks"))
            {
                var truck = new Truck(saved.GetTiles("route"), truckStops[saved.GetInt("from")], truckStops[saved.GetInt("to")],
                    saved.GetString("cargo"), saved.GetBool("fullLoad"), Cargo, 0);
                truck.Restore(saved);
                trucks.Add(truck);
            }
            foreach (var saved in node.GetNodes("trains"))
            {
                var train = Train.FromSave(saved, Settings, Map.Spans);
                // A save from before trains had ids numbers them in order.
                if (train.Id == 0) train.Id = trains.Count + 1;
                trains.Add(train);
            }
            nextTrainId = node.GetInt("nextTrainId", trains.Count + 1);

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
            var states = node.GetList("goalStates");
            for (int i = 0; i < goalStates.Length && i < states.Count; i++) goalStates[i] = (GoalState)Convert.ToInt32(states[i]);
            if (node.Has("disasterRandom"))
            {
                daysToDisaster = node.GetInt("daysToDisaster");
                disasterRandom.State = unchecked((ulong)node.GetLong("disasterRandom"));
            }
            UpdateHousesInReach();
            RestoreTowns(node);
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
            node.Set("size", Size);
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
            node.Set("owner", owner);
            node.Set("roadOwner", roadOwner);
            node.Set("track", pieces);

            // One byte for each corner.
            var corners = new byte[heights.Length];
            for (int i = 0; i < heights.Length; i++) corners[i] = (byte)heights[i];
            node.Set("heights", corners);

            node.SetNodes("spans", spans, span =>
            {
                var saved = new SaveNode();
                saved.Set("a", span.A);
                saved.Set("b", span.B);
                saved.Set("tunnel", span.Tunnel);
                saved.Set("road", span.Road);
                saved.Set("level", span.Level);
                return saved;
            });
            return node;
        }

        internal static GameMap FromSave(SaveNode node)
        {
            var map = new GameMap(node.GetInt("size"));
            var names = node.GetList("tileTypes");
            var types = node.GetBytes("tiles");
            var pieces = node.GetBytes("track");
            if (types.Length != map.tiles.Length || pieces.Length != map.track.Length) throw new FormatException("The map is incomplete.");
            for (int i = 0; i < types.Length; i++)
            {
                map.tiles[i] = (TileType)Enum.Parse(typeof(TileType), (string)names[types[i]]);
                map.track[i] = (TrackPieces)pieces[i];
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

            // A save from before there were hills has neither, and is flat.
            var corners = node.GetBytes("heights");
            if (corners != null)
            {
                if (corners.Length != map.heights.Length) throw new FormatException("The map is incomplete.");
                for (int i = 0; i < corners.Length; i++) map.heights[i] = corners[i];
            }
            foreach (var saved in node.GetNodes("spans"))
            {
                map.AddSpan(new Span(saved.GetTile("a"), saved.GetTile("b"), saved.GetBool("tunnel"), saved.GetBool("road"), saved.GetInt("level")));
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
            var curve = Plan(node.GetTile("start"), node.GetEnum<Side>("heading"), node.GetBool("left"), node.GetInt("size"));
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
            node.Set("rating", Rating);
            node.SetList("otherRatings", new ArraySegment<int>(ratings, 1, ratings.Length - 1), r => (object)(long)r);
            node.Set("growing", Growing);
            node.Set("progress", Progress);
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
                Rating = node.GetInt("rating", InitialRating),
                Growing = node.GetBool("growing"),
                Progress = node.GetFloat("progress"),
            };
            var others = node.GetList("otherRatings");
            for (int i = 0; i < others.Count && i + 1 < town.ratings.Length; i++) town.ratings[i + 1] = Convert.ToInt32(others[i]);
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
            return node;
        }

        internal void Restore(SaveNode node)
        {
            Date = new DateTime(node.GetLong("date"));
            stepsToday = node.GetInt("stepsToday");
        }
    }

    public partial class Company
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("name", Name);
            node.Set("money", Money);
            node.Set("loan", Loan);
            node.Set("totalEarned", TotalEarned);
            node.Set("totalSpent", TotalSpent);
            node.Set("computer", Computer);
            node.Set("closed", Closed);
            node.Set("monthsInTrouble", MonthsInTrouble);
            node.SetNodes("years", years, y => y.ToSave());
            return node;
        }

        internal void Restore(SaveNode node)
        {
            Name = node.GetString("name", Name);
            Money = node.GetDouble("money");
            Loan = node.GetDouble("loan");
            TotalEarned = node.GetDouble("totalEarned");
            TotalSpent = node.GetDouble("totalSpent");
            Computer = node.GetBool("computer");
            Closed = node.GetBool("closed");
            MonthsInTrouble = node.GetInt("monthsInTrouble");
            years.Clear();
            foreach (var saved in node.GetNodes("years")) years.Add(YearlyFinances.FromSave(saved));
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
            return node;
        }

        internal static YearlyFinances FromSave(SaveNode node)
        {
            var year = new YearlyFinances(node.GetInt("year"));
            foreach (FinanceCategory category in Enum.GetValues(typeof(FinanceCategory)))
            {
                year.amounts[(int)category] = node.GetDouble(category.ToString());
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
            node.Set("sincePickup", queue.SincePickup);
            node.Set("sinceRating", queue.SinceRating);
            node.Set("vehicleAgeYears", queue.VehicleAgeYears);
            node.Set("vehicleSpeed", queue.VehicleSpeed);
            node.Set("rating", queue.Rating);
            node.Set("served", queue.Served);
            return node;
        }

        internal void RestoreQueue(SaveNode node)
        {
            queue.Waiting = node.GetFloat("waiting");
            queue.SincePickup = node.GetFloat("sincePickup");
            queue.SinceRating = node.GetFloat("sinceRating");
            queue.VehicleAgeYears = node.GetInt("vehicleAgeYears");
            queue.VehicleSpeed = node.GetInt("vehicleSpeed");
            queue.Rating = node.GetInt("rating", StationRating.Initial);
            queue.Served = node.GetBool("served");
        }
    }

    public partial class RailStation
    {
        internal void PlatformsToSave(SaveNode node) => node.SetNodes("platforms", platformLength, pair =>
        {
            var part = new SaveNode();
            part.Set("tile", pair.Key);
            part.Set("length", pair.Value);
            return part;
        });

        internal void RestorePlatforms(SaveNode node)
        {
            foreach (var part in node.GetNodes("platforms"))
            {
                var tile = part.GetTile("tile");
                platformLength[tile] = part.GetInt("length");
                minX = Math.Min(minX, tile.X);
                minY = Math.Min(minY, tile.Y);
                maxX = Math.Max(maxX, tile.X);
                maxY = Math.Max(maxY, tile.Y);
            }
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
            foreach (var saved in node.GetNodes("industries")) industries.Add(Industry.FromSave(saved, Content));
            foreach (var saved in node.GetNodes("closed")) closed.Add(Industry.FromSave(saved, Content));
            foreach (var saved in node.GetNodes("stations")) stations.Add(CargoStation.FromSave(saved));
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
            node.Set("wreckedMonths", wreckedMonths);
            return node;
        }

        internal static Industry FromSave(SaveNode node, Content content)
        {
            var id = node.GetString("type");
            var type = Array.Find(content.industries, t => t.id == id);
            if (type == null) throw new FormatException($"There is no industry called {id}.");

            var tile = node.GetTile("tile");
            var shape = node.GetTiles("cells").ConvertAll(c => c.Offset(-tile.X, -tile.Y));
            return new Industry(type, tile, shape)
            {
                Rate = node.GetInt("rate"),
                Received = node.GetInt("received"),
                delivered = node.GetInt("delivered"),
                madeThisMonth = node.GetInt("madeThisMonth"),
                sentThisMonth = node.GetInt("sentThisMonth"),
                monthsIdle = node.GetFloat("monthsIdle"),
                wreckedMonths = node.GetInt("wreckedMonths"),
            };
        }
    }

    public partial class CargoStation
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("tile", Tile);
            node.Set("reach", Reach);
            node.Set("periodsSinceUnload", periodsSinceUnload);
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
                return saved;
            });
            return node;
        }

        internal static CargoStation FromSave(SaveNode node)
        {
            var station = new CargoStation(node.GetTile("tile"), node.GetInt("reach"));
            station.periodsSinceUnload = node.GetInt("periodsSinceUnload", ForgetAfterPeriods);
            foreach (var saved in node.GetNodes("goods"))
            {
                station.goods.Add(saved.GetString("cargo"), new Goods
                {
                    Waiting = saved.GetInt("waiting"),
                    Fraction = saved.GetInt("fraction"),
                    AgeSeconds = saved.GetFloat("ageSeconds"),
                    Rating = saved.GetInt("rating", StationRating.Initial),
                    Served = saved.GetBool("served"),
                    PeriodsSincePickup = saved.GetInt("periodsSincePickup"),
                    VehicleAgeYears = saved.GetFloat("vehicleAgeYears"),
                });
            }
            return station;
        }
    }

    public abstract partial class RoadVehicle
    {
        /// <summary>The route goes under "route", which the caller reads to make the vehicle.</summary>
        internal void ToSave(SaveNode node)
        {
            node.SetTiles("route", route);
            if (path != route) node.SetTiles("path", path);
            node.Set("phase", phase.ToString());
            node.Set("position", Position);
            node.Set("stopped", Stopped);
            node.Set("value", Value);
            node.Set("owner", Owner);
            node.Set("forward", forward);
            node.Set("blocked", blocked);
            node.Set("held", held);
            node.Set("reliability", reliability);
            node.Set("daysSinceService", daysSinceService);
            node.Set("breakdownRisk", breakdownRisk);
            node.Set("dayTimer", dayTimer);
            node.Set("untilBreakdown", untilBreakdown);
            node.Set("repairTime", repairTime);
            node.Set("brokenFor", brokenFor);
            node.Set("leftAt", leftAt);
            node.Set("savedPosition", savedPosition);
            node.Set("savedForward", savedForward);
            node.Set("daysOwned", daysOwned);
            SaveMore(node);
        }

        internal void Restore(SaveNode node)
        {
            if (node.Has("path")) path = node.GetTiles("path");
            phase = node.GetEnum("phase", Phase.Running);
            Position = node.GetFloat("position");
            Stopped = node.GetBool("stopped");
            Value = node.GetDouble("value");
            Owner = node.GetInt("owner");
            forward = node.GetBool("forward", true);
            blocked = node.GetFloat("blocked");
            held = node.GetBool("held");
            reliability = node.GetInt("reliability", NewReliability);
            daysSinceService = node.GetInt("daysSinceService");
            breakdownRisk = node.GetInt("breakdownRisk");
            dayTimer = node.GetFloat("dayTimer");
            untilBreakdown = node.GetFloat("untilBreakdown");
            repairTime = node.GetFloat("repairTime");
            brokenFor = node.GetFloat("brokenFor");
            leftAt = node.GetFloat("leftAt");
            savedPosition = node.GetFloat("savedPosition");
            savedForward = node.GetBool("savedForward");
            daysOwned = node.GetInt("daysOwned");
            RestoreMore(node);
        }

        protected private abstract void SaveMore(SaveNode node);
        protected private abstract void RestoreMore(SaveNode node);
    }

    public partial class Bus
    {
        protected private override void SaveMore(SaveNode node)
        {
            node.Set("atStop", atStop);
            node.Set("atFar", atFar);
            node.Set("untilLoad", untilLoad);
            node.Set("age", age);
            node.Set("aboard", aboard);
            node.Set("passengers", Passengers);
        }

        protected private override void RestoreMore(SaveNode node)
        {
            atStop = node.GetBool("atStop");
            atFar = node.GetBool("atFar");
            untilLoad = node.GetFloat("untilLoad");
            age = node.GetFloat("age");
            aboard = node.GetFloat("aboard");
            Passengers = node.GetInt("passengers");
        }
    }

    public partial class Truck
    {
        protected private override void SaveMore(SaveNode node)
        {
            node.Set("untilSlice", untilSlice);
            node.Set("cargoSeconds", cargoSeconds);
            node.Set("ageSeconds", ageSeconds);
            node.Set("unloading", unloading);
            node.Set("daySeconds", daySeconds);
            node.Set("load", Load);
        }

        protected private override void RestoreMore(SaveNode node)
        {
            untilSlice = node.GetFloat("untilSlice");
            cargoSeconds = node.GetFloat("cargoSeconds");
            ageSeconds = node.GetFloat("ageSeconds");
            unloading = node.GetBool("unloading");
            daySeconds = node.GetFloat("daySeconds", 2f);
            Load = node.GetInt("load");
        }
    }

    public partial class OrderList
    {
        internal SaveNode ToSave()
        {
            var node = new SaveNode();
            node.Set("index", Index);
            node.SetNodes("orders", orders, order =>
            {
                var saved = new SaveNode();
                saved.Set("tile", order.Tile);
                saved.Set("depot", order.IsDepot);
                saved.Set("fullLoad", order.FullLoad);
                return saved;
            });
            return node;
        }

        internal void Restore(SaveNode node)
        {
            foreach (var saved in node.GetNodes("orders"))
            {
                orders.Add(new Order(saved.GetTile("tile"), saved.GetBool("depot")) { FullLoad = saved.GetBool("fullLoad") });
            }
            Index = node.GetInt("index");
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
            node.Set("price", Price);
            node.Set("depot", Depot);
            node.Set("state", State.ToString());
            node.Set("started", Started);
            node.Set("passengers", Passengers);
            node.Set("head", Head);
            node.Set("age", Age);
            node.Set("aboard", Aboard);
            node.Set("untilLoad", UntilLoad);
            node.Set("loadedAt", LoadedAt);
            if (HeadingToDepot.HasValue) node.Set("headingToDepot", HeadingToDepot.Value);
            node.Set("orders", Orders.ToSave());
            node.SetNodes("path", Path, leg =>
            {
                var saved = new SaveNode();
                saved.Set("tile", leg.Tile);
                saved.Set("in", leg.In.ToString());
                saved.Set("out", leg.Out.ToString());
                if (leg.Span != null) saved.Set("span", spans.IndexOf(leg.Span));
                return saved;
            });
            return node;
        }

        internal static Train FromSave(SaveNode node, GameSettings settings, IReadOnlyList<Span> spans)
        {
            // The engine in the game's list, or the saved copy if the list no longer has it.
            var saved = SaveFields.Read<EngineType>(node.GetNode("engine"));
            var engine = Array.Find(settings.engines, e => e.name == saved.name) ?? saved;
            var train = new Train(engine, node.GetInt("carriages"), node.GetInt("price"), node.GetTile("depot"))
            {
                Id = node.GetInt("id"),
                Owner = node.GetInt("owner"),
                State = node.GetEnum("state", TrainState.InDepot),
                Started = node.GetBool("started"),
                Passengers = node.GetInt("passengers"),
                Head = node.GetFloat("head"),
                Age = node.GetFloat("age"),
                Aboard = node.GetFloat("aboard"),
                UntilLoad = node.GetFloat("untilLoad"),
                LoadedAt = node.GetTile("loadedAt"),
                HeadingToDepot = node.Has("headingToDepot") ? node.GetTile("headingToDepot") : (TileCoord?)null,
            };
            train.Orders.Restore(node.GetNode("orders"));
            foreach (var leg in node.GetNodes("path"))
            {
                var span = leg.Has("span") ? spans[leg.GetInt("span")] : null;
                train.Path.Add(new RailLeg(leg.GetTile("tile"), leg.GetEnum<Side>("in"), leg.GetEnum<Side>("out"), span));
            }
            return train;
        }
    }
}
