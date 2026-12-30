using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>What Shift holds a drag to.</summary>
    public class HeadingTests
    {
        private static readonly TileCoord Start = new TileCoord(20, 20);

        [TestCase(5, 0, 1, 0)]
        [TestCase(5, 2, 1, 0)]
        [TestCase(5, 3, 1, 1)]
        [TestCase(-4, 4, -1, 1)]
        [TestCase(1, -6, 0, -1)]
        [TestCase(0, 0, 0, 0)]
        public void TheNearestOfEightWaysIsTaken(int dx, int dy, int x, int y) =>
            Assert.AreEqual((x, y), BuildPlan.Heading(Start, Start.Offset(dx, dy)));

        [Test]
        public void TheLineKeepsItsWayWhereverTheMouseGoes()
        {
            var line = BuildPlan.Along(Start, Start.Offset(6, 3), (1, 0));
            Assert.AreEqual(7, line.Count);
            Assert.IsTrue(line.All(t => t.Y == Start.Y));
            Assert.AreEqual(Start.Offset(3, 3), BuildPlan.Along(Start, Start.Offset(4, 2), (1, 1)).Last());
            // Dragged back past the start, it stays at the start.
            Assert.AreEqual(1, BuildPlan.Along(Start, Start.Offset(-5, 0), (1, 0)).Count);
        }
    }
}
