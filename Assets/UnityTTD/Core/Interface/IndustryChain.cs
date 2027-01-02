using System.Collections.Generic;
using System.Linq;

namespace UnityTTD.Core
{
    /// <summary>Who makes what and who takes it, laid out in columns from raw materials to towns.</summary>
    public sealed class IndustryChain
    {
        public const string TownId = "";

        public sealed class Node
        {
            /// <summary>The industry type's id, or empty for towns.</summary>
            public string Id;
            public string Name;
            public int Column;
            public int Row;
        }

        public sealed class Link
        {
            public Node From;
            public Node To;
            public string Cargo;
        }

        public List<Node> Nodes { get; } = new List<Node>();
        public List<Link> Links { get; } = new List<Link>();
        public int Columns { get; private set; }
        public int Rows { get; private set; }

        /// <summary>
        /// The ids of one industry's own chain: itself, all that supply it however far back, and all
        /// that take what comes of it. Others that only share a supplier or a buyer are not of it.
        /// </summary>
        public HashSet<string> Around(string id)
        {
            var found = new HashSet<string> { id };
            foreach (bool upstream in new[] { true, false })
            {
                var seen = new HashSet<string> { id };
                var left = new Stack<string>();
                left.Push(id);
                while (left.Count > 0)
                {
                    var at = left.Pop();
                    foreach (var link in Links)
                    {
                        if ((upstream ? link.To.Id : link.From.Id) != at) continue;
                        var next = upstream ? link.From.Id : link.To.Id;
                        if (seen.Add(next)) left.Push(next);
                    }
                }
                found.UnionWith(seen);
            }
            return found;
        }

        /// <summary>
        /// Only industries that can be in this game are given. Mail, which towns send to towns, is
        /// left out, as is anything nothing takes.
        /// </summary>
        public static IndustryChain Of(Content content)
        {
            var chain = new IndustryChain();
            var nodes = content.industries.Select(i => new Node { Id = i.id, Name = i.name }).ToList();
            var town = new Node { Id = TownId, Name = "Towns" };
            foreach (var cargo in content.cargo)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    var from = content.industries[i];
                    if (!from.Outputs.Contains(cargo.id)) continue;
                    for (int j = 0; j < nodes.Count; j++)
                    {
                        var to = content.industries[j];
                        if (to.accepts != null && to.accepts.Contains(cargo.id)) chain.Links.Add(new Link { From = nodes[i], To = nodes[j], Cargo = cargo.id });
                    }
                    if (cargo.townHousesNeeded > 0) chain.Links.Add(new Link { From = nodes[i], To = town, Cargo = cargo.id });
                }
            }
            chain.Nodes.AddRange(nodes);
            if (chain.Links.Any(l => l.To == town)) chain.Nodes.Add(town);

            // One column further right than whatever supplies it. Bounded, in case a mod makes a ring.
            for (int pass = 0; pass < chain.Nodes.Count; pass++)
            {
                foreach (var link in chain.Links)
                {
                    if (link.From != link.To && link.To.Column <= link.From.Column && link.From.Column < chain.Nodes.Count) link.To.Column = link.From.Column + 1;
                }
            }
            chain.Columns = chain.Nodes.Count == 0 ? 0 : chain.Nodes.Max(n => n.Column) + 1;
            foreach (var column in chain.Nodes.GroupBy(n => n.Column))
            {
                int row = 0;
                foreach (var node in column) node.Row = row++;
                if (row > chain.Rows) chain.Rows = row;
            }
            return chain;
        }
    }
}
