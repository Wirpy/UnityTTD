using System.IO;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>
    /// Every file in saves/ was made by an earlier state of the game and must keep loading.
    /// Do not remake them when the game changes: that is what they are there to catch.
    /// </summary>
    public class OldSaveTests
    {
        [Test]
        public void SavesFromEarlierVersionsStillLoadAndRun()
        {
            var files = Directory.GetFiles(Path.Combine(TestContext.CurrentContext.TestDirectory, "saves"), "*.uttd");
            Assert.IsNotEmpty(files);
            foreach (var file in files)
            {
                var simulation = SaveGame.Read(File.ReadAllBytes(file));
                var date = simulation.Calendar.Date;
                for (int i = 0; i < 20000; i++) simulation.Step();
                Assert.Greater(simulation.Calendar.Date, date, file);
            }
        }
    }
}
