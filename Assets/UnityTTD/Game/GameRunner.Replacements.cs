using System;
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
            if (listGroup == 0) DrawRenewalRules();
            else DrawGroupRules();

            var used = new List<string>();
            foreach (var vehicle in simulation.Vehicles)
            {
                // Trams come in one model, so there is nothing to replace them with.
                if (vehicle.Kind == VehicleKind.Tram || !Simulation.SameFleet(vehicle.Kind, listKind) || vehicle.Owner != localCompany || (listGroup != 0 && !simulation.InGroup(vehicle, listGroup))) continue;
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
            else if (IsRoad(listKind))
            {
                foreach (var type in simulation.Settings.roadVehicles)
                {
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
                var inherited = to == from && listGroup != 0 ? simulation.RuleInForce(localCompany, from, listGroup) : null;
                var keep = inherited == null ? "  keep" : $"  with {inherited.To} (from further out)";
                if (!GUILayout.Button(to == from ? keep : $"  with {to}")) continue;

                int at = names.IndexOf(to);
                for (int i = 1; i <= names.Count; i++)
                {
                    int next = (at + i) % names.Count;
                    // A truck is only replaced by one for the same cargo.
                    var old = simulation.RoadType(from);
                    if (old != null && next != names.IndexOf(from) && (simulation.RoadType(names[next]).cargo ?? "") != (old.cargo ?? "")) continue;
                    if (!buyable[next] && names[next] != from) continue;
                    Do(new SetReplacementCommand(from, names[next], listGroup), r => Report(r, names[next] == from ? "No replacement." : "They change at a depot."));
                    break;
                }
            }
        }

        /// <summary>What the whole company does when it renews and replaces.</summary>
        private void DrawRenewalRules()
        {
            int months = MyCompany.RenewMonthsBefore;
            var when = months == 0 ? "at the end of its life"
                : $"{Math.Abs(months)} months {(months > 0 ? "before" : "after")} the end of its life";
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Renew a vehicle {when}", GUILayout.ExpandWidth(false));
            if (Small("Sooner")) SetOwnRule(GameRule.RenewMonthsBefore, months + 1);
            if (Small("Later")) SetOwnRule(GameRule.RenewMonthsBefore, months - 1);
            GUILayout.EndHorizontal();

            const int step = 5000;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Renew and replace only while {Money(MyCompany.RenewMoney)} is left over", GUILayout.ExpandWidth(false));
            if (Small("-")) SetOwnRule(GameRule.RenewMoney, MyCompany.RenewMoney - step);
            if (Small("+")) SetOwnRule(GameRule.RenewMoney, MyCompany.RenewMoney + step);
            GUILayout.EndHorizontal();

            if (listKind != VehicleKind.Train) return;
            var keeps = GUILayout.Toggle(MyCompany.ReplaceKeepLength, "Drop wagons to keep a train's length");
            if (keeps != MyCompany.ReplaceKeepLength) SetOwnRule(GameRule.ReplaceKeepLength, keeps ? 1 : 0);
        }

        private void SetOwnRule(GameRule rule, int value) => Do(new SetRuleCommand(rule, value), r => Report(r, ""));

        /// <summary>Where the listed group sits, and how it treats autoreplace.</summary>
        private void DrawGroupRules()
        {
            var group = simulation.Group(listGroup);
            if (group == null) return;

            GUILayout.BeginHorizontal();
            var above = simulation.Group(group.ParentId);
            GUILayout.Label(above == null ? "Not inside another group" : $"Inside {above.Name}", GUILayout.ExpandWidth(false));
            if (Small("Move")) Do(new SetGroupParentCommand(group.Id, NextParent(group)), r => Report(r, "Moved."));
            if (Small("+ Group inside")) Do(new CreateGroupCommand(group.Kind, null, group.Id), r => Report(r, "Group made."));
            GUILayout.EndHorizontal();

            var left = GUILayout.Toggle(group.Protected, "Leave alone: ignore replacements set further out");
            if (left != group.Protected) Do(new SetGroupFlagCommand(group.Id, GroupFlag.Protected, left), r => Report(r, ""));
            if (group.Kind != VehicleKind.Train) return;
            var keeps = GUILayout.Toggle(group.KeepLength, "Drop wagons to keep a train's length");
            if (keeps != group.KeepLength) Do(new SetGroupFlagCommand(group.Id, GroupFlag.KeepLength, keeps), r => Report(r, ""));
        }

        /// <summary>The next place the group can go: each other group in turn, then the top.</summary>
        private int NextParent(VehicleGroup group)
        {
            bool passed = group.ParentId == 0;
            foreach (var other in simulation.Groups)
            {
                if (!Simulation.SameFleet(other.Kind, group.Kind) || other.Owner != group.Owner || simulation.Within(other.Id, group.Id)) continue;
                if (passed) return other.Id;
                passed = other.Id == group.ParentId;
            }
            return 0;
        }
    }
}
