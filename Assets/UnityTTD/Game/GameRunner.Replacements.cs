using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>What each model in use is replaced with when it next visits a depot.</summary>
    public partial class GameRunner
    {
        /// <summary>One line for each engine or type in use: clicking cycles through what to replace it with.</summary>
        private void DrawReplacements()
        {
            var used = new List<string>();
            foreach (var vehicle in simulation.Vehicles)
            {
                if (vehicle.Kind != listKind || vehicle.Owner != localCompany || (listGroup != 0 && vehicle.GroupId != listGroup)) continue;
                if (vehicle is Train train)
                {
                    foreach (var engine in train.Engines)
                    {
                        if (!used.Contains(engine.name)) used.Add(engine.name);
                    }
                    continue;
                }
                var name = vehicle is Truck truck ? truck.Type.name
                    : vehicle is Bus bus ? bus.Type.name : ((Craft)vehicle).Type.name;
                if (!used.Contains(name)) used.Add(name);
            }

            // What this kind can be replaced with, and which of those can be bought now.
            var names = new List<string>();
            var buyable = new List<bool>();
            if (listKind == VehicleKind.Train)
            {
                foreach (var engine in simulation.Settings.engines)
                {
                    names.Add(engine.name);
                    buyable.Add(simulation.CanBuy(engine, localCompany));
                }
            }
            else if (listKind == VehicleKind.Bus || listKind == VehicleKind.Truck)
            {
                foreach (var type in simulation.Settings.roadVehicles)
                {
                    if (type.IsBus != (listKind == VehicleKind.Bus)) continue;
                    names.Add(type.name);
                    buyable.Add(simulation.CanBuy(type, localCompany));
                }
            }
            else
            {
                foreach (var type in listKind == VehicleKind.Ship ? simulation.Settings.ships : simulation.Settings.planes)
                {
                    names.Add(type.name);
                    buyable.Add(simulation.CanBuy(type, localCompany));
                }
            }

            foreach (var rule in simulation.ReplaceRules)
            {
                if (rule.Owner == localCompany && rule.GroupId == listGroup && names.Contains(rule.From) && !used.Contains(rule.From)) used.Add(rule.From);
            }
            if (used.Count == 0) return;

            GUILayout.Label(listGroup == 0 ? "Replace (all of this kind)" : "Replace (this group)");
            foreach (var from in used)
            {
                string to = from;
                foreach (var rule in simulation.ReplaceRules)
                {
                    if (rule.Owner == localCompany && rule.From == from && rule.GroupId == listGroup) to = rule.To;
                }
                GUILayout.Label(from);
                if (!GUILayout.Button(to == from ? "  keep" : $"  with {to}")) continue;

                int at = names.IndexOf(to);
                for (int i = 1; i <= names.Count; i++)
                {
                    int next = (at + i) % names.Count;
                    // A truck is only replaced by one for the same cargo.
                    var old = simulation.RoadType(from);
                    if (old != null && next != names.IndexOf(from) && simulation.RoadType(names[next]).cargo != old.cargo) continue;
                    if (!buyable[next] && names[next] != from) continue;
                    Do(new SetReplacementCommand(from, names[next], listGroup), r => Report(r, names[next] == from ? "No replacement." : "They change at a depot."));
                    break;
                }
            }
        }
    }
}
