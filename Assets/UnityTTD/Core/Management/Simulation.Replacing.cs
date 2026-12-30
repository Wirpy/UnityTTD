namespace UnityTTD.Core
{
    /// <summary>
    /// Groups inside groups, and what a group says about autoreplace. As in OpenTTD, a group's
    /// vehicles count as its parents' too, and rules are looked up from the group outwards.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>OpenTTD's limits on the renewal settings.</summary>
        public const int MostRenewMonths = 12, MostRenewMoney = 2000000;

        /// <summary>Whether the vehicle is in this group or in one inside it.</summary>
        public bool InGroup(IVehicle vehicle, int id) => Within(vehicle.GroupId, id);

        /// <summary>Whether the first group is the second or is somewhere inside it.</summary>
        public bool Within(int inner, int outer)
        {
            // Counted, so that a damaged save with a loop of groups cannot hang the game.
            var group = Group(inner);
            for (int depth = 0; group != null && depth <= groups.Count; depth++, group = Group(group.ParentId))
            {
                if (group.Id == outer) return true;
            }
            return false;
        }

        /// <summary>Moves a group inside another, or with 0 to the top.</summary>
        public CommandResult SetGroupParent(int id, int parent)
        {
            var group = Group(id);
            if (group == null) return CommandResult.Fail("There is no such group.");
            if (group.Owner != acting.Id) return NotYours(group.Owner);
            var above = Group(parent);
            if (parent != 0 && (above == null || !SameFleet(above.Kind, group.Kind) || above.Owner != group.Owner))
            {
                return CommandResult.Fail("That is not one of your groups for this kind of vehicle.");
            }
            if (Within(parent, id)) return CommandResult.Fail("A group cannot go inside itself.");
            group.ParentId = parent;
            return CommandResult.Success;
        }

        public CommandResult SetGroupFlag(int id, GroupFlag flag, bool on)
        {
            var group = Group(id);
            if (group == null) return CommandResult.Fail("There is no such group.");
            if (group.Owner != acting.Id) return NotYours(group.Owner);
            switch (flag)
            {
                case GroupFlag.KeepLength: group.KeepLength = on; break;
                case GroupFlag.Protected: group.Protected = on; break;
                default: return CommandResult.Fail("A group has no such setting.");
            }
            return CommandResult.Success;
        }

        /// <summary>
        /// The rule for a model in a group: the group's own, else one of a group around it, else
        /// the company's. A protected group takes nothing from further out.
        /// </summary>
        private ReplaceRule RuleFor(int owner, string from, int groupId)
        {
            var group = Group(groupId);
            for (int depth = 0; group != null && depth <= groups.Count; depth++, group = Group(group.ParentId))
            {
                var own = replaceRules.Find(r => r.Owner == owner && r.From == from && r.GroupId == group.Id);
                if (own != null) return own;
                if (group.Protected) return null;
            }
            return replaceRules.Find(r => r.Owner == owner && r.From == from && r.GroupId == 0);
        }

        /// <summary>The rule that applies to a model in a group, its own or inherited, or null.</summary>
        public ReplaceRule RuleInForce(int company, string from, int groupId) => RuleFor(company, from, groupId);

        private bool KeepsLength(Train train) => Group(train.GroupId)?.KeepLength ?? companies[train.Owner].ReplaceKeepLength;
    }
}
