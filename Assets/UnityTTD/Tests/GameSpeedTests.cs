using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class GameSpeedTests
    {
        [Test]
        public void FasterGoesRoundAndSlowerStopsAtNormal()
        {
            Assert.AreEqual(1, GameSpeed.Faster(0f));
            Assert.AreEqual(2, GameSpeed.Faster(1f));
            Assert.AreEqual(16, GameSpeed.Faster(8f));
            Assert.AreEqual(1, GameSpeed.Faster(16f));
            Assert.AreEqual(8, GameSpeed.Slower(16f));
            Assert.AreEqual(1, GameSpeed.Slower(1f));
            Assert.AreEqual(1, GameSpeed.Slower(0f));
        }

        [Test]
        public void ShortfallIsOnlySaidOnceTheMeasureIsFresh()
        {
            Assert.IsTrue(GameSpeed.FallsShort(16f, 9, 3));
            Assert.IsFalse(GameSpeed.FallsShort(16f, 9, 1));
            Assert.IsFalse(GameSpeed.FallsShort(16f, 15.8, 3));
            Assert.IsFalse(GameSpeed.FallsShort(0f, 0, 3));
        }
    }
}
