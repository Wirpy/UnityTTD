using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    // What a company calls itself, who runs it and what its vehicles are painted.
    public partial class Company
    {
        private readonly SortedDictionary<VehicleKind, CompanyColour> liveries = new SortedDictionary<VehicleKind, CompanyColour>();

        /// <summary>What one kind of vehicle is painted: its own colour if it has one, else the company's.</summary>
        public CompanyColour ColourOf(VehicleKind kind) => liveries.TryGetValue(kind, out var own) ? own : Colour;

        public bool HasOwnColour(VehicleKind kind) => liveries.ContainsKey(kind);

        internal void CopyLiveries(Company from)
        {
            foreach (var pair in from.liveries) liveries[pair.Key] = pair.Value;
        }

        /// <param name="colour">Null puts that kind back in the company's colour.</param>
        internal void SetLivery(VehicleKind kind, CompanyColour? colour)
        {
            if (colour.HasValue) liveries[kind] = colour.Value;
            else liveries.Remove(kind);
        }
    }

    public partial class Simulation
    {
        public const int MaxNameLength = 31;

        private static string CleanName(string name)
        {
            var kept = new System.Text.StringBuilder();
            foreach (var letter in name ?? "")
            {
                if (!char.IsControl(letter)) kept.Append(letter);
            }
            var clean = kept.ToString().Trim();
            return clean.Length > MaxNameLength ? clean.Substring(0, MaxNameLength).TrimEnd() : clean;
        }

        public CommandResult SetCompanyName(string name)
        {
            name = CleanName(name);
            if (name.Length == 0) return CommandResult.Fail("A company needs a name.");
            if (companies.Exists(c => c != Company && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return CommandResult.Fail("Another company has that name.");
            }
            Company.Name = name;
            return CommandResult.Success;
        }

        public CommandResult SetManagerName(string name)
        {
            Company.Manager = CleanName(name);
            return CommandResult.Success;
        }

        public CommandResult SetLivery(VehicleKind kind, CompanyColour? colour)
        {
            if (!Enum.IsDefined(typeof(VehicleKind), kind)) return CommandResult.Fail("There is no such kind of vehicle.");
            if (colour.HasValue && !Enum.IsDefined(typeof(CompanyColour), colour.Value)) return CommandResult.Fail("There is no such colour.");
            Company.SetLivery(kind, colour);
            return CommandResult.Success;
        }
    }
}
