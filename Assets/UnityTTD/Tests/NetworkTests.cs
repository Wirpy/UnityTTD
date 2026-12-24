using System;
using System.Threading;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class NetworkTests
    {
        private HostSession host;

        [SetUp]
        public void Start() => host = new HostSession(
            new Simulation(new GameSettings { startMoney = 1000000 }, CargoTests.TestContent()), 0);

        [TearDown]
        public void Stop() => host.Dispose();

        private void Until(Func<bool> done, params GameSession[] players)
        {
            for (int i = 0; i < 2000 && !done(); i++)
            {
                host.Poll();
                foreach (var player in players) player.Poll();
                Thread.Sleep(1);
            }
            Assert.IsTrue(done(), "Gave up waiting.");
        }

        private ClientSession Join(bool ownCompany, params GameSession[] others)
        {
            var player = new ClientSession("127.0.0.1", host.Port, "Ada", ownCompany);
            var all = new GameSession[others.Length + 1];
            others.CopyTo(all, 0);
            all[others.Length] = player;
            Until(() => player.Game != null || player.Ended != null, all);
            Assert.IsNull(player.Ended);
            return player;
        }

        private bool Same(GameSession player) => player.Game != null && StateHash.Of(player.Game) == StateHash.Of(host.Game);

        [Test]
        public void APlayerWhoJoinsSeesTheGameAndStaysInStep()
        {
            host.Step(500);
            using (var player = Join(false))
            {
                Assert.AreEqual(0, player.Company);
                Assert.IsTrue(Same(player));

                CommandResult? mine = null;
                player.Do(new BorrowCommand(false), r => mine = r);
                host.Do(new BuyBusCommand(host.Game.Stops[0].Tile, host.Game.Stops[1].Tile));
                Until(() => mine.HasValue, player);
                for (int i = 0; i < 100; i++) host.Step(20);

                Until(() => Same(player), player);
                Assert.IsTrue(mine.Value.Ok, mine.Value.Error);
                Assert.AreEqual(host.Game.Companies[0].Loan, player.Game.Companies[0].Loan);
                Assert.AreEqual(2, player.Game.Buses.Count);
                Assert.AreEqual("Ada joined.", player.Notice);
            }
        }

        [Test]
        public void ARivalGetsACompanyAndCanOnlyActForIt()
        {
            using (var rival = Join(true))
            {
                Assert.AreEqual(1, rival.Company);
                double hostLoan = host.Game.Companies[0].Loan;

                CommandResult? done = null;
                rival.Do(new BorrowCommand(false), r => done = r);
                Until(() => done.HasValue, rival);

                Assert.AreEqual(hostLoan, host.Game.Companies[0].Loan);
                Assert.Greater(host.Game.Companies[1].Loan, hostLoan);

                using (var second = Join(false, rival))
                {
                    host.Step(300);
                    Until(() => Same(rival) && Same(second), rival, second);
                }
            }
        }

        [Test]
        public void APlayersCompanyGoesBankruptAndTheyCanStartAgain()
        {
            host.Dispose();
            host = new HostSession(new Simulation(
                new GameSettings { daySeconds = 0.05f, startMoney = 0, startLoan = 100000, maxLoan = 10000 }, new Content()), 0);
            using (var player = Join(true))
            {
                // Offered for sale in the seventh month, closed in the tenth.
                host.Step(220);
                Assert.IsTrue(host.Game.IsForSale(host.Game.Companies[1]));
                Assert.IsFalse(host.Game.Companies[1].Closed);
                host.Step(100);
                Assert.IsTrue(host.Game.Companies[0].Closed, "the host's company too");
                Assert.IsTrue(host.Game.Companies[1].Closed);
                Until(() => Same(player), player);

                CommandResult? done = null;
                player.Do(new BorrowCommand(false), r => done = r);
                Until(() => done.HasValue, player);
                Assert.IsFalse(done.Value.Ok);

                done = null;
                player.Do(new RestartCompanyCommand(), r => done = r);
                Until(() => done.HasValue, player);
                Assert.IsTrue(done.Value.Ok, done.Value.Error);
                Assert.IsFalse(host.Game.Companies[1].Closed);
                Assert.AreEqual(0, host.Game.Companies[1].MonthsInTrouble);
                Assert.AreEqual("Ada's company", host.Game.Companies[1].Name);
                Until(() => Same(player), player);
            }
        }

        [Test]
        public void AGameThatHasDriftedIsSentAgain()
        {
            using (var player = Join(false))
            {
                // Something only this computer did.
                Assert.IsTrue(player.Game.Borrow().Ok);
                int copy = player.Copy;
                host.Step(NetProtocol.StepsBetweenChecks);

                Until(() => player.Copy > copy, player);
                Assert.IsTrue(Same(player));
            }
        }

        [Test]
        public void ABusyGameStaysInStepForYearsWithoutBeingSentAgain()
        {
            host.Dispose();
            var busy = SaveTests.Busy();
            for (int i = 0; i < 2000; i++) busy.Step();
            host = new HostSession(busy, 0);
            using (var player = Join(true))
            {
                int copy = player.Copy;
                for (int i = 0; i < 200; i++)
                {
                    host.Step(200);
                    if (i == 20) host.Do(new SellTruckCommand());
                    if (i == 40) player.Do(new BorrowCommand(true));
                    host.Poll();
                    player.Poll();
                }

                Until(() => Same(player), player);
                Assert.AreEqual(copy, player.Copy);
            }
        }

        [Test]
        public void TheWrongPasswordIsRefused()
        {
            host.Dispose();
            host = new HostSession(new Simulation(new GameSettings()), 0, "secret");
            using (var player = new ClientSession("127.0.0.1", host.Port, "Ada", false, "guess"))
            {
                Until(() => player.Ended != null, player);
                Assert.AreEqual("That is not the password.", player.Ended);
                Assert.IsNull(player.Game);
            }
        }

        [Test]
        public void ThePlayerIsToldWhenTheHostLeaves()
        {
            using (var player = Join(false))
            {
                host.Dispose();
                Until(() => player.Ended != null, player);
            }
        }
    }
}
