using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static FerrySteps;
using static SetupSteps;
using static WorldSteps;

/// <summary>
/// Checks of the ferry to Town: it stops short of the open shore or lands at a Pier's end, workers and carts ride it
/// there and back, and each Pier has a ferry of its own.
/// </summary>
public static class FerryChecks {
    public static void Run(GameData data) {
        Test(CheckTheFerryStopsShortOfTheShoreAndWorkersWadeInOneByOne, data);
        Test(CheckAPierLandsTheFerryAtItsEndAndTheCrewFilesOffTwoAbreast, data);
        Test(CheckATradeCartRidesTheFerryToTownAndHomeWithTheCoins, data);
        Test(CheckATradeTakesLongerFromAPostFurtherFromTheSea, data);
        Test(CheckEachPierHasItsOwnFerryAndCartsTakeTheNearer, data);
        Test(CheckAWorkerCutOffFromTheFerryStaysTheNight, data);
        Test(CheckASaveWithTheCrewOnTheFerryLoadsAndLandsThem, data);
        Test(CheckABoatCannotBeLeftWhereTheFerryLandsAndTheFerryWaitsForOneInItsWay, data);
        Test(CheckABoatCannotRowIntoAFerryAtItsLanding, data);
        Test(CheckAThirdCartWaitsForTheFerrysNextTrip, data);
        Test(CheckADismissedWorkerInTownLeavesTheirLoadByTheTradingPost, data);
        Test(CheckAPierCannotComeDownWhileItsFerryIsOnATrip, data);
        Test(CheckACartWhosePierIsLostComesHomeByAnotherFerry, data);
    }

    private static void CheckTheFerryStopsShortOfTheShoreAndWorkersWadeInOneByOne(GameData data) {
        var (world, post) = PostByTheSea(data);
        var crew = HireCrew(world, post, 3);
        var ferry = TheFerry(world);
        Require(ferry.Id == Ferries.Shore, "with no Pier the ferry should land off the open shore");
        RequireLaneInsideCalmWater(world, ferry);
        UntilLanded(world, ferry);
        Require(crew.All(w => w.Passage == Passage.Aboard), $"the crew should still be aboard as the ferry stops, not {string.Join(", ", crew.Select(w => $"{w.Passage} on {w.Ferry}: {w.Status}"))}");
        var (at, bow) = world.Ferries.PoseOf(ferry);
        var tip = at + bow * FerryPlan.Reach;
        float short_ = 0;
        while (short_ < 12 && !world.CanStand(tip + bow * short_)) short_ += .1f;
        Require(short_ is > 3 and < 5, $"the ferry's ramp should stop a few metres short of ground to walk on, not {short_:0.0} m");
        var gaps = ComeAshore(world, crew);
        Require(gaps.Count == 2 && gaps.All(gap => gap > 1.2f), $"workers should go into the water one by one, not {string.Join(", ", gaps.Select(g => g.ToString("0.00")))} s apart");
        Require(crew.All(w => world.CanStand(w.Pos) && world.Sees(w)), "the crew should come ashore onto ground they can walk");
        Work(world, 30, () => ferry.Leg == FerryLeg.Away);
        Require(ferry.Leg == FerryLeg.Away, "the ferry should sail off out of view once everyone is ashore");
    }

    private static void CheckAPierLandsTheFerryAtItsEndAndTheCrewFilesOffTwoAbreast(GameData data) {
        float Ashore(bool withPier, out float widestGap) {
            var (world, post) = PostByTheSea(data);
            var pier = withPier ? PlaceFinishedPier(world) : null;
            var crew = HireCrew(world, post, 4);
            var ferry = TheFerry(world);
            RequireLaneInsideCalmWater(world, ferry);
            float hired = world.Time;
            UntilLanded(world, ferry);
            if (pier != null) {
                var (at, bow) = world.Ferries.PoseOf(ferry);
                Require(ferry.Id == pier.Id, "a finished Pier should have the ferry land at it");
                Require(PierSite.Height(pier, at + bow * (FerryPlan.Reach - .1f)) != null, "the ferry's ramp should rest on the end of the Pier's finger");
            }
            var gaps = ComeAshore(world, crew);
            widestGap = gaps.Max();
            // Four workers at a Pier are two pairs: the second of each pair starts with the first.
            if (pier != null) Require(gaps.Count(gap => gap < .1f) == 2, $"a crew should cross a Pier's ramp two abreast, not {string.Join(", ", gaps.Select(g => g.ToString("0.00")))} s apart");
            return world.Time - hired;
        }
        float shore = Ashore(false, out float oneByOne), pier = Ashore(true, out float filing);
        Require(filing < .6f && filing < oneByOne, $"a crew should file off at a Pier closer together than into the water, not {filing:0.00} s against {oneByOne:0.00} s");
        Require(pier < shore - 3, $"a crew should be ashore sooner at a Pier, not after {pier:0.0} s against {shore:0.0} s");
    }

    private static void CheckATradeCartRidesTheFerryToTownAndHomeWithTheCoins(GameData data) {
        var (world, post) = PostByTheSea(data);
        var order = SellBerries(world, post);
        Work(world, 90, () => order.Passage == Passage.Aboard);
        Require(order.Passage == Passage.Aboard && !order.Back, "the cart should ride the ferry out before it has been to Town");
        Require(post.Wages![Inventory.Coins] == 0, "no coins should come before the cart is home");
        Work(world, 60, () => order.Back);
        Require(order.Back && world.Orders.Count == 1, "the cart should turn round in Town and still be on its way");
        UntilCartsReturn(world);
        Require(post.Wages[Inventory.Coins] > 0, "the cart should bring the sale's coins home");
    }

    private static void CheckATradeTakesLongerFromAPostFurtherFromTheSea(GameData data) {
        float Trade(float inland) {
            var (world, post) = PostByTheSea(data, inland);
            SellBerries(world, post);
            float sent = world.Time;
            UntilCartsReturn(world);
            return world.Time - sent;
        }
        float near = Trade(0), far = Trade(33);
        // A cart rolls 2.2 metres a second, so 33 metres more is 15 seconds more on the way home.
        // On the way out the ferry is still sailing in while the cart rolls, so less of the longer walk shows.
        Require(far - near is > 14 and < 31, $"a post 33 m further from the sea should trade 15 to 30 s slower, not {far - near:0.0} s ({near:0.0} against {far:0.0})");
    }

    private static void CheckEachPierHasItsOwnFerryAndCartsTakeTheNearer(GameData data) {
        var (world, west) = PostByTheSea(data, across: -30);
        var east = world.Add(ThingKind.Signpost, west.Pos + Terrain.Sideways * 60);
        var westPier = PlaceFinishedPier(world, -30);
        var eastPier = PlaceFinishedPier(world, 30);
        var westCart = SellBerries(world, west);
        var eastCart = SellBerries(world, east);
        world.Tick(.05f);
        Require(world.Ferries.Fleet.Count == 2, $"two Piers should have a ferry each, not {world.Ferries.Fleet.Count}");
        Require(westCart.Ferry == westPier.Id && eastCart.Ferry == eastPier.Id, "each cart should make for the Pier nearer its post");
        bool together = false;
        Work(world, 90, () => together |= world.Ferries.Fleet.All(ferry => ferry.Leg == FerryLeg.Landed));
        Require(together, "both ferries should lie at their Piers at the same time");
        UntilCartsReturn(world);
    }

    private static void CheckAWorkerCutOffFromTheFerryStaysTheNight(GameData data) {
        var (world, post) = PostByTheSea(data);
        var free = AddWorker(world, post.Pos + Vector2.One);
        // The sand island has no way to the mainland on foot.
        var marooned = AddWorker(world, SandIsland.Centre);
        RunUntilDusk(world);
        Work(world, 200, () => free.Passage == Passage.Town);
        Require(free.Passage == Passage.Town, "a worker with a way to the ferry should take it to Town");
        Require(marooned.Passage != Passage.Town && marooned.Status == World.CutOff && world.Ferries.Fleet[0].Leg == FerryLeg.Away,
            $"the ferry should leave without a worker who cannot reach it, who stays put: {marooned.Passage} {marooned.Status}");
        Require(SandIsland.Dry(marooned.Pos), "a cut-off worker should stay on the island they cannot leave");
        RunUntilDawn(world);
        SafeTick(world, 1);
        Require(marooned.Passage == Passage.None, "at dawn a cut-off worker should go back to their day");
    }

    private static void CheckASaveWithTheCrewOnTheFerryLoadsAndLandsThem(GameData data) {
        foreach (bool atPier in new[] { false, true }) {
            var (world, post) = PostByTheSea(data);
            if (atPier) PlaceFinishedPier(world);
            HireCrew(world, post, 2);
            var ferry = TheFerry(world);
            Work(world, 60, () => ferry.Leg == FerryLeg.Inbound && ferry.Out < 10);
            var loaded = EmptyWorld(data);
            loaded.Deserialize(world.Serialize());
            var crew = loaded.Workers.ToList();
            Require(crew.Count == 2 && crew.All(w => w.Passage == Passage.Aboard) && loaded.Ferries.Fleet[0].Leg == FerryLeg.Inbound,
                $"a save made with the crew on the ferry {(atPier ? "to a Pier" : "to the open shore")} should load with them still aboard");
            // The loaded world's own trip has to finish, so the one it was saved from is left where it was.
            ComeAshore(loaded, crew);
        }
    }

    private static void CheckABoatCannotBeLeftWhereTheFerryLandsAndTheFerryWaitsForOneInItsWay(GameData data) {
        var world = FundedWorld(data);
        // A boat lying a metre off the end of the finger is in reach of the deck, and right where the ferry's ramp comes down.
        var (pier, boat, rower, _) = BoatSteps.BoardBothAt(world, new Vector2(PierSite.Finger.GetCenter().X, PierSite.Finger.End.Y + 1.4f), 0);
        var said = ToldTo(world, rower);
        Require(world.As(rower, () => !world.Boats.Leave()) && said.Contains(Boats.FerryLandsHere),
            $"nobody should leave a boat where the ferry lands: {string.Join(" / ", said)}");
        // A worker waiting in Town brings the ferry in.
        var worker = AddWorker(world, PierSite.Approach(pier));
        worker.Passage = Passage.Town;
        world.Tick(.05f);
        var ferry = world.Ferries.Find(pier.Id);
        Require(ferry is { Leg: FerryLeg.Inbound }, "the Pier's ferry should sail in with the worker");
        Work(world, 60);
        Require(ferry!.Leg == FerryLeg.Inbound && ferry.Out > 1, $"the ferry should wait short of a boat in its way, not be {ferry.Leg} {ferry.Out:0.0} m out");
        boat.Pos = pier.ToWorld(new Vector2(12, 30));
        UntilLanded(world, ferry);
    }

    private static void CheckABoatCannotRowIntoAFerryAtItsLanding(GameData data) {
        var world = FundedWorld(data);
        var (pier, boat, _, _) = BoatSteps.BoardBothAt(world, new Vector2(8, 17), 0);
        // A runner with a long walk to the Pier keeps its ferry waiting at the landing.
        var runner = AddWorker(world, PierSite.Approach(pier) - Terrain.Seaward * 45);
        runner.Errand = PriceErrand.Going;
        var ferry = world.Ferries.Find(pier.Id);
        Work(world, 30, () => ferry is { Leg: FerryLeg.Landed });
        Require(ferry is { Leg: FerryLeg.Landed }, "the Pier's ferry should come in and wait for the runner");
        // The boat lies off the ferry's side with its bow toward it: rowing ahead should stop at the ferry's hull.
        var (at, bow) = world.Ferries.PoseOf(ferry!);
        boat.Pos = at + bow.Orthogonal() * 4;
        boat.Boat!.Heading = (-bow.Orthogonal()).Angle();
        world.Boats.Row(1, 0);
        for (int i = 0; i < 150; i++) world.Tick(1 / 30f, true);
        Require(ferry!.Leg == FerryLeg.Landed, "the ferry should still lie at the landing while the boat rows at it");
        Require(!FerryPlan.Covers(FerryPlan.ToPlan(at, bow, boat.Pos), 0), $"a boat should not row into a ferry at its landing: it lies {FerryPlan.ToPlan(at, bow, boat.Pos)} on the ferry's plan");
        Require(boat.Pos.DistanceTo(at + bow.Orthogonal() * 4) > .5f, "the boat should have rowed up to the ferry's side");
    }

    private static void CheckAThirdCartWaitsForTheFerrysNextTrip(GameData data) {
        var (world, post) = PostByTheSea(data);
        var carts = new[] { SellBerries(world, post), SellBerries(world, post), SellBerries(world, post) };
        var ferry = TheFerry(world);
        Work(world, 120, () => ferry.Leg == FerryLeg.Outbound);
        Require(ferry.Leg == FerryLeg.Outbound, "the ferry should cast off with the carts it has room for");
        Require(carts.Count(cart => cart.Passage == Passage.Aboard) == 2 && carts.Count(cart => cart.Passage == Passage.ToLanding) == 1,
            $"a ferry should take two carts and leave the third at the landing, not {string.Join(", ", carts.Select(cart => cart.Passage))}");
        UntilCartsReturn(world);
    }

    private static void CheckADismissedWorkerInTownLeavesTheirLoadByTheTradingPost(GameData data) {
        var (world, post) = PostByTheSea(data);
        var worker = AddWorker(world, post.Pos + Vector2.One);
        worker.Bag.Add("wood", 3);
        RunUntilDusk(world);
        Work(world, 200, () => worker.Passage == Passage.Town);
        Require(worker.Passage == Passage.Town, "the worker should reach Town with their load");
        world.Player = post.Pos + new Vector2(-1, 1);
        world.Fire(worker);
        var box = world.Things.SingleOrDefault(t => t.Kind == ThingKind.Grave);
        Require(box != null && box.Inventory["wood"] == 3 && box.Pos.DistanceTo(post.Pos) < 3,
            $"a worker dismissed while in Town should leave their load by the trading post, not at {box?.Pos}");
    }

    private static void CheckAPierCannotComeDownWhileItsFerryIsOnATrip(GameData data) {
        var (world, post) = PostByTheSea(data);
        var pier = PlaceFinishedPier(world);
        world.Player = PierSite.Approach(pier);
        var said = Told(world);
        SellBerries(world, post);
        // The cart picks its ferry as it sets out, on the next tick.
        SafeTick(world, .25f);
        world.Player = PierSite.Approach(pier);
        Require(!world.Construction.Dismantle(pier) && world.Find(pier.Id) == pier && said.Contains("Wait for the ferry to finish its trip."),
            $"a Pier should not come down while a cart is on its way to its ferry: {string.Join(" / ", said)}");
        UntilCartsReturn(world);
        Work(world, 30, () => world.Ferries.Find(pier.Id) is { Leg: FerryLeg.Away });
        world.Player = PierSite.Approach(pier);
        Require(world.Construction.Dismantle(pier), $"a Pier should come down once its ferry is away with nobody on a trip: {string.Join(" / ", said)}");
    }

    private static void CheckACartWhosePierIsLostComesHomeByAnotherFerry(GameData data) {
        var (world, post) = PostByTheSea(data);
        var pier = PlaceFinishedPier(world);
        var order = SellBerries(world, post);
        Work(world, 90, () => order.Passage == Passage.Aboard);
        Require(order.Passage == Passage.Aboard && order.Ferry == pier.Id, "the cart should be aboard the Pier's ferry");
        // A blast would take the Pier like this: it goes while its ferry lies at it with the cart aboard.
        RemoveThings(world, t => t == pier);
        SafeTick(world, .5f);
        Require(world.Ferries.Find(pier.Id) == null && world.Ferries.Find(Ferries.Shore) != null, "the lost Pier's ferry should go, and the open shore's take its place");
        Require(order.Passage is Passage.Town or Passage.Aboard && order.Ferry != pier.Id, $"the cart should be in Town or on another ferry, not {order.Passage} on {order.Ferry}");
        UntilCartsReturn(world);
        Require(post.Wages![Inventory.Coins] > 0, "the cart should still bring the sale's coins home");
    }

    /// <summary>
    /// A worker going to Town and back over and over, by a Pier's ferry and by the open shore's: after a first trip that
    /// meets every stretch of the way, no tick of the walk, the ride, the hop or the wade allocates.
    /// Only the tick the runner steps ashore may, which says so and refreshes the price sheet.
    /// </summary>
    public static void CheckAWorkerRidingTheFerryToTownAndBackAllocatesNothing(GameData data) {
        foreach (bool atPier in new[] { true, false }) {
            var (world, post) = PostByTheSea(data);
            if (atPier) PlaceFinishedPier(world);
            var runner = AddWorker(world, post.Pos + Vector2.One);
            int trips = 0;
            long wasted = 0;
            for (int tick = 0; trips < 4 && tick < 40000; tick++) {
                if (runner.Passage == Passage.None && runner.Errand == PriceErrand.None) { runner.Errand = PriceErrand.Going; trips++; }
                bool returning = runner.Errand == PriceErrand.Returning;
                long before = GC.GetAllocatedBytesForCurrentThread();
                world.Tick(1 / 60f);
                long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                if (trips >= 2 && !(returning && runner.Errand == PriceErrand.None)) wasted += bytes;
                Fed(world);
            }
            string landing = atPier ? "a Pier" : "the open shore";
            GD.Print($"tick: a worker to Town and back by {landing}: {wasted} B over three trips");
            Require(trips == 4, $"the runner should make four trips to Town by {landing} within the measured ticks, not {trips}");
            Require(wasted == 0, $"Allocation budget exceeded: a worker's trips to Town by {landing} allocated {wasted} B outside the tick they come back");
        }
    }
}
