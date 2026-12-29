using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>A kind of goods that vehicles can carry.</summary>
    [Serializable]
    public class CargoType
    {
        public string id;
        public string name;
        /// <summary>The price figure used by CargoPayment.</summary>
        public int basePayment;
        /// <summary>Periods of 2.5 days before the pay starts to drop, and before it drops twice as fast.</summary>
        public int fastPeriods;
        public int slowPeriods = 255;
        /// <summary>If above 0, a stop with this many houses in reach accepts this cargo.</summary>
        /// <summary>Towns in these zones ("snow", "desert") only grow while this is delivered to them.</summary>
        public string[] neededIn = new string[0];
        public int townHousesNeeded;
        /// <summary>How much one rail wagon of it holds, and what the wagon costs.</summary>
        public int wagonCapacity = 30;
        public int wagonCost = 1447;
        /// <summary>What one house sends to stations in reach about every 7 seconds, in 256ths of a unit.</summary>
        public int perHouse;
    }

    /// <summary>
    /// A kind of industry. One that only produces is a source, one that only accepts is a
    /// destination, and one that does both turns what it accepts into what it produces.
    /// </summary>
    [Serializable]
    public class IndustryType
    {
        public string id;
        public string name;
        public string produces = "";
        public string[] accepts = new string[0];
        /// <summary>Units made by itself in each batch, about every 7 seconds.</summary>
        public int unitsPerBatch;
        /// <summary>A second cargo it makes, such as a farm's livestock, and how much at the usual rate.</summary>
        public string producesAlso = "";
        public int unitsPerBatchAlso;
        /// <summary>Keeps what is delivered to it instead of turning it into its product, as a bank does.</summary>
        public bool keeps;
        /// <summary>Its production only ever falls, as an oil well's does.</summary>
        public bool declines;
        /// <summary>The years in which new ones can appear. 0 means no limit.</summary>
        public int firstYear;
        public int lastYear;
        /// <summary>"" for open country, "town" among the houses, "edge" near the map edge, "sea" on water near the edge.</summary>
        public string place = "";
        public int count = 1;
        /// <summary>One in a town needs this many people in it, as OpenTTD's banks do.</summary>
        public int minTownPopulation;
        /// <summary>Possible ground plans; see IndustryShape. One is picked for each industry built.</summary>
        public string[] shapes = { "X" };
        public string colour = "#888888";
        public float height = 1f;
        /// <summary>What funding one costs, in 256ths of OpenTTD's industry price.</summary>
        public int costShare = 220;

        public bool AvailableIn(int year) => (firstYear <= 0 || year >= firstYear) && (lastYear <= 0 || year <= lastYear);

        /// <summary>The cargoes it makes.</summary>
        public IEnumerable<string> Outputs
        {
            get
            {
                if (!string.IsNullOrEmpty(produces)) yield return produces;
                if (!string.IsNullOrEmpty(producesAlso)) yield return producesAlso;
            }
        }
        /// <summary>Which disaster can strike it: "subsidence", "airplane", "helicopter" or none.</summary>
        public string disaster = "";
        /// <summary>Ids of industries it may not be built near, such as the one that buys what it makes.</summary>
        public string[] farFrom = new string[0];
        /// <summary>Where the climate puts it: "snow", "belowSnow", "desert", "notDesert" or anywhere.</summary>
        public string zone = "";
    }

    /// <summary>The cargo and industries in the game, read from Assets/Resources/content.json.</summary>
    [Serializable]
    public class Content
    {
        public CargoType[] cargo = new CargoType[0];
        public IndustryType[] industries = new IndustryType[0];

        /// <summary>
        /// Lays a mod's list over this one: what has the same id is replaced, the rest is added.
        /// </summary>
        public void Add(Content mod)
        {
            cargo = Merge(cargo, mod.cargo, c => c.id);
            industries = Merge(industries, mod.industries, i => i.id);
        }

        private static T[] Merge<T>(T[] under, T[] over, Func<T, string> id)
        {
            var result = new List<T>(under ?? new T[0]);
            foreach (var item in over ?? new T[0])
            {
                int at = result.FindIndex(other => id(other) == id(item));
                if (at < 0) result.Add(item);
                else result[at] = item;
            }
            return result.ToArray();
        }

        public CargoType Cargo(string id) => Array.Find(cargo, c => c.id == id);

        /// <summary>Mistakes in the file, in words a person editing it can act on. Empty if it is fine.</summary>
        public List<string> Problems()
        {
            var problems = new List<string>();
            if (cargo == null || industries == null)
            {
                problems.Add("The file needs both a \"cargo\" list and an \"industries\" list.");
                return problems;
            }

            var cargoIds = new HashSet<string>();
            foreach (var c in cargo)
            {
                if (string.IsNullOrEmpty(c.id)) problems.Add("A cargo has no \"id\".");
                else if (!cargoIds.Add(c.id)) problems.Add($"Two cargoes have the id \"{c.id}\".");
                if (c.basePayment <= 0) problems.Add($"Cargo \"{c.id}\" needs a \"basePayment\" above 0.");
            }

            var industryIds = new HashSet<string>();
            foreach (var i in industries)
            {
                if (string.IsNullOrEmpty(i.id)) problems.Add("An industry has no \"id\".");
                else if (!industryIds.Add(i.id)) problems.Add($"Two industries have the id \"{i.id}\".");
                if (!string.IsNullOrEmpty(i.produces))
                {
                    if (!cargoIds.Contains(i.produces)) problems.Add($"Industry \"{i.id}\" produces \"{i.produces}\", which is not in the cargo list.");
                    if (i.unitsPerBatch <= 0 && (i.accepts == null || i.accepts.Length == 0))
                        problems.Add($"Industry \"{i.id}\" needs \"unitsPerBatch\" above 0, or something it accepts.");
                }
                if (!string.IsNullOrEmpty(i.producesAlso))
                {
                    if (!cargoIds.Contains(i.producesAlso)) problems.Add($"Industry \"{i.id}\" produces \"{i.producesAlso}\", which is not in the cargo list.");
                    if (string.IsNullOrEmpty(i.produces) || i.unitsPerBatch <= 0 || i.unitsPerBatchAlso <= 0)
                        problems.Add($"Industry \"{i.id}\" needs \"produces\", \"unitsPerBatch\" and \"unitsPerBatchAlso\" to make a second cargo.");
                }
                if (!string.IsNullOrEmpty(i.place) && i.place != "town" && i.place != "edge" && i.place != "sea")
                    problems.Add($"Industry \"{i.id}\" has a \"place\" of \"{i.place}\". Use \"town\", \"edge\", \"sea\" or leave it out.");
                if (i.shapes == null || i.shapes.Length == 0) problems.Add($"Industry \"{i.id}\" needs at least one shape.");
                foreach (var shape in i.shapes ?? new string[0])
                {
                    if (IndustryShape.Parse(shape) == null) problems.Add($"Industry \"{i.id}\" has a shape \"{shape}\" that is not rows of X and . separated by /, at most 6 by 6.");
                }
                foreach (var accepted in i.accepts ?? new string[0])
                {
                    if (!cargoIds.Contains(accepted)) problems.Add($"Industry \"{i.id}\" accepts \"{accepted}\", which is not in the cargo list.");
                }
            }

            return problems;
        }
    }
}
