using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class SelfTestTests
    {
        private static readonly string[] Scenarios = SelfTestScenarios.Names.ToArray();

        [TestCaseSource(nameof(Scenarios))]
        public void AScenarioOfTheSelfTestPasses(string name)
        {
            var result = SelfTestScenarios.Run(name);
            Assert.IsNull(result.Failure);
        }

        [Test]
        public void FrameTimesAreSummedUpAndReadBack()
        {
            var result = FrameResult.Of(Enumerable.Range(1, 200).Select(i => (double)i));
            Assert.AreEqual(101, result.Median);
            Assert.AreEqual(198, result.Slowest);
            var read = FrameResult.Read(new[] { result.Write("near"), "not a line" });
            Assert.AreEqual(1, read.Count);
            Assert.AreEqual(101, read["near"].Median);
        }

        [Test]
        public void OnlyARealSlowingCounts()
        {
            var before = new FrameResult(3, 6);
            Assert.IsFalse(new FrameResult(3.4, 7.5).SlowerThan(before));
            Assert.IsTrue(new FrameResult(3.6, 6).SlowerThan(before));
            Assert.IsTrue(new FrameResult(3, 9).SlowerThan(before));
        }

        [Test]
        public void ChangedPointsOfAPictureAreCountedAndMarked()
        {
            var before = new byte[] { 10, 10, 10, 255, 10, 10, 10, 255 };
            var after = new byte[] { 20, 10, 10, 255, 200, 10, 10, 255 };
            var marked = new byte[8];
            Assert.AreEqual(0.5, PictureCompare.Changed(before, after, marked));
            Assert.AreEqual(255, marked[4]);
            Assert.AreEqual(0, marked[5]);
            Assert.AreEqual(1, PictureCompare.Changed(before, new byte[4]));
        }
    }
}
