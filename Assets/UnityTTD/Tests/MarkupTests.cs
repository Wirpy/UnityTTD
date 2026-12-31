using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class MarkupTests
    {
        private static bool Painted(byte[] pixels, int width, int height, int x, int y) => pixels[((height - 1 - y) * width + x) * 4] == 200;

        [Test]
        public void LineIsCountedFromTheTopOfAPictureKeptBottomUp()
        {
            var pixels = new byte[20 * 10 * 4];
            Markup.Line(pixels, 20, 10, 2f, 1.5f, 15f, 1.5f, 1f, 200, 0, 0);

            Assert.IsTrue(Painted(pixels, 20, 10, 2, 1));
            Assert.IsTrue(Painted(pixels, 20, 10, 14, 1));
            Assert.IsFalse(Painted(pixels, 20, 10, 8, 8));
            // The second row from the top is the second row from the end.
            Assert.AreEqual(200, pixels[(8 * 20 + 8) * 4]);
        }

        [Test]
        public void LineOffThePictureIsCutOff()
        {
            var pixels = new byte[8 * 8 * 4];

            Assert.DoesNotThrow(() => Markup.Line(pixels, 8, 8, -30f, -30f, 30f, 30f, 3f, 200, 0, 0));
            Assert.IsTrue(Painted(pixels, 8, 8, 4, 4));
        }

        [Test]
        public void BitmapHasAHeaderAndSwapsRedAndBlue()
        {
            var bitmap = Markup.Bitmap(new byte[] { 1, 2, 3, 0, 4, 5, 6, 0 }, 2, 1);

            Assert.AreEqual(40 + 8, bitmap.Length);
            Assert.AreEqual(40, bitmap[0]);
            Assert.AreEqual(2, bitmap[4]);
            Assert.AreEqual(1, bitmap[8]);
            Assert.AreEqual(32, bitmap[14]);
            CollectionAssert.AreEqual(new byte[] { 3, 2, 1, 255, 6, 5, 4, 255 }, new System.ArraySegment<byte>(bitmap, 40, 8));
        }
    }
}
