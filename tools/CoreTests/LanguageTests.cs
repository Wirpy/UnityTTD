using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class LanguageTests
    {
        private static Translation Read(string code) =>
            Translation.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Lang", code + ".txt")));

        [Test]
        public void EveryLanguageHasTheSameLines()
        {
            var german = Read("de").Keys.ToList();
            Assert.Greater(german.Count, 200);
            foreach (var code in new[] { "fr", "sv" }) CollectionAssert.AreEquivalent(german, Read(code).Keys, code);
        }

        [Test]
        public void WhatIsNotTranslatedStaysEnglish()
        {
            var swedish = Read("sv");
            Assert.AreEqual("Nytt spel", swedish["New game"]);
            Assert.AreEqual("Anything else", swedish["Anything else"]);
        }
    }
}
