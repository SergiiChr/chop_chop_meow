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
    }

    private static void CheckTheFerryStopsShortOfTheShoreAndWorkersWadeInOneByOne(GameData data) {
        var (world, post) = PostByTheSea(data);
        var crew = HireCrew(world, post, 3);
        var ferry = TheFerry(world);
        Require(ferry.Id == Ferries.Shore, "with no Pier the ferry should land off the open shore");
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
        var (world, post) = PostByTheSea(data);
        HireCrew(world, post, 2);
        var ferry = TheFerry(world);
        Work(world, 60, () => ferry.Leg == FerryLeg.Inbound && ferry.Out < 10);
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        var crew = loaded.Workers.ToList();
        Require(crew.Count == 2 && crew.All(w => w.Passage == Passage.Aboard) && loaded.Ferries.Fleet[0].Leg == FerryLeg.Inbound,
            "a save made with the crew on the ferry should load with them still aboard");
        // The loaded world's own trip has to finish, so the one it was saved from is left where it was.
        ComeAshore(loaded, crew);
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

    /// <summary>
    /// A worker going to Town and back by a Pier's ferry, over and over: the walk to it, the ride and the way off it
    /// allocate nothing. Only their return does, which says so and refreshes the price sheet, once a round trip.
    /// </summary>
    public static void CheckAWorkerRidingTheFerryToTownAndBackAllocatesNothing(GameData data) {
        var (world, post) = PostByTheSea(data);
        PlaceFinishedPier(world);
        var runner = AddWorker(world, post.Pos + Vector2.One);
        int trips = 0;
        void Tick() {
            if (runner.Passage == Passage.None && runner.Errand == PriceErrand.None) { runner.Errand = PriceErrand.Going; trips++; }
            world.Tick(1 / 60f);
            Fed(world);
        }
        // The warm-up makes one whole trip, so the lane and every stretch of the way are met before the measured runs.
        while (trips < 2) Tick();
        // A return allocates about 1.5 kB for its message and the price sheet, once in some 2,500 ticks.
        AllocationChecks.Check("tick: a worker to Town and back by ferry", Tick, maxBytesPerRun: 1, warmup: 0, runs: 6000);
        Require(trips >= 3, "the measured ticks should cover whole trips to Town and back");
    }
}
