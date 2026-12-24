using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class ModPackageTests
    {
        private string folder;

        [SetUp]
        public void Start() => folder = Path.Combine(Path.GetTempPath(), "uttd-mods-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void Stop()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private static MemoryStream Zip(params string[] names)
        {
            var data = new MemoryStream();
            using (var archive = new ZipArchive(data, ZipArchiveMode.Create, true))
            {
                foreach (var name in names)
                {
                    using (var writer = new StreamWriter(archive.CreateEntry(name).Open())) writer.Write("{}");
                }
            }
            data.Position = 0;
            return data;
        }

        [Test]
        public void AModIsUnpackedWithoutItsOuterFolderOrAnythingItShouldNotHold()
        {
            Directory.CreateDirectory(folder);
            var zip = Zip("Trams/content.json", "Trams/sounds/Cash.wav", "Trams/run.exe", "Trams/../../escaped.json", "Trams/graphics/../../up.png", "other.json");
            var name = ModPackage.Install(zip, folder, "https://example.com/files/My_trams.zip?v=2");
            Assert.AreEqual("My trams", name);
            var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);
            Assert.AreEqual(2, files.Length);
            StringAssert.EndsWith("content.json", files[0]);
            StringAssert.EndsWith("Cash.wav", files[1]);
            Assert.IsFalse(File.Exists(Path.Combine(folder, "..", "escaped.json")));
        }

        [Test]
        public void AZipThatIsNoModIsRefused()
        {
            Assert.Throws<ModException>(() => ModPackage.Install(Zip("readme.md", "photos/a.png"), folder, "x.zip"));
            Assert.Throws<ModException>(() => ModPackage.Install(new MemoryStream(Encoding.ASCII.GetBytes("not a zip")), folder, "x.zip"));
            Assert.IsFalse(Directory.Exists(Path.Combine(folder, "x")));
        }

        [Test]
        public void AWavFileIsRead()
        {
            var data = new MemoryStream();
            using (var w = new BinaryWriter(data))
            {
                w.Write("RIFF".ToCharArray());
                w.Write(40);
                w.Write("WAVEfmt ".ToCharArray());
                w.Write(16);
                w.Write((short)1);
                w.Write((short)1);
                w.Write(22050);
                w.Write(44100);
                w.Write((short)2);
                w.Write((short)16);
                w.Write("data".ToCharArray());
                w.Write(4);
                w.Write((short)16384);
                w.Write((short)-32768);
            }
            Assert.IsTrue(WavFile.TryRead(data.ToArray(), out var samples, out var channels, out var rate));
            CollectionAssert.AreEqual(new[] { 0.5f, -1f }, samples);
            Assert.AreEqual(1, channels);
            Assert.AreEqual(22050, rate);
            Assert.IsFalse(WavFile.TryRead(new byte[20], out _, out _, out _));
        }
    }
}
