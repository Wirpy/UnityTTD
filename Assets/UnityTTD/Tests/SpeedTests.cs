using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>What is done piecemeal to keep large maps quick must come to the same as doing it all at once.</summary>
    public class SpeedTests
    {
        private static Simulation Game(int size, int rivals) => new Simulation(new GameSettings
        {
            seed = 5, mapSize = size, hillHeight = 4, seaCoasts = 2, rivers = 2, rivals = rivals, rivalStartInterval = 0,
            startMoney = 1000000, townNumber = 2,
        });

        private static void Play(Simulation game, int days)
        {
            for (int i = (int)(days * game.Settings.daySeconds / Simulation.StepSeconds); i > 0; i--) game.Step();
        }

        private static (int, float, float)[] Totals(Simulation game) =>
            game.Towns.Select(t => (t.Population, t.TravelWeight, t.MailWeight)).ToArray();

        [Test]
        public void CountingOnlyTheHousesThatChangedMatchesCountingThemAll()
        {
            var game = Game(256, rivals: 3);
            var before = Totals(game);
            Play(game, 200);
            var counted = Totals(game);
            CollectionAssert.AreNotEqual(before, counted, "The towns should have grown.");

            typeof(Simulation).GetMethod("UpdateHousesInReach", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(game, null);
            CollectionAssert.AreEqual(Totals(game), counted);
        }

        [Test]
        public void ABusCutOffFromItsDepotStillGoesForServiceOnceTheRoadIsBack()
        {
            var game = new Simulation(new GameSettings());
            var depot = game.RoadDepots[0];
            var bus = game.Buses[0];
            int owner = game.Map.OwnerAt(depot);
            game.Map.SetOwner(depot, Simulation.Nobody);
            // Long enough for a service to fall due with nowhere to go.
            Play(game, 400);
            Assert.IsFalse(bus.Uses(depot));
            game.Map.SetOwner(depot, owner);
            bool went = false;
            for (int i = 0; i < 4000 && !went; i++)
            {
                game.Step();
                went = bus.Uses(depot);
            }
            Assert.IsTrue(went);
        }

        [Test]
        public void TheWoodsOfALargeMapGrowAFewRowsADay()
        {
            var game = Game(384, rivals: 0);
            game.Settings.treeGrowth = true;
            var sapling = new TileCoord(0, 0);
            for (int i = 0; i < game.Map.Area; i++)
            {
                var tile = new TileCoord(i % game.Map.Width, i / game.Map.Width);
                if (game.Map[tile] != TileType.Grass) continue;
                sapling = tile;
                break;
            }
            game.Map[sapling] = TileType.Trees;
            game.Map.SetSapling(sapling, 3);
            Play(game, 32);
            // Its row has had exactly one turn in the month.
            Assert.AreEqual(2, game.Map.TreeMonthsToGrow(sapling));
        }
    }
}
