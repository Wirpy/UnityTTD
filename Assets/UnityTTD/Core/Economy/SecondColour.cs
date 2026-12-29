namespace UnityTTD.Core
{
    // The second colour, and colours for groups of vehicles.

    public partial class Company
    {
        internal CompanyColour? secondColour;
        /// <summary>The colour of the trim on top of vehicles. It is the company's colour until another is picked.</summary>
        public CompanyColour SecondColour => secondColour ?? Colour;
        public bool HasSecondColour => secondColour.HasValue;
    }

    public partial class VehicleGroup
    {
        /// <summary>The group's own colours, or null to take those of the group around it.</summary>
        public CompanyColour? Colour { get; internal set; }
        public CompanyColour? SecondColour { get; internal set; }
    }

    public partial class Simulation
    {
        /// <param name="colour">Null goes back to the company's colour.</param>
        public CommandResult SetSecondColour(CompanyColour? colour)
        {
            if (colour.HasValue && !System.Enum.IsDefined(typeof(CompanyColour), colour.Value)) return CommandResult.Fail("There is no such colour.");
            Company.secondColour = colour;
            return CommandResult.Success;
        }

        public CommandResult SetGroupColour(int id, bool second, CompanyColour? colour)
        {
            var group = Group(id);
            if (group == null) return CommandResult.Fail("There is no such group.");
            if (group.Owner != acting.Id) return NotYours(group.Owner);
            if (colour.HasValue && !System.Enum.IsDefined(typeof(CompanyColour), colour.Value)) return CommandResult.Fail("There is no such colour.");
            if (second) group.SecondColour = colour;
            else group.Colour = colour;
            return CommandResult.Success;
        }

        /// <summary>
        /// What a vehicle is painted: its group's colours, or those of a group around that one,
        /// before the company's for its kind.
        /// </summary>
        public (CompanyColour First, CompanyColour Second) ColoursOf(IVehicle vehicle)
        {
            var company = companies[vehicle.Owner];
            CompanyColour? first = null, second = null;
            var group = Group(vehicle.GroupId);
            // Never more steps than there are groups, whatever a save says is inside what.
            for (int i = 0; group != null && i < groups.Count; i++, group = Group(group.ParentId))
            {
                first ??= group.Colour;
                second ??= group.SecondColour;
            }
            var painted = first ?? company.ColourOf(vehicle.Kind);
            // With no second colour picked, a vehicle is one colour all over.
            return (painted, second ?? (company.HasSecondColour ? company.SecondColour : painted));
        }
    }

    public sealed class SetSecondColourCommand : Command
    {
        public bool Own;
        public CompanyColour Colour;

        public SetSecondColourCommand()
        {
        }

        public SetSecondColourCommand(CompanyColour? colour)
        {
            Own = colour.HasValue;
            Colour = colour.GetValueOrDefault();
        }

        protected internal override CommandResult Run(Simulation game) => game.SetSecondColour(Own ? Colour : (CompanyColour?)null);
    }

    public sealed class SetGroupColourCommand : Command
    {
        public int Group;
        public bool Second;
        public bool Own;
        public CompanyColour Colour;

        public SetGroupColourCommand()
        {
        }

        public SetGroupColourCommand(int group, bool second, CompanyColour? colour)
        {
            Group = group;
            Second = second;
            Own = colour.HasValue;
            Colour = colour.GetValueOrDefault();
        }

        protected internal override CommandResult Run(Simulation game) => game.SetGroupColour(Group, Second, Own ? Colour : (CompanyColour?)null);
    }
}
