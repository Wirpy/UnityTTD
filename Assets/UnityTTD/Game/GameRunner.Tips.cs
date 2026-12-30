using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// What a button on a construction toolbar is, exactly, and what to do with it, for the
    /// tooltip under the mouse. Directions are those of the map, so they hold however the view is turned.
    /// </summary>
    public partial class GameRunner
    {
        /// <summary>The name of a button, where <paramref name="name"/> alone does not tell it from its neighbours.</summary>
        private static string TipTitle(Tool kind, DragLock held, string name)
        {
            if (kind == Tool.Rail)
            {
                switch (held)
                {
                    case DragLock.WestEast: return "Straight track, west to east";
                    case DragLock.SouthNorth: return "Straight track, south to north";
                    case DragLock.Rising: return "Diagonal track, south-west to north-east";
                    case DragLock.Falling: return "Diagonal track, north-west to south-east";
                }
            }
            if (kind == Tool.Road && held != DragLock.None) return held == DragLock.WestEast ? "Straight road, west to east" : "Straight road, south to north";
            if (kind == Tool.Tramway && held != DragLock.None) return held == DragLock.WestEast ? "Straight tramway, west to east" : "Straight tramway, south to north";
            return name;
        }

        private static string TipDetail(Tool kind, DragLock held)
        {
            switch (kind)
            {
                case Tool.Rail:
                    return held == DragLock.None ? "Drag to lay track, straight or diagonal, the way the mouse goes. Ctrl+drag removes."
                        : "Drag to lay track that keeps to this direction. Ctrl+drag removes.";
                case Tool.Road:
                    return held == DragLock.None ? "Drag to build road the way the mouse goes, diagonals too. Ctrl removes."
                        : "Drag to build road that keeps to this direction. Ctrl removes.";
                case Tool.Tramway:
                    return held == DragLock.None ? "Drag to lay tram rails the way the mouse goes." : "Drag to lay tram rails that keep to this direction.";
                case Tool.Curve: return "Drag from the start, ahead and to one side, for a wide bend.";
                case Tool.Demolish: return "Drag over an area to clear everything there that you may.";
                case Tool.Depot: return "Click beside the end of a track. Trains are bought here.";
                case Tool.RoadDepot: return "Click open ground next to a road. Buses and trucks are bought here.";
                case Tool.TramDepot: return "Click open ground next to tram rails. Trams are bought here.";
                case Tool.Waypoint: return "Click straight road or track to route vehicles by it.";
                case Tool.Station: return "Click or drag to build platforms.";
                case Tool.Signal: return "Click plain track; click again to turn it. Drag for a row of signals.";
                case Tool.Stop: return "Click a straight road, or the ground beside one.";
                case Tool.TruckStop: return "Click a road, or the ground beside one, to load and unload cargo.";
                case Tool.OneWay: return "Click straight road; click again to turn it, and once more for two-way.";
                case Tool.RoadBridge:
                case Tool.RailBridge: return "Drag from one end of the bridge to the other.";
                case Tool.RoadTunnel:
                case Tool.RailTunnel: return "Click a slope to dig through to the other side.";
                case Tool.Remove: return "With a building tool in hand, turns it to taking away.";
                case Tool.Convert: return "Drag over your track to change its kind of rail.";
                case Tool.JoinStations: return "Click a station, then the one it is to be part of.";
                case Tool.Bus: return "Click two bus stops to start a service.";
                case Tool.Truck: return "Click where to load, then where to deliver.";
                case Tool.Tram: return "Click two stops to start a tram service.";
                case Tool.Orders: return "Click a vehicle to see and change its orders.";
                case Tool.Canal: return "Click flat ground to dig a canal.";
                case Tool.Lock: return "Click a slope beside water to build a lock.";
                case Tool.ShipDepot: return "Click water. Ships are bought here.";
                case Tool.Dock: return "Click a shore to build a dock.";
                case Tool.Buoy: return "Click water to mark a way for ships.";
                case Tool.Aqueduct: return "Drag from one slope to the facing one to carry water across.";
                case Tool.Airport: return "Pick a kind, then click where it goes.";
                case Tool.Lower: return "Click a corner to lower it, or drag to level an area one step down.";
                case Tool.Raise: return "Click a corner to raise it, or drag to level an area one step up.";
                case Tool.Level: return "Drag over an area to give it the height where you start.";
                case Tool.BuyLand: return "Drag over land to buy it, so that towns cannot build there.";
                case Tool.Trees: return "Drag over an area to plant trees.";
                case Tool.Sign: return "Click to put up a sign, or a sign to change it.";
                case Tool.Headquarters: return "Click to build or move your headquarters.";
                case Tool.Water: return "Click to add or take away water.";
                case Tool.House: return "Click to put up a house.";
                case Tool.Industry: return "Pick a kind, then click where it goes.";
                default: return null;
            }
        }
    }
}
