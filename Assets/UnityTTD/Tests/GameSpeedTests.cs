using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class GameSpeedTests
    {
        [Test]
        public void FastForwardSpeedStaysBetweenTwoAndSixteen()
        {
            Assert.AreEqual(4, GameSpeed.Faster(2));
            Assert.AreEqual(16, GameSpeed.Faster(8));
            Assert.AreEqual(16, GameSpeed.Faster(16));
            Assert.AreEqual(8, GameSpeed.Slower(16));
            Assert.AreEqual(2, GameSpeed.Slower(4));
            Assert.AreEqual(2, GameSpeed.Slower(2));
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
