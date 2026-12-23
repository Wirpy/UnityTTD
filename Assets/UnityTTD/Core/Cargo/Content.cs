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
        public float pricePerUnitPerTile;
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
        public float unitsPerSecond;
        public int maxStock;
        public int count = 1;
        public string colour = "#888888";
        public float height = 1f;
    }

    /// <summary>The cargo and industries in the game, read from Assets/Resources/content.json.</summary>
    [Serializable]
    public class Content
    {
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
                if (c.pricePerUnitPerTile <= 0f) problems.Add($"Cargo \"{c.id}\" needs a price above 0.");
            }

            var industryIds = new HashSet<string>();
            foreach (var i in industries)
            {
                if (string.IsNullOrEmpty(i.id)) problems.Add("An industry has no \"id\".");
                else if (!industryIds.Add(i.id)) problems.Add($"Two industries have the id \"{i.id}\".");
                if (!string.IsNullOrEmpty(i.produces))
                {
                    if (!cargoIds.Contains(i.produces)) problems.Add($"Industry \"{i.id}\" produces \"{i.produces}\", which is not in the cargo list.");
                    if (i.unitsPerSecond <= 0f || i.maxStock <= 0) problems.Add($"Industry \"{i.id}\" needs \"unitsPerSecond\" and \"maxStock\" above 0.");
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
