using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityTTD.Core;

namespace UnityTTD.Tests
{
    /// <summary>Shared orders, conditional orders and timetables.</summary>
    public class TimetableTests
    {
        private static Simulation Rich()
        {
            var settings = new GameSettings { startMoney = 50000000, vehicleBreakdowns = 0 };
            return new Simulation(settings, CargoTests.TestContent());
        }

        private static void Run(Simulation simulation, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Simulation.StepSeconds); i++) simulation.Step();
        }

        [Test]
        public void SharedOrdersChangeTogetherUntilOneStopsSharing()
        {
            var simulation = Rich();
            var first = simulation.Buses[0];
            Assert.IsTrue(simulation.CloneVehicle(first, share: true).Ok);
            var second = simulation.Buses[1];
            Assert.AreEqual(2, simulation.Sharing(first).Count());

            Assert.IsTrue(simulation.AddOrder(second, first.Orders.All[0].Tile).Ok);
            Assert.AreEqual(3, first.Orders.All.Count);
            first.Orders.SkipTo(2);
            second.Orders.SkipTo(1);
            Assert.IsTrue(simulation.RemoveOrder(first, 0).Ok);
            Assert.AreEqual(2, second.Orders.All.Count);
            Assert.AreEqual(1, first.Orders.Index, "it was on the third order, now the second");
            Assert.AreEqual(0, second.Orders.Index, "it was on the second order, now the first");

            var loaded = SaveGame.Read(SaveGame.Write(simulation));
            Assert.AreEqual(2, loaded.Sharing(loaded.Buses[0]).Count());
            Assert.AreEqual(1, loaded.Buses[0].Orders.Index);
            Assert.AreEqual(0, loaded.Buses[1].Orders.Index);

            Assert.IsTrue(simulation.StopSharing(second).Ok);
            Assert.IsTrue(simulation.RemoveOrder(first, 0).Ok);
            Assert.AreEqual(1, first.Orders.All.Count);
            Assert.AreEqual(2, second.Orders.All.Count);
        }

        [Test]
        public void ACopyOfOrdersIsItsOwn()
        {
            var simulation = Rich();
            var first = simulation.Buses[0];
            Assert.IsTrue(simulation.CloneVehicle(first).Ok);
            var second = simulation.Buses[1];
            Assert.AreEqual(1, simulation.Sharing(first).Count());
            Assert.IsTrue(simulation.SetOrderLoad(second, 0, LoadChoice.Full).Ok);
            Assert.AreEqual(LoadChoice.IfPossible, first.Orders.All[0].Load);

            Assert.IsTrue(simulation.ShareOrders(second, first).Ok);
            Assert.AreEqual(2, simulation.Sharing(first).Count());
            Assert.IsTrue(simulation.CreateGroup(VehicleKind.Bus).Ok);
            Assert.IsFalse(simulation.ShareOrders(second, second).Ok);
        }

        [Test]
        public void AConditionalOrderJumpsWhenItHolds()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            var second = bus.Orders.All[1].Tile;
            Assert.IsTrue(simulation.AddOrder(bus, bus.Orders.All[0].Tile).Ok);
            Assert.IsTrue(simulation.AddConditionalOrder(bus).Ok);
            // Orders are now: west, east, west, jump.
            Assert.IsTrue(simulation.SetOrderCondition(bus, 3, ConditionVariable.Always, Comparator.Equal, 0, 1).Ok);
            Assert.IsFalse(simulation.SetOrderCondition(bus, 3, ConditionVariable.Always, Comparator.Equal, 0, 3).Ok, "not to itself");
            Assert.IsTrue(simulation.SkipToOrder(bus, 3).Ok);
            Run(simulation, 0.2f);
            Assert.AreEqual(second, bus.Orders.Current.Tile);

            // Not full, so it carries on to the next order.
            Assert.IsTrue(simulation.SetOrderCondition(bus, 3, ConditionVariable.LoadPercentage, Comparator.More, 100, 1).Ok);
            bus.Orders.SkipTo(3);
            bus.Orders.Resolve(o => false);
            Assert.AreEqual(0, bus.Orders.Index);

            // Removing an order keeps the jump pointing at the same place.
            Assert.IsTrue(simulation.RemoveOrder(bus, 0).Ok);
            Assert.AreEqual(0, bus.Orders.All[2].JumpTo);
            Assert.AreEqual(second, bus.Orders.All[0].Tile);
        }

        [Test]
        public void ConditionsThatJumpToEachOtherDoNotHang()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            Assert.IsTrue(simulation.AddConditionalOrder(bus).Ok);
            Assert.IsTrue(simulation.AddConditionalOrder(bus).Ok);
            Assert.IsTrue(simulation.SetOrderCondition(bus, 2, ConditionVariable.Always, Comparator.Equal, 0, 3).Ok);
            Assert.IsTrue(simulation.SetOrderCondition(bus, 3, ConditionVariable.Always, Comparator.Equal, 0, 2).Ok);
            Assert.IsTrue(simulation.SkipToOrder(bus, 2).Ok);
            Run(simulation, 30f);
        }

        [Test]
        public void ATimetableHoldsAVehicleAtAStopAndCountsLateness()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            var day = simulation.Settings.daySeconds;
            Run(simulation, 0.2f);
            Assert.IsTrue(simulation.SetTimetable(bus, 0, 0, 1).Ok);
            Assert.IsTrue(simulation.SetTimetable(bus, 1, 40, 1).Ok);

            // Run until it is waiting at the second stop, then check that it stays about 40 days.
            float arrived = -1f, time = 0f;
            while (time < 600f)
            {
                simulation.Step();
                time += Simulation.StepSeconds;
                if (arrived < 0f && bus.Orders.Index == 1 && bus.AtStop) arrived = time;
                if (arrived >= 0f && bus.Orders.Index != 1) break;
            }
            Assert.GreaterOrEqual(arrived, 0f);
            // It got there later than the one day allowed, so it waits that much less.
            Assert.Less(time - arrived, 40 * day + 0.5f);
            Assert.Greater(time - arrived, 1f * day);
            Assert.AreEqual(0f, bus.Orders.LateSeconds, 40 * day);
        }

        [Test]
        public void AutofillTimesARound()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            Assert.IsTrue(simulation.AutofillTimetable(bus, true).Ok);
            Run(simulation, 300f);
            Assert.IsFalse(bus.Orders.Autofilling);
            Assert.IsTrue(bus.Orders.All.All(o => o.TravelDays > 0 && o.WaitDays > 0));
        }

        [Test]
        public void ExpectedTimesAreAlsoGivenInDaysFromNow()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            Assert.IsTrue(simulation.AutofillTimetable(bus, true).Ok);
            Run(simulation, 300f);
            var next = simulation.TimetableDates(bus, true)[bus.Orders.Index];
            double? days = next.ArrivesIn ?? next.LeavesIn;
            var date = next.Arrives ?? next.Leaves;
            Assert.IsNotNull(days);
            Assert.AreEqual(days.Value, (date.Value - simulation.Calendar.Date).TotalDays, 1.0);
            simulation.Settings.timeInMinutes = true;
            simulation.Settings.daySeconds = 2f;
            Assert.AreEqual("in 1 min", simulation.FromNow(30));
            Assert.AreEqual("8 s ago", simulation.FromNow(-4));
        }

        [Test]
        public void ATrainWaitsForItsTimetableAndFollowsConditions()
        {
            var simulation = Rich();
            var line = TrainTests.Line(simulation, 14);
            var train = TrainTests.Start(simulation, line[0].Offset(-1, 0), line[13], line[0]);
            Assert.IsTrue(simulation.AutofillTimetable(train, true).Ok);
            Run(simulation, 200f);
            Assert.IsFalse(train.Orders.Autofilling);
            Assert.IsTrue(train.Orders.All.All(o => o.TravelDays > 0 && o.WaitDays > 0));

            Assert.IsTrue(simulation.AddConditionalOrder(train).Ok);
            Assert.IsTrue(simulation.SetOrderCondition(train, 2, ConditionVariable.Reliability, Comparator.MoreOrEqual, 0, 0).Ok);
            Run(simulation, 200f);
            Assert.AreNotEqual(2, train.Orders.Index);
            Assert.AreNotEqual(TrainState.Crashed, train.State);
        }

        [Test]
        public void TheCommandsWorkByVehicleIdAndOnlyForTheOwner()
        {
            var simulation = Rich();
            var bus = simulation.Buses[0];
            Assert.IsTrue(simulation.Execute(new CloneVehicleCommand(bus, true)).Ok);
            var second = simulation.Buses[1];
            Assert.IsTrue(simulation.Execute(new StopSharingCommand(second)).Ok);
            Assert.IsTrue(simulation.Execute(new ShareOrdersCommand(second, bus)).Ok);
            Assert.IsTrue(simulation.Execute(new CopyOrdersCommand(second, bus)).Ok);
            Assert.IsTrue(simulation.Execute(new AddConditionalOrderCommand(bus)).Ok);
            Assert.IsTrue(simulation.Execute(new SetOrderConditionCommand(bus, 2, ConditionVariable.AgeYears, Comparator.More, 5, 0)).Ok);
            Assert.IsTrue(simulation.Execute(new SetTimetableCommand(bus, 0, 3, 4)).Ok);
            Assert.AreEqual(3, bus.Orders.All[0].WaitDays);
            Assert.IsTrue(simulation.Execute(new AutofillTimetableCommand(bus, true)).Ok);
            Assert.IsTrue(simulation.Execute(new ResetLatenessCommand(bus)).Ok);
            Assert.IsFalse(simulation.Execute(new ResetLatenessCommand { Vehicle = 999 }).Ok);
        }
    }
}
