using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>The sizes of the piles of cargo that are drawn.</summary>
    public class CargoPileTests
    {
        [Test]
        public void ALoadFillsByQuartersAndOnlyAFullOneLooksFull()
        {
            Assert.AreEqual(0, CargoPiles.LoadStep(0, 30));
            Assert.AreEqual(1, CargoPiles.LoadStep(1, 30));
            Assert.AreEqual(2, CargoPiles.LoadStep(15, 30));
            Assert.AreEqual(3, CargoPiles.LoadStep(29, 30));
            Assert.AreEqual(CargoPiles.LoadSteps, CargoPiles.LoadStep(30, 30));
        }

        [Test]
        public void MoreWaitingShowsMore()
        {
            Assert.AreEqual(0, CargoPiles.At(0));
            Assert.AreEqual(1, CargoPiles.At(1));
            Assert.AreEqual(2, CargoPiles.At(20));
            Assert.AreEqual(CargoPiles.Most, CargoPiles.At(4096));
        }

        [Test]
        public void EveryCargoKeepsAPlaceWhenRoomIsShort()
        {
            var counts = new[] { 8, 1, 4 };
            CargoPiles.Fit(counts, 6);
            Assert.AreEqual(6, counts[0] + counts[1] + counts[2]);
            Assert.AreEqual(1, counts[1]);
            Assert.That(counts[0], Is.LessThanOrEqualTo(3));
        }

        [Test]
        public void AnIndustryNobodyCollectsFromFillsItsYard()
        {
            var simulation = TransportTests.Rich();
            Industry mine = null;
            foreach (var industry in simulation.Cargo.Industries)
            {
                if (industry.Type.produces == "coal") mine = industry;
            }
            Assert.IsNotNull(mine);
            Assert.AreEqual(0, CargoPiles.InYard(mine.LeftBehind("coal")));
            TransportTests.Run(simulation, 120f);
            Assert.AreEqual(CargoPiles.MostInYard, CargoPiles.InYard(mine.LeftBehind("coal")));

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            SaveTests.AssertSame(simulation, loaded);
        }
    }
}
