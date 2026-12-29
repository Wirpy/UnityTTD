namespace UnityTTD.Core
{
    // Where vehicles last called, what each leg has carried, and the names of places.
    public partial class Simulation
    {
        private void FiguresToSave(SaveNode node)
        {
            node.SetNodes("lastCalls", lastCalls, pair =>
            {
                var saved = new SaveNode();
                saved.Set("vehicle", pair.Key);
                saved.Set("tile", pair.Value);
                return saved;
            });
            node.SetNodes("legs", legs, pair =>
            {
                var saved = new SaveNode();
                saved.Set("company", pair.Key.company);
                saved.Set("from", new TileCoord(pair.Key.fromX, pair.Key.fromY));
                saved.Set("to", new TileCoord(pair.Key.toX, pair.Key.toY));
                saved.Set("figures", pair.Value.ToSave());
                return saved;
            });
            node.SetTiles("waypointNameTiles", waypointNameTiles);
            node.SetNodes("placeNames", placeNames, pair =>
            {
                var saved = new SaveNode();
                saved.Set("tile", pair.Key);
                saved.Set("name", pair.Value);
                return saved;
            });
        }

        private void RestoreFigures(SaveNode node)
        {
            foreach (var saved in node.GetNodes("lastCalls")) lastCalls[saved.GetInt("vehicle")] = saved.GetTile("tile");
            foreach (var saved in node.GetNodes("legs"))
            {
                TileCoord from = saved.GetTile("from"), to = saved.GetTile("to");
                var log = new MonthLog(2);
                log.Restore(saved.GetNode("figures"));
                legs[(saved.GetInt("company"), from.X, from.Y, to.X, to.Y)] = log;
            }
            foreach (var tile in node.GetTiles("waypointNameTiles")) waypointNameTiles.Add(tile);
            foreach (var saved in node.GetNodes("placeNames")) placeNames[saved.GetTile("tile")] = saved.GetString("name");
        }
    }
}
