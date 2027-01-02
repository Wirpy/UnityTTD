using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>When a model comes out and when it is withdrawn, each counted in months from year 0.</summary>
    public readonly struct ModelDates
    {
        /// <summary>When one company may first be offered it.</summary>
        public readonly int Offered;
        /// <summary>When everyone can buy it.</summary>
        public readonly int OnSale;
        /// <summary>The first month it can no longer be bought.</summary>
        public readonly int Withdrawn;

        public ModelDates(int offered, int onSale, int withdrawn)
        {
            Offered = offered;
            OnSale = onSale;
            Withdrawn = withdrawn;
        }
    }

    /// <summary>A new model that one company has for itself before it goes on general sale.</summary>
    public class ModelOffer
    {
        public string Model { get; internal set; }
        /// <summary>Who has been offered it last.</summary>
        public int Company { get; internal set; }
        /// <summary>Days left to take the offer up.</summary>
        public int DaysLeft { get; internal set; }
        public bool Accepted { get; internal set; }
        internal readonly List<int> Asked = new List<int>();
    }

    /// <summary>
    /// The life of a vehicle model, after how OpenTTD treats it: each game shifts its date and
    /// draws how reliable it is and how long it lasts; a new one is offered to one company for a
    /// year first; and an old one is withdrawn. Also the names and service intervals that single
    /// vehicles can be given.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>Models stop getting older in this year, as in OpenTTD.</summary>
        private const int AgingStops = 2050;
        private const int OfferDays = 20;
        /// <summary>Months a company is passed over after leaving an offered model unbought.</summary>
        private const int PassedOverMonths = 60;
        public const int MaxVehicleName = 30, ShortestServiceInterval = 30, LongestServiceInterval = 800;
        public const int LeastServicePercent = 5, MostServicePercent = 90, UsualServicePercent = 50;

        private readonly List<ModelOffer> offers = new List<ModelOffer>();
        private readonly SortedDictionary<int, int> passedOver = new SortedDictionary<int, int>();

        /// <summary>A model of any kind, by the figures its life follows from.</summary>
        private readonly struct Model
        {
            public readonly string Name;
            public readonly int Year, Life;
            public readonly VehicleKind Kind;

            public Model(string name, int year, int life, VehicleKind kind)
            {
                Name = name;
                Year = year;
                Life = life;
                Kind = kind;
            }
        }

        private IEnumerable<Model> Models
        {
            get
            {
                foreach (var t in Settings.engines) yield return new Model(t.name, t.year, t.life, VehicleKind.Train);
                foreach (var t in Settings.roadVehicles) yield return new Model(t.name, t.year, t.life, t.IsBus ? VehicleKind.Bus : VehicleKind.Truck);
                foreach (var t in Settings.ships) yield return new Model(t.name, t.year, t.life, VehicleKind.Ship);
                foreach (var t in Settings.planes) yield return new Model(t.name, t.year, t.life, VehicleKind.Aircraft);
            }
        }

        private int Month => Calendar.Date.Year * 12 + Calendar.Date.Month - 1;

        /// <summary>The same on every computer, unlike string.GetHashCode.</summary>
        private GameRandom ModelRandom(string key)
        {
            uint hash = 2166136261;
            foreach (char c in key) hash = unchecked((hash ^ c) * 16777619);
            return new GameRandom(unchecked((int)(hash ^ (uint)(Settings.seed * 16777619))));
        }

        private ModelDates Dates(string name, int year, int life)
        {
            int offered = year * 12;
            // Dates are only shifted for what comes out more than two years into the game.
            if (Settings.modelVariation && year > Settings.startYear + 2) offered += ModelRandom("date " + year).Next(17);
            int onSale = !Settings.modelVariation || offered <= Settings.startYear * 12 ? offered : offered + 12;
            int withdrawn = int.MaxValue;
            if (life > 0 && !Settings.neverExpireVehicles)
            {
                Phases(name, life, out int rising, out int best, out int falling);
                withdrawn = offered + rising + best + falling;
            }
            return new ModelDates(offered, onSale, withdrawn);
        }

        /// <summary>Months a model takes to reach its best, stays there, and declines.</summary>
        private void Phases(string name, int life, out int rising, out int best, out int falling)
        {
            var random = ModelRandom("phases " + name);
            bool varies = Settings.modelVariation;
            rising = 7 + (varies ? random.Next(32) : 15);
            best = Math.Max(0, (varies ? random.Next(16) : 8) + life * 12 - 96);
            falling = 120 + (varies ? random.Next(128) : 63);
        }

        /// <summary>Months that have passed for models, which stop ageing in 2050.</summary>
        private int ModelMonth(int offered) => Math.Min(Month, Math.Max(AgingStops * 12, offered + 144));

        /// <summary>How reliable a model is now, out of 65535.</summary>
        private int Reliability(string name, int year, int life)
        {
            var random = ModelRandom("reliability " + name);
            bool varies = Settings.modelVariation;
            int start = 65535 * 48 / 100 + (varies ? random.Next(16384) : 8192);
            int top = 65535 * 75 / 100 + (varies ? random.Next(16384) : 8192);
            int end = 65535 * 25 / 100 + (varies ? random.Next(16384) : 8192);
            var dates = Dates(name, year, life);
            // One that was out before the game began has been ageing since then.
            int since = dates.OnSale <= Settings.startYear * 12 ? dates.Offered : dates.OnSale;
            int age = Math.Max(0, ModelMonth(since) - since);
            Phases(name, Math.Max(1, life), out int rising, out int best, out int falling);
            if (age < rising) return start + age * (top - start) / rising;
            age -= rising;
            if (age < best || life <= 0 || Settings.neverExpireVehicles) return top;
            return top + Math.Min(falling, age - best) * (end - top) / falling;
        }

        private ModelOffer OfferOf(string name) => offers.Find(o => o.Model == name);

        /// <summary>Whether this company can buy the model today.</summary>
        private bool Buyable(string name, int year, int life, int company)
        {
            if (Settings.allVehicles) return true;
            var dates = Dates(name, year, life);
            int now = ModelMonth(dates.Offered);
            if (Month < dates.Offered || now >= dates.Withdrawn) return false;
            if (Month >= dates.OnSale) return true;
            var offer = OfferOf(name);
            return offer != null && offer.Accepted && offer.Company == company;
        }

        /// <summary>Whether it has come out, withdrawn since or not.</summary>
        private bool Introduced(EngineType engine)
        {
            var offer = OfferOf(engine.name);
            return Month >= Dates(engine.name, engine.year, engine.life).OnSale
                || (offer != null && offer.Accepted && offer.Company == acting.Id);
        }

        public bool CanBuy(EngineType engine) => CanBuy(engine, acting.Id);

        public bool CanBuy(EngineType engine, int company) =>
            engine != null && Buyable(engine.name, engine.year, engine.life, company);

        public bool CanBuy(CraftType type) => CanBuy(type, acting.Id);

        public bool CanBuy(CraftType type, int company) => type != null && Buyable(type.name, type.year, type.life, company);

        public bool CanBuy(RoadVehicleType type) => CanBuy(type, acting.Id);

        public bool CanBuy(RoadVehicleType type, int company) => type != null && Buyable(type.name, type.year, type.life, company);

        /// <summary>The offer waiting for this company's answer, or null.</summary>
        public ModelOffer OfferFor(int company) => offers.Find(o => o.Company == company && !o.Accepted && o.DaysLeft > 0);

        public CommandResult AcceptOffer(string model)
        {
            var offer = OfferOf(model);
            if (offer == null || offer.Company != acting.Id || offer.Accepted || offer.DaysLeft <= 0)
            {
                return CommandResult.Fail("That offer is not open to you.");
            }
            offer.Accepted = true;
            return CommandResult.Success;
        }

        /// <summary>News of what has just gone on sale, and new offers and lapsed ones.</summary>
        private void MonthlyModels()
        {
            foreach (var model in Models)
            {
                var dates = Dates(model.Name, model.Year, model.Life);
                if (Month == dates.OnSale && Month < dates.Withdrawn)
                {
                    var what = model.Kind == VehicleKind.Train ? "engine" : model.Kind == VehicleKind.Ship ? "ship"
                        : model.Kind == VehicleKind.Aircraft ? "aircraft" : model.Kind == VehicleKind.Bus ? "bus" : "truck";
                    Post(NewsKind.Vehicle, $"New {what} available: {model.Name}.");
                }

                var offer = OfferOf(model.Name);
                if (Month >= dates.Offered && Month < dates.OnSale)
                {
                    if (offer == null) offers.Add(offer = new ModelOffer { Model = model.Name, Company = Nobody });
                    if (!offer.Accepted && offer.DaysLeft <= 0) OfferToNext(offer, model.Kind);
                }
                else if (offer != null && Month >= dates.OnSale)
                {
                    if (offer.Accepted && !Owns(offer.Company, model.Name)) passedOver[offer.Company] = Month + PassedOverMonths;
                    offers.Remove(offer);
                }
            }
        }

        /// <summary>The best company that runs such vehicles and has not been asked yet.</summary>
        private void OfferToNext(ModelOffer offer, VehicleKind kind)
        {
            Company best = null;
            double value = double.MinValue;
            foreach (var company in companies)
            {
                if (company.Closed || offer.Asked.Contains(company.Id)) continue;
                if (passedOver.TryGetValue(company.Id, out int until) && Month < until) continue;
                bool runs = false;
                foreach (var vehicle in Vehicles) runs |= vehicle.Owner == company.Id && vehicle.Kind == kind;
                if (!runs || CompanyValue(company) <= value) continue;
                best = company;
                value = CompanyValue(company);
            }
            if (best == null) return;
            offer.Company = best.Id;
            offer.Asked.Add(best.Id);
            offer.DaysLeft = OfferDays;
            // A computer's company always takes it.
            offer.Accepted = best.Computer;
            if (!best.Computer) Post(NewsKind.Vehicle, $"You are offered the new {offer.Model} for a year before anyone else.", null, best.Id);
        }

        private bool Owns(int company, string model)
        {
            foreach (var vehicle in Vehicles)
            {
                if (vehicle.Owner != company) continue;
                if (vehicle is Train train)
                {
                    foreach (var engine in train.Engines)
                    {
                        if (engine.name == model) return true;
                    }
                }
                else if (ModelOf(vehicle).Name == model) return true;
            }
            return false;
        }

        private static (string Name, int Year, int Life) ModelOf(IVehicle vehicle)
        {
            if (vehicle is Train train) return (train.Engine.name, train.Engine.year, train.Engine.life);
            if (vehicle is Craft craft) return (craft.Type.name, craft.Type.year, craft.Type.life);
            var type = TypeOf((RoadVehicle)vehicle);
            return type == null ? (null, 0, 0) : (type.name, type.year, type.life);
        }

        private static Upkeep UpkeepOf(IVehicle vehicle) =>
            vehicle is RoadVehicle road ? road.Wear : vehicle is Craft craft ? craft.Upkeep : ((Train)vehicle).Upkeep;

        /// <summary>Offers run out, and each vehicle learns how reliable its model now is.</summary>
        private void DailyModels()
        {
            foreach (var offer in offers)
            {
                if (!offer.Accepted && offer.DaysLeft > 0) offer.DaysLeft--;
            }
            foreach (var vehicle in Vehicles)
            {
                var model = ModelOf(vehicle);
                if (model.Name != null) UpkeepOf(vehicle).Model(Reliability(model.Name, model.Year, model.Life));
            }
        }

        /// <summary>Gives a vehicle a name of its own, or with none takes it away.</summary>
        public CommandResult RenameVehicle(IVehicle vehicle, string name)
        {
            if (vehicle.Owner != acting.Id) return NotYours(vehicle.Owner);
            name = name?.Trim();
            if (string.IsNullOrEmpty(name)) name = null;
            else if (name.Length > MaxVehicleName) return CommandResult.Fail("Pick a shorter name.");
            foreach (var other in Vehicles)
            {
                if (name != null && other != vehicle && other.Owner == vehicle.Owner && other.Name == name)
                {
                    return CommandResult.Fail("Another of your vehicles has that name.");
                }
            }
            UpkeepOf(vehicle).Name = name;
            return CommandResult.Success;
        }

        /// <summary>
        /// Sets how often one vehicle is serviced, in days or as a percentage of its best
        /// reliability lost; 0 goes back to the game's setting.
        /// </summary>
        public CommandResult SetServiceInterval(IVehicle vehicle, int every, bool percent = false)
        {
            if (vehicle.Owner != acting.Id) return NotYours(vehicle.Owner);
            if (percent && every != 0 && (every < LeastServicePercent || every > MostServicePercent))
            {
                return CommandResult.Fail($"A vehicle is serviced after losing {LeastServicePercent} to {MostServicePercent} percent.");
            }
            if (!percent && every != 0 && (every < ShortestServiceInterval || every > LongestServiceInterval))
            {
                return CommandResult.Fail($"A vehicle is serviced every {ShortestServiceInterval} to {LongestServiceInterval} days.");
            }
            var upkeep = UpkeepOf(vehicle);
            upkeep.Interval = every;
            upkeep.IntervalIsPercent = percent && every != 0;
            return CommandResult.Success;
        }

        /// <summary>How often a vehicle is serviced, whether its own figure or the game's.</summary>
        public (int every, bool percent) ServiceIntervalOf(IVehicle vehicle)
        {
            var upkeep = UpkeepOf(vehicle);
            if (upkeep.Interval > 0) return (upkeep.Interval, upkeep.IntervalIsPercent);
            int every = Settings.serviceIntervalDays <= 0 ? 0 : vehicle is Ship ? Settings.shipServiceDays
                : vehicle is Aircraft ? Settings.aircraftServiceDays : Settings.serviceIntervalDays;
            return (every, Settings.serviceIntervalsArePercent);
        }

        private void ModelsToSave(SaveNode node)
        {
            node.SetNodes("modelOffers", offers, offer =>
            {
                var saved = new SaveNode();
                saved.Set("model", offer.Model);
                saved.Set("company", offer.Company);
                saved.Set("days", offer.DaysLeft);
                saved.Set("accepted", offer.Accepted);
                saved.SetNodes("asked", offer.Asked, company =>
                {
                    var asked = new SaveNode();
                    asked.Set("company", company);
                    return asked;
                });
                return saved;
            });
            var passed = new List<int>(passedOver.Keys);
            node.SetNodes("passedOver", passed, company =>
            {
                var saved = new SaveNode();
                saved.Set("company", company);
                saved.Set("until", passedOver[company]);
                return saved;
            });
        }

        private void ModelsFromSave(SaveNode node)
        {
            if (node.Has("modelOffers"))
            {
                foreach (var saved in node.GetNodes("modelOffers"))
                {
                    var offer = new ModelOffer
                    {
                        Model = saved.GetString("model"), Company = saved.GetInt("company", Nobody),
                        DaysLeft = saved.GetInt("days"), Accepted = saved.GetBool("accepted"),
                    };
                    foreach (var asked in saved.GetNodes("asked")) offer.Asked.Add(asked.GetInt("company"));
                    offers.Add(offer);
                }
            }
            if (!node.Has("passedOver")) return;
            foreach (var saved in node.GetNodes("passedOver")) passedOver[saved.GetInt("company")] = saved.GetInt("until");
        }

        /// <summary>
        /// A save from before models had lives lists them without one. Give each its figures, and
        /// a list of engines that is the usual one the engines added since.
        /// </summary>
        private static void AddModelFigures(GameSettings settings)
        {
            if (!Array.Exists(settings.engines, e => e.life > 0))
            {
                var defaults = EngineType.Defaults();
                bool usual = Array.TrueForAll(settings.engines, e => Array.Exists(defaults, d => d.name == e.name));
                var engines = new List<EngineType>(settings.engines);
                foreach (var current in defaults)
                {
                    var old = engines.Find(e => e.name == current.name);
                    if (old == null)
                    {
                        if (usual) engines.Add(current);
                        continue;
                    }
                    old.life = current.life;
                    old.dualHeaded = current.dualHeaded;
                    old.passengers = current.passengers;
                    old.mail = current.mail;
                    if (current.dualHeaded) old.weight = current.weight;
                }
                settings.engines = engines.ToArray();
            }
            foreach (var list in new[] { (settings.ships, CraftType.Ships()), (settings.planes, CraftType.Planes()) })
            {
                if (Array.Exists(list.Item1, t => t.life > 0)) continue;
                foreach (var old in list.Item1)
                {
                    var current = Array.Find(list.Item2, t => t.name == old.name);
                    if (current != null) (old.life, old.mail) = (current.life, current.mail);
                }
            }
            if (Array.Exists(settings.roadVehicles, t => t.life > 0)) return;
            foreach (var old in settings.roadVehicles)
            {
                var current = Array.Find(RoadVehicleType.Defaults(), t => t.name == old.name);
                if (current != null) old.life = current.life;
            }
        }
    }
}
