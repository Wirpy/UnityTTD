using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Offers, awards and pays subsidies, following how OpenTTD behaves.</summary>
    public partial class Simulation
    {
        private const int SubsidyMaxDistance = 70;
        private const float SubsidyMaxTransported = 0.42f;
        private static readonly float[] SubsidyMultipliers = { 1.5f, 2f, 3f, 4f };

        private readonly List<Subsidy> subsidies = new List<Subsidy>();
        public IReadOnlyList<Subsidy> Subsidies => subsidies;
        public float SubsidyMultiplier => SubsidyMultipliers[Math.Max(0, Math.Min(3, Settings.subsidyMultiplier))];

        public TileCoord PlaceTile(SubsidyPlace place) => place.IsTown ? Towns[place.Town].Centre : place.Industry;

        public string PlaceName(SubsidyPlace place)
        {
            if (place.IsTown) return Towns[place.Town].Name;
            var industry = Cargo.At(place.Industry) ?? IndustryAtCorner(place.Industry);
            return industry == null ? "a closed industry" : $"the {industry.Type.name.ToLowerInvariant()}";
        }

        public string SubsidyText(Subsidy subsidy)
        {
            var cargo = subsidy.Cargo == Delivery.Passengers ? "passengers" : Cargo.Content.Cargo(subsidy.Cargo)?.name.ToLowerInvariant();
            return $"{cargo} from {PlaceName(subsidy.From)} to {PlaceName(subsidy.To)}";
        }

        // An industry need not cover the corner of its own ground plan.
        private Industry IndustryAtCorner(TileCoord corner)
        {
            foreach (var industry in Cargo.Industries)
            {
                if (industry.Tile.Equals(corner)) return industry;
            }
            return null;
        }

        private void MonthlySubsidies()
        {
            for (int i = subsidies.Count - 1; i >= 0; i--)
            {
                var subsidy = subsidies[i];
                bool gone = !subsidy.From.IsTown && IndustryAtCorner(subsidy.From.Industry) == null
                    || !subsidy.To.IsTown && IndustryAtCorner(subsidy.To.Industry) == null;
                if (--subsidy.MonthsLeft > 0 && !gone) continue;
                if (!gone)
                {
                    Post(NewsKind.Subsidy, subsidy.Awarded ? $"The subsidy for {SubsidyText(subsidy)} has ended."
                        : $"Nobody took up the subsidy for {SubsidyText(subsidy)}.", PlaceTile(subsidy.From));
                }
                subsidies.RemoveAt(i);
            }

            if (Settings.subsidyYears <= 0) return;
            int roll = management.Next(16);
            if (roll < 2) Offer(FindPassengerSubsidy);
            else if (roll < 4) Offer(FindCargoSubsidy);
        }

        private void Offer(Func<Subsidy> find)
        {
            for (int attempt = 0; attempt < 100; attempt++)
            {
                var subsidy = find();
                if (subsidy == null) continue;
                subsidies.Add(subsidy);
                Post(NewsKind.Subsidy, $"Subsidy offered: the first to carry {SubsidyText(subsidy)} is paid " +
                    $"{SubsidyMultiplier}x for {Settings.subsidyYears} year{(Settings.subsidyYears == 1 ? "" : "s")}.", PlaceTile(subsidy.From));
                return;
            }
        }

        /// <summary>No town with fewer people than this is offered a subsidy, as in OpenTTD.</summary>
        private const int SubsidyMinPopulation = 400;

        private Subsidy FindPassengerSubsidy()
        {
            var from = new SubsidyPlace(management.Next(Towns.Count));
            var to = new SubsidyPlace(management.Next(Towns.Count));
            if (from.Town == to.Town || Towns[from.Town].Population < SubsidyMinPopulation || Towns[to.Town].Population < SubsidyMinPopulation) return null;
            // Mail from town to town is offered too, as in OpenTTD.
            var cargo = Cargo.Content.Cargo("mail") != null && management.Next(3) == 0 ? "mail" : Delivery.Passengers;
            return Checked(cargo, from, to);
        }

        private Subsidy FindCargoSubsidy()
        {
            if (Cargo.Industries.Count == 0) return null;
            var source = Cargo.Industries[management.Next(Cargo.Industries.Count)];
            var cargo = source.Type.produces;
            if (string.IsNullOrEmpty(cargo) || source.Transported > SubsidyMaxTransported) return null;

            var type = Cargo.Content.Cargo(cargo);
            if (type.townHousesNeeded > 0 && management.Next(2) == 0)
            {
                return Checked(cargo, new SubsidyPlace(source.Tile), new SubsidyPlace(management.Next(Towns.Count)));
            }
            var to = Cargo.Industries[management.Next(Cargo.Industries.Count)];
            return to == source || !to.Accepts(cargo) ? null : Checked(cargo, new SubsidyPlace(source.Tile), new SubsidyPlace(to.Tile));
        }

        /// <summary>Null if the route is too long or already subsidised.</summary>
        private Subsidy Checked(string cargo, SubsidyPlace from, SubsidyPlace to)
        {
            if (PlaceTile(from).ManhattanDistance(PlaceTile(to)) > SubsidyMaxDistance) return null;
            if (subsidies.Exists(s => s.Cargo == cargo && Same(s.From, from) && Same(s.To, to))) return null;
            return new Subsidy(cargo, from, to);
        }

        private static bool Same(SubsidyPlace a, SubsidyPlace b) => a.Town == b.Town && a.Industry.Equals(b.Industry);

        /// <summary>What a delivery pays after any subsidy. The first delivery on an offer wins it.</summary>
        private double Subsidised(Delivery delivery, double earned)
        {
            bool paid = false;
            foreach (var subsidy in subsidies)
            {
                if (subsidy.Cargo != delivery.Cargo || !Near(subsidy.From, delivery.From) || !Near(subsidy.To, delivery.To)) continue;
                if (subsidy.Awarded && subsidy.Winner != acting.Id) continue;
                if (!subsidy.Awarded)
                {
                    subsidy.Winner = acting.Id;
                    subsidy.MonthsLeft = Settings.subsidyYears * 12;
                    Post(NewsKind.Subsidy, $"{Company.Name} has won the subsidy for {SubsidyText(subsidy)}.", delivery.To);
                }
                paid = true;
            }
            return paid ? earned * SubsidyMultiplier : earned;
        }

        /// <summary>Whether a stop on this tile serves the place.</summary>
        private bool Near(SubsidyPlace place, TileCoord stop)
        {
            if (place.IsTown) return NearestTown(stop) == Towns[place.Town];
            var industry = IndustryAtCorner(place.Industry);
            return industry != null && industry.Within(stop, Settings.stopCatchmentTiles);
        }
    }
}
