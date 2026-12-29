using System.Collections.Generic;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    public class ViewingTests
    {
        private static Simulation Flat() => new Simulation(new GameSettings { hillHeight = 0, startMoney = 10000000, startYear = 2010, vehicleBreakdowns = 0 });

        /// <summary>A corner of bare ground this large.</summary>
        private static TileCoord Open(Simulation game, int width, int height)
        {
            for (int y = 1; y < game.Map.Height - height - 1; y++)
            {
                for (int x = 1; x < game.Map.Width - width - 1; x++)
                {
                    bool clear = true;
                    for (int j = -1; j <= height; j++)
                    {
                        for (int i = -1; i <= width; i++) clear &= game.Map[new TileCoord(x + i, y + j)] == TileType.Grass;
                    }
                    if (clear) return new TileCoord(x, y);
                }
            }
            Assert.Fail("No open ground.");
            return default;
        }

        private static void Do(Simulation game, Command command)
        {
            var result = game.Execute(command);
            Assert.IsTrue(result.Ok, result.Error);
        }

        [Test]
        public void ASignMovesButNotOntoAnother()
        {
            var game = Flat();
            var at = Open(game, 4, 1);
            Do(game, new PlaceSignCommand(at, "Here"));
            Do(game, new PlaceSignCommand(at.Offset(1, 0), "There"));
            Assert.IsFalse(game.Execute(new MoveSignCommand(game.Signs[0].Id, at.Offset(1, 0))).Ok);
            Do(game, new MoveSignCommand(game.Signs[0].Id, at.Offset(2, 0)));
            Assert.AreEqual("Here", game.SignAt(at.Offset(2, 0)).Text);
            Assert.IsNull(game.SignAt(at));
        }

        [Test]
        public void AStationNameStaysOverItsStationAndIsSaved()
        {
            var game = Flat();
            var at = Open(game, 6, 3);
            for (int i = 0; i < 4; i++) Do(game, new BuildRoadCommand(at.Offset(i, 0)));
            Do(game, new BuildStopCommand(at.Offset(1, 0)));
            Do(game, new BuildStopCommand(at.Offset(2, 0)));
            var stop = at.Offset(1, 0);
            Assert.IsFalse(game.Execute(new MoveStationNameCommand(stop, at.Offset(3, 2))).Ok);
            Do(game, new MoveStationNameCommand(stop, at.Offset(2, 0)));
            Assert.AreEqual(at.Offset(2, 0), game.NamePlaceOf(stop));

            var loaded = SaveGame.Read(SaveGame.Write(game));
            Assert.AreEqual(at.Offset(2, 0), loaded.NamePlaceOf(stop));

            // With the ground it was moved to gone, the name goes back.
            Do(game, new ClearTileCommand(at.Offset(2, 0)));
            Assert.AreEqual(stop, game.NamePlaceOf(stop));
        }

        [Test]
        public void AWaypointOverSeveralTracksHasOneNameThatMovesAndIsSaved()
        {
            var game = Flat();
            var first = Open(game, 3, 4).Offset(1, 0);
            var second = first.Offset(0, 1);
            var third = first.Offset(0, 2);
            for (int y = 0; y < 3; y++)
            {
                var row = new List<TileCoord> { first.Offset(-1, y), first.Offset(0, y), first.Offset(1, y) };
                Do(game, new BuildRailLineCommand(row));
            }
            Do(game, new BuildRailWaypointLineCommand(first, second));
            Assert.AreEqual(first, game.WaypointNamePlace(second), "Over the part built first.");

            Assert.IsFalse(game.Execute(new MoveWaypointNameCommand(first, third)).Ok, "Not off the waypoint.");
            Do(game, new MoveWaypointNameCommand(first, second));
            Assert.AreEqual(second, game.WaypointNamePlace(first));

            Do(game, new RenamePlaceCommand(second, "Junction"));
            Assert.AreEqual("Junction", game.PlaceNameAt(first));
            // A track added later goes by the same name, written where it was.
            Do(game, new BuildRailWaypointCommand(third));
            Assert.AreEqual("Junction", game.PlaceNameAt(third));
            Assert.AreEqual(second, game.WaypointNamePlace(third));

            var loaded = SaveGame.Read(SaveGame.Write(game));
            Assert.AreEqual(second, loaded.WaypointNamePlace(first));
            Assert.AreEqual("Junction", loaded.PlaceNameAt(third));

            // With the track it was moved to gone, the name goes back and is kept.
            Do(game, new RemoveRailCommand(second));
            Assert.AreEqual(third, game.WaypointNamePlace(third));
            Assert.AreEqual("Junction", game.PlaceNameAt(first));
            Assert.AreEqual("Junction", game.PlaceNameAt(third));
        }

        [Test]
        public void TheStationListFiltersByKindAndCargo()
        {
            var filter = new StationFilter();
            var none = new List<string>();
            var coal = new List<string> { "coal" };
            Assert.IsTrue(filter.Matches(Facilities.Train, none));
            filter.Facilities = Facilities.BusStop | Facilities.Dock;
            Assert.IsFalse(filter.Matches(Facilities.Train, coal));
            Assert.IsTrue(filter.Matches(Facilities.Train | Facilities.Dock, coal));
            filter.Without.Add("coal");
            Assert.IsFalse(filter.Matches(Facilities.Dock, coal));
            Assert.IsTrue(filter.Matches(Facilities.Dock, new List<string> { "coal", "mail" }));
            filter.Unrated = false;
            Assert.IsFalse(filter.Matches(Facilities.Dock, none));
        }

        [Test]
        public void AStationOffersWhatAllItsPartsDo()
        {
            var game = Flat();
            var at = Open(game, 6, 1);
            for (int i = 0; i < 4; i++) Do(game, new BuildRoadCommand(at.Offset(i, 0)));
            Do(game, new BuildStopCommand(at.Offset(1, 0)));
            var (has, rated) = game.StationOffers(at.Offset(1, 0));
            Assert.AreEqual(Facilities.BusStop, has);
            Assert.IsEmpty(rated);
        }

        [Test]
        public void SeeThroughToggleLeavesLockedThingsAndSurvivesWriting()
        {
            var options = new SeeOptions();
            options.Set(SeeKind.Trees, SeeMode.Hidden);
            options.Lock(SeeKind.Trees, true);
            options.ToggleAll();
            Assert.AreEqual(SeeMode.SeeThrough, options[SeeKind.Houses]);
            Assert.AreEqual(SeeMode.Hidden, options[SeeKind.Trees]);
            var read = new SeeOptions();
            read.Read(options.Write());
            Assert.AreEqual(options.Write(), read.Write());
            options.ToggleAll();
            Assert.AreEqual(SeeMode.Solid, options[SeeKind.Houses]);
            options.Set(SeeKind.Sums, SeeMode.Hidden);
            Assert.AreEqual(SeeMode.SeeThrough, options[SeeKind.Sums]);
        }

        [Test]
        public void AKeyTakenInOneToolbarIsLostThereOnly()
        {
            var keys = new KeyBindings();
            var rail = new KeyBindings.Entry("rail", "Signal", "S");
            var bridge = new KeyBindings.Entry("rail", "Bridge", "B");
            var road = new KeyBindings.Entry("road", "Bridge", "B");
            var all = new[] { rail, bridge, road };
            var lost = keys.Assign(all, rail, "B");
            Assert.AreEqual(1, lost.Count);
            Assert.AreEqual("B", keys.KeyOf(rail));
            Assert.AreEqual("", keys.KeyOf(bridge));
            Assert.AreEqual("B", keys.KeyOf(road));

            var read = new KeyBindings();
            read.Read(keys.Write());
            Assert.AreEqual("", read.KeyOf(bridge));
            Assert.AreEqual("B", read.KeyOf(rail));
            keys.Assign(all, rail, "S");
            Assert.IsFalse(keys.IsChanged(rail));
        }

        [Test]
        public void LengthsAreCountedAsOpenTtdCountsThem()
        {
            var at = new TileCoord(3, 3);
            Assert.AreEqual(5, Measure.Length(at, at.Offset(4, 0)));
            Assert.AreEqual(3, Measure.Length(at, at.Offset(2, 2)));
            Assert.AreEqual((5, 2), Measure.Area(at, at.Offset(-4, 1)));
            Assert.IsNull(Measure.Text(at, at, false, 0, w => w));
            Assert.AreEqual("Area: 2 x 2\nHeight difference: 50 m", Measure.Text(at, at.Offset(1, 1), true, -1, w => w));
        }

        [Test]
        public void ManagerFacesKeepTheirPartsAndAreSaved()
        {
            int face = ManagerFace.With(0, 3, 2);
            face = ManagerFace.With(face, 8, 5);
            Assert.AreEqual(2, ManagerFace.Get(face, 3));
            Assert.AreEqual(5, ManagerFace.Get(face, 8));
            Assert.AreEqual(0, ManagerFace.Get(face, 0));
            var game = Flat();
            Do(game, new SetManagerFaceCommand(face));
            Assert.IsFalse(game.Execute(new SetManagerFaceCommand(ManagerFace.Count)).Ok);
            Assert.AreEqual(face, SaveGame.Read(SaveGame.Write(game)).Companies[0].Face);
        }

        [Test]
        public void AGroupsColoursComeBeforeTheCompanys()
        {
            var game = Flat();
            Do(game, new SetSecondColourCommand(CompanyColour.White));
            Do(game, new CreateGroupCommand(VehicleKind.Bus, "Outer"));
            Do(game, new CreateGroupCommand(VehicleKind.Bus, "Inner", game.Groups[0].Id));
            Do(game, new SetGroupColourCommand(game.Groups[0].Id, false, CompanyColour.Pink));
            var loaded = SaveGame.Read(SaveGame.Write(game));
            Assert.AreEqual(CompanyColour.Pink, loaded.Groups[0].Colour);
            Assert.IsNull(loaded.Groups[1].Colour);
            Assert.AreEqual(CompanyColour.White, loaded.Companies[0].SecondColour);
        }

        [Test]
        public void HoldingsCountWhatIsOwned()
        {
            var game = Flat();
            var at = Open(game, 5, 1);
            var before = game.HoldingsOf(game.Companies[0]).Road;
            for (int i = 0; i < 3; i++) Do(game, new BuildRoadCommand(at.Offset(i, 0)));
            Assert.AreEqual(before + 6, game.HoldingsOf(game.Companies[0]).Road);
        }
    }
}
