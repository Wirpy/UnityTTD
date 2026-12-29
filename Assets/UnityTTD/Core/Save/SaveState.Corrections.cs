namespace UnityTTD.Core
{
    /// <summary>
    /// A save carries its own prices and industry kinds. One made before these were put right
    /// gets the corrections, so that a game in progress behaves like a new one.
    /// </summary>
    public partial class Simulation
    {
        private const int RulesVersion = 1;

        /// <summary>Replaces each price still at its old, wrong default. A price set by the player or a mod stays.</summary>
        private static void CorrectPrices(GameSettings settings)
        {
            var right = new GameSettings();
            void Correct(ref int price, int wrong, int value)
            {
                if (price == wrong) price = value;
            }
            Correct(ref settings.tunnelCostPerTile, 450, right.tunnelCostPerTile);
            Correct(ref settings.canalCost, 450, right.canalCost);
            Correct(ref settings.removeCanalCost, 300, right.removeCanalCost);
            Correct(ref settings.lockCost, 560, right.lockCost);
            Correct(ref settings.removeLockCost, 225, right.removeLockCost);
            Correct(ref settings.aqueductTileCost, 900, right.aqueductTileCost);
            Correct(ref settings.removeAqueductTileCost, 180, right.removeAqueductTileCost);
            Correct(ref settings.dockCost, 560, right.dockCost);
            Correct(ref settings.removeDockCost, 225, right.removeDockCost);
            Correct(ref settings.shipDepotCost, 560, right.shipDepotCost);
            Correct(ref settings.removeShipDepotCost, 225, right.removeShipDepotCost);
            Correct(ref settings.buoyCost, 100, right.buoyCost);
        }

        private static void CorrectIndustries(Content content)
        {
            foreach (var type in content.industries)
            {
                switch (type.id)
                {
                    case "coal_mine": type.farFrom = new[] { "power_station" }; break;
                    case "power_station": type.farFrom = new[] { "coal_mine" }; break;
                    case "forest": type.farFrom = new[] { "sawmill" }; break;
                    case "sawmill": type.farFrom = new[] { "forest" }; break;
                    case "oil_wells": type.farFrom = new[] { "oil_refinery" }; break;
                    case "oil_rig": type.farFrom = new[] { "oil_refinery" }; break;
                    case "farm": type.farFrom = new[] { "factory" }; break;
                    case "iron_mine": type.farFrom = new[] { "steel_mill" }; break;
                    case "steel_mill": type.farFrom = new[] { "iron_mine", "factory" }; break;
                    case "bank": type.farFrom = new[] { "bank" }; break;
                    case "oil_refinery":
                        type.farFrom = new[] { "oil_rig" };
                        if (string.IsNullOrEmpty(type.disaster)) type.disaster = "airplane";
                        break;
                    case "factory":
                        type.farFrom = new[] { "farm", "steel_mill" };
                        if (string.IsNullOrEmpty(type.disaster)) type.disaster = "helicopter";
                        break;
                }
            }
        }
    }
}
