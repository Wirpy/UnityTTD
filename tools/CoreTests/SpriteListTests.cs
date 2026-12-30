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
            var asked = SpriteList.ToolIcons.Concat(SpriteList.ToolbarIcons);
            foreach (var name in asked) Assert.IsTrue(icons.ContainsKey(name), name);
        }

        [Test]
        public void EveryBridgeAndSignalHasAPicture()
        {
            var icons = Read("icons");
            foreach (var kind in Enum.GetValues(typeof(BridgeKind))) Assert.IsTrue(icons.ContainsKey("bridge:" + (int)kind), kind.ToString());
            foreach (var kind in Enum.GetValues(typeof(SignalType))) Assert.IsTrue(icons.ContainsKey("signal:" + (int)kind), kind.ToString());
        }

        [Test]
        public void EveryButtonOfTheVehicleWindowsHasAnIcon()
        {
            var icons = Read("icons");
            foreach (var end in new[] { "train", "road", "ship", "aircraft" })
            {
                foreach (var start in new[] { "clone_", "sell_", "sell_all_", "replace_" }) Assert.IsTrue(icons.ContainsKey(start + end), start + end);
            }
            foreach (var name in new[] { "locate", "details", "refit", "turn", "orders", "ignore_signal", "to_rail_depot", "to_road_depot", "to_hangar",
                "to_ship_depot", "stopped", "rail_ns", "rail_ne", "rail_ew", "rail_nw", "road_x", "road_y", "running", "resize", "pin_up", "pin_down", "shade", "unshade" }) Assert.IsTrue(icons.ContainsKey(name), name);
        }

        [Test]
        public void EveryShipAndAircraftHasASidePicture()
        {
            var pictures = Read("vehicles");
            var settings = new GameSettings();
            foreach (var type in settings.ships.Concat(settings.planes)) Assert.IsTrue(pictures.ContainsKey(type.model.ToString()), type.name);
        }
    }
}
