using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class MultiplayerExtrasTests
    {
        private HostSession host;

        [SetUp]
        public void Start() => host = New();

        [TearDown]
        public void Stop() => host.Dispose();

        private static HostSession New(bool dedicated = false, string password = "") => new HostSession(
            new Simulation(new GameSettings { startMoney = 1000000 }, CargoTests.TestContent()), 0, password, "Host", dedicated);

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

        private ClientSession Join(string name, bool ownCompany = false, bool spectate = false, string companyPassword = "", params GameSession[] others)
        {
            var player = new ClientSession("127.0.0.1", host.Port, name, ownCompany, "", spectate, companyPassword);
            var all = others.Concat(new GameSession[] { player }).ToArray();
            Until(() => (player.Game != null && player.Roster.Count > 0) || player.Ended != null, all);
            Assert.IsNull(player.Ended);
            return player;
        }

        private static bool Heard(GameSession session, string line) => session.ChatLog.Contains(line);

        [Test]
        public void ChatReachesEveryoneATeamOrOnePlayer()
        {
            using (var ada = Join("Ada"))
            using (var bo = Join("Bo", ownCompany: true, others: ada))
            {
                ada.Say("hello\nall");
                Until(() => Heard(bo, "Ada: hello all"), ada, bo);
                Assert.IsTrue(Heard(host, "Ada: hello all"));
                Assert.IsTrue(Heard(ada, "Ada: hello all"));

                ada.Say("our plan", ChatTo.Company);
                bo.Say("just you", ChatTo.Player, ada.Id);
                Until(() => Heard(ada, "Bo to Ada: just you") && Heard(host, "Ada (team): our plan"), ada, bo);
                Assert.IsFalse(Heard(bo, "Ada (team): our plan"));
                Assert.IsFalse(Heard(host, "Bo to Ada: just you"));
            }
        }

        [Test]
        public void ASpectatorWatchesInStepAndCannotAct()
        {
            using (var watcher = Join("Ada", spectate: true))
            {
                Assert.AreEqual(GameSession.Spectator, watcher.Company);
                CommandResult? done = null;
                watcher.Do(new BorrowCommand(true), r => done = r);
                double loan = host.Game.Companies[0].Loan;
                for (int i = 0; i < 20; i++)
                {
                    host.Step(10);
                    watcher.Poll();
                }
                Assert.AreEqual(loan, host.Game.Companies[0].Loan);

                watcher.MoveTo(GameSession.NewCompany);
                Until(() => watcher.Company == 1, watcher);
                Assert.AreEqual("Ada's company", host.Game.Companies[1].Name);
                Until(() => StateHash.Of(watcher.Game) == StateHash.Of(host.Game), watcher);
            }
        }

        [Test]
        public void ACompanyPasswordKeepsOthersOut()
        {
            using (var ada = Join("Ada", ownCompany: true))
            {
                ada.SetCompanyPassword("mine");
                Until(() => host.HasCompanyPassword(1), ada);

                using (var bo = Join("Bo", spectate: true, others: ada))
                {
                    bo.MoveTo(1, "guess");
                    Until(() => Heard(bo, "That is not the company's password."), ada, bo);
                    Assert.AreEqual(GameSession.Spectator, bo.Company);
                    bo.MoveTo(1, "mine");
                    Until(() => bo.Company == 1, ada, bo);
                }
            }
            using (var back = Join("Ada", ownCompany: true))
            {
                Assert.AreEqual(GameSession.Spectator, back.Company, "No password given.");
            }
            using (var back = Join("Ada", ownCompany: true, companyPassword: "mine"))
            {
                Assert.AreEqual(1, back.Company);
                Assert.AreEqual(2, host.Game.Companies.Count);
            }
        }

        [Test]
        public void TooManyWrongPasswordsDropThePlayer()
        {
            host.SetPasswordOf(0, "mine");
            using (var player = Join("Ada", spectate: true))
            {
                for (int i = 0; i < 6; i++) player.MoveTo(0, "guess" + i);
                Until(() => player.Ended != null, player);
                Assert.AreEqual("Too many wrong passwords.", player.Ended);
            }
        }

        [Test]
        public void TheHostCanKickAndBan()
        {
            int kept = 0;
            host.BansChanged = () => kept++;
            using (var ada = Join("Ada"))
            {
                Assert.IsTrue(host.Kick(ada.Id, "too slow"));
                Until(() => ada.Ended != null, ada);
                Assert.AreEqual("The host removed you: too slow", ada.Ended);
            }
            using (var again = Join("Ada"))
            {
                Assert.IsTrue(host.Ban(again.Id));
                Until(() => again.Ended != null, again);
            }
            Assert.AreEqual(1, kept);
            using (var refused = new ClientSession("127.0.0.1", host.Port, "Ada", false))
            {
                Until(() => refused.Ended != null, refused);
                Assert.AreEqual("You are banned from this game.", refused.Ended);
            }
            Assert.IsTrue(host.Unban("127.0.0.1"));
            using (Join("Ada"))
            {
            }
        }

        [Test]
        public void ADedicatedServerIsRunByAnAdmin()
        {
            host.Dispose();
            host = New(dedicated: true);
            host.AdminPassword = "boss";
            using (var ada = Join("Ada"))
            using (var bo = Join("Bo", ownCompany: true, others: ada))
            {
                Assert.AreEqual(2, host.Roster.Count);
                ada.Admin("wrong", "pause");
                Until(() => Heard(ada, "That is not the admin password."), ada, bo);
                Assert.IsFalse(host.Paused);
                ada.Admin("boss", "pause");
                Until(() => Heard(bo, "Server: The game is paused."), ada, bo);
                Assert.IsTrue(host.Paused);
                ada.Admin("boss", $"kick {bo.Id}");
                Until(() => bo.Ended != null, ada, bo);
                Until(() => ada.Roster.Count == 1, ada);
                CommandResult? done = null;
                host.Do(new BorrowCommand(true), r => done = r);
                Assert.IsFalse(done.Value.Ok);
            }
        }

        [Test]
        public void ReplacingTheGameSendsItToEveryone()
        {
            using (var ada = Join("Ada", ownCompany: true))
            {
                int copy = ada.Copy;
                host.Replace(new Simulation(new GameSettings { seed = 9 }, CargoTests.TestContent()));
                Until(() => ada.Copy > copy && ada.Company == GameSession.Spectator, ada);
                Assert.AreEqual(1, ada.Game.Companies.Count);
                Assert.AreEqual(9, ada.Game.Settings.seed);
            }
        }

        [Test]
        public void ASearchFindsAnOpenGame()
        {
            using (var announcer = new LanDiscovery.Announcer(host, "Sunday game", 0))
            using (var search = new LanDiscovery.Search())
            {
                search.Ask("127.0.0.1", announcer.ListensOn);
                for (int i = 0; i < 2000 && search.Found.Count == 0; i++)
                {
                    announcer.Poll();
                    search.Poll();
                    Thread.Sleep(1);
                }
                var game = search.Found.Single();
                Assert.AreEqual("Sunday game", game.Name);
                Assert.AreEqual(host.Port, game.Port);
                Assert.AreEqual(1, game.Players);
                Assert.IsTrue(game.SameVersion);
                Assert.IsFalse(game.HasPassword);
            }
        }

        [TestCase("192.168.1.20", 3990)]
        [TestCase("255.255.255.255", 65535)]
        [TestCase("8.8.4.4", 1)]
        public void AnInviteCodeHoldsAnAddress(string address, int port)
        {
            var code = InviteCode.Make(address, port);
            Assert.AreEqual(12, code.Length);
            Assert.IsTrue(InviteCode.TryRead(" " + code.ToLowerInvariant(), out var read, out int readPort));
            Assert.AreEqual(address, read);
            Assert.AreEqual(port, readPort);
        }

        [Test]
        public void AMistypedInviteCodeIsNoticed()
        {
            var code = InviteCode.Make("192.168.1.20", 3990);
            var wrong = (code[0] == '2' ? "3" : "2") + code.Substring(1);
            Assert.IsFalse(InviteCode.TryRead(wrong, out _, out _));
            Assert.IsFalse(InviteCode.TryRead("192.168.1.20", out _, out _));
            Assert.IsNull(InviteCode.Make("my-pc", 3990));
        }

        [Test]
        public void TheServerReadsItsCommandLine()
        {
            var options = ServerOptions.Parse(new[] { "game.exe", "-batchmode", "-dedicated", "-port", "4000", "-password", "pw", "-players", "99" });
            Assert.IsTrue(options.Dedicated);
            Assert.AreEqual(4000, options.Port);
            Assert.AreEqual("pw", options.Password);
            Assert.AreEqual(HostSession.MostPlayers, options.Players);
            Assert.AreEqual(1, options.Problems.Count);
        }
    }
}
