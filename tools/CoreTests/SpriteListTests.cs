using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class SpriteListTests
    {
        private static System.Collections.Generic.Dictionary<string, SpriteRect> Read(string name) =>
            SpriteList.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "OpenGFX", name + ".txt")));

        [Test]
        public void EveryFrameOfEveryEffectHasASprite()
        {
            var sprites = Read("effects");
            foreach (EffectKind kind in Enum.GetValues(typeof(EffectKind)))
            {
                for (int frame = 0; frame < Puff.Frames(kind); frame++)
                    Assert.IsTrue(sprites.ContainsKey(SpriteList.Frame(kind, frame)), SpriteList.Frame(kind, frame));
            }
        }

        [Test]
        public void EveryIconAskedForIsThere()
        {
            var icons = Read("icons");
            var asked = SpriteList.ToolIcons.Concat(SpriteList.WindowIcons.Where(n => n != null))
                .Concat(new[] { "finances", "companies", "pause", "play", "fast", "menu" });
            foreach (var name in asked) Assert.IsTrue(icons.ContainsKey(name), name);
        }
    }
}
