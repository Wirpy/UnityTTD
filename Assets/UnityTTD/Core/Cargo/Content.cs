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
        public int townHousesNeeded;
    }

    /// <summary>A cargo an industry takes in.</summary>
    [Serializable]
    public class IndustryInput
    {
        public string cargo;
        /// <summary>For a processor, how many eighths of a delivery it turns into goods. 0 means 8.</summary>
        public int eighths;

        public IndustryInput() { }
        public IndustryInput(string cargo, int eighths = 8)
        {
            this.cargo = cargo;
            this.eighths = eighths;
        }

        public int Eighths => eighths > 0 ? eighths : 8;
    }

    /// <summary>A cargo an industry makes.</summary>
    [Serializable]
    public class IndustryOutput
    {
        public string cargo;
        /// <summary>
        /// For a raw industry, units in each batch, about every 7 seconds. For a processor, how many
        /// eighths of each converted delivery come out as this cargo.
        /// </summary>
        public int amount;

        public IndustryOutput() { }
        public IndustryOutput(string cargo, int amount = 8)
        {
            this.cargo = cargo;
            this.amount = amount;
        }
    }

    /// <summary>
    /// A kind of industry. One that only produces is a raw source, one that only accepts is a
    /// destination, and one that does both is a processor, unless boost is set: then it is a raw
    /// source that makes more while it is supplied.
    /// </summary>
    [Serializable]
    public class IndustryType
    {
        public string id;
        public string name;
        public IndustryInput[] accepts = new IndustryInput[0];
        public IndustryOutput[] produces = new IndustryOutput[0];
        /// <summary>Deliveries raise the output of this raw source instead of being turned into it.</summary>
        public bool boost;
        /// <summary>A processor that makes nothing until every cargo it accepts has been delivered lately.</summary>
        public bool needsAll;
        /// <summary>"" for open country, "water" for the shore, "town" for among the houses.</summary>
        public string place = "";
        public int count = 1;
        /// <summary>Possible ground plans; see IndustryShape. One is picked for each industry built.</summary>
        public string[] shapes = { "X" };
        public string colour = "#888888";
        public float height = 1f;

        public bool Produces => produces != null && produces.Length > 0;
        public bool Processes => !boost && Produces && accepts != null && accepts.Length > 0;
    }

    /// <summary>The cargo and industries of one economy, read from a file in Assets/Resources.</summary>
    [Serializable]
    public class Content
    {
        /// <summary>The smallest map its industries fit on. 0 leaves the map size to the settings.</summary>
        public int mapSize;
        public CargoType[] cargo = new CargoType[0];
        public IndustryType[] industries = new IndustryType[0];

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
                var outputs = i.produces ?? new IndustryOutput[0];
                var inputs = i.accepts ?? new IndustryInput[0];
                foreach (var output in outputs)
                {
                    if (!cargoIds.Contains(output.cargo)) problems.Add($"Industry \"{i.id}\" produces \"{output.cargo}\", which is not in the cargo list.");
                    if (output.amount <= 0) problems.Add($"Industry \"{i.id}\" needs an \"amount\" above 0 for \"{output.cargo}\".");
                }
                foreach (var input in inputs)
                {
                    if (!cargoIds.Contains(input.cargo)) problems.Add($"Industry \"{i.id}\" accepts \"{input.cargo}\", which is not in the cargo list.");
                }
                if (i.place != null && i.place != "" && i.place != "water" && i.place != "town")
                    problems.Add($"Industry \"{i.id}\" has a \"place\" of \"{i.place}\". Use \"water\", \"town\" or leave it out.");
                if (i.shapes == null || i.shapes.Length == 0) problems.Add($"Industry \"{i.id}\" needs at least one shape.");
                foreach (var shape in i.shapes ?? new string[0])
                {
                    if (IndustryShape.Parse(shape) == null) problems.Add($"Industry \"{i.id}\" has a shape \"{shape}\" that is not rows of X and . separated by /, at most 6 by 6.");
                }
            }

            return problems;
        }
    }
}
