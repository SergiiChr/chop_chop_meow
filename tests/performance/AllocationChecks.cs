using System;
using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>
/// Holds code that runs every tick to its allocation budget: every byte it allocates is garbage the runtime collects later,
/// in a pause that stalls a frame. Counts the calling thread's bytes, so it holds the same on any machine.
/// </summary>
public static class AllocationChecks {
    public static void Run(GameData data) {
        Test(CheckWalkingAFreshValleyAllocatesNothing, data);
        Test(FoodEffectChecks.ActiveFoodEffectsAllocateNothing, data);
        Test(CheckHoldingAStackFromAChestAllocatesNothing, data);
        Test(CheckWalkingAGravelPathAllocatesNothing, data);
        Test(CheckWalkingACavePassageAllocatesNothing, data);
        Test(CheckABurningFuseAllocatesNothing, data);
        Test(CheckADenWolfChasingAPlayerAllocatesNothing, data);
        Test(PlumbingAllocationChecks.CheckPumpingIntoTwoBarrelsStaysWithinAllocationBudget, data);
        Test(PlumbingAllocationChecks.CheckSteamPumpingStaysWithinAllocationBudget, data);
        Test(CheckAWorkingSettlementStaysWithinItsBudget, data);
        Test(GlassJarChecks.CheckAWorkingGlassCrewAllocatesNothing, data);
        Test(CheckAChestHaulerWithNothingToCarryAllocatesNothing, data);
        Test(CheckIdleWorkersSittingAtACampfireAllocateNothing, data);
        Test(CheckAWorkerHoldingALoadNothingTakesAllocatesNothing, data);
        Test(CheckSettlementUpdatesStayWithinTheirBudget, data);
        Test(CheckPackingForThePostStaysWithinItsBudget, data);
        Test(CheckCookingWithWaterBottlesAllocatesNothing, data);
        Test(CheckMinersAtTheFaceAllocateNothing, data);
        Test(CheckATunnelWorkerAtTheAdvancingFaceAllocatesNothing, data);
        Test(CheckATunnelClearingCrewAllocatesNothing, data);
        Test(CheckPatrollingWolvesAllocateNothing, data);
        Test(CheckHuntingWolvesAtNightAllocateNothing, data);
        Test(CheckWolvesFollowingATorchAllocateNothing, data);
        Test(CheckWolvesCirclingACampfireAllocateNothing, data);
        Test(CheckSleepWhileTimeRunsFasterAllocatesNothing, data);
        Test(CheckWolvesAtACabinsDoorAllocateNothing, data);
        Test(CheckAFirebugDartingFromThePlayerAllocatesNothing, data);
        Test(FerryChecks.CheckAWorkerRidingTheFerryToTownAndBackAllocatesNothing, data);
    }

    private static void CheckWalkingAFreshValleyAllocatesNothing(GameData data) {
        var valley = new World(data);
        float angle = 0;
        // A small circle the warm-up walks once, so the measured laps cross ground already seen: seeing something for the first time is a rare event that may allocate.
        Check("tick: fresh valley, player walking", () => {
            angle += .11f;
            valley.MovePlayer(new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * .07f);
            valley.Tick(1 / 60f);
            Fed(valley);
        });
    }

    private static void CheckWalkingACavePassageAllocatesNothing(GameData data) {
        // Back and forth along the way in from X1: each step slides along the drawn rock, which the warm-up cuts first.
        var cave = new World(data);
        var way = ValleyCaves.Map.Tunnels[0];
        SetupSteps.PutInCave(cave, way.At(4));
        var (near, far) = (ValleyCaves.Ground(way.At(3)), ValleyCaves.Ground(way.At(12)));
        bool out_ = true;
        Check("tick: walking a cave passage", () => {
            var goal = out_ ? far : near;
            if (cave.Player.DistanceTo(goal) < .3f) out_ = !out_;
            cave.MovePlayer((goal - cave.Player).Normalized() * .07f);
            cave.Tick(1 / 60f);
            Fed(cave);
        }, warmup: 1200);
    }

    private static void CheckADenWolfChasingAPlayerAllocatesNothing(GameData data) {
        // The first second after a den's wolf comes out after the player in its crawl.
        var cave = new World(data);
        CaveSteps.RouseDen(cave, 0);
        Check("tick: den wolf chasing a player in a crawl", () => { cave.Tick(1 / 60f); Fed(cave); }, warmup: 10, runs: 50);
    }

    private static void CheckHoldingAStackFromAChestAllocatesNothing(GameData data) {
        // A stack held from a chest is checked every tick: it must still be there, in reach and in the same box, without allocating.
        var holding = new World(data);
        var chest = TakeEverything(holding, holding.Add(ThingKind.Chest, holding.Player + Vector2.One));
        Give(holding, "wood", 10); holding.Transfer(holding.Backpack, chest.Inventory, "wood", 10);
        holding.Hold(chest.Inventory, 0, 10);
        Require(holding.Held != null, "the allocation fixture should hold the chest's wood");
        Check("tick: fresh valley, stack held from a chest", () => { holding.Tick(1 / 60f); Fed(holding); });
        Require(holding.Held != null, "the held stack should stay held through the ticks");
    }

    private static void CheckWalkingAGravelPathAllocatesNothing(GameData data) {
        // A worker walking to a bench asks on every tick whether the ground underfoot is gravel; the path outlasts the check's eleven seconds.
        var pathStart = new Vector2I(80, 80);
        var (paved, walker) = GravelPathSteps.WorkerSentAlongARow(data, pathStart, 36, 40);
        Check("tick: worker walking a gravel path", () => { paved.Tick(1 / 60f); Fed(paved); });
        Require(walker.Pos.X > pathStart.X + 25 && paved.GravelPaths.Covers(walker.Pos), "the worker should have walked the path through the ticks and still be on it");
    }

    private static void CheckABurningFuseAllocatesNothing(GameData data) {
        var world = EmptyWorld(data);
        var charge = ExplosiveSteps.PutDownCharge(world, Terrain.Spawn + new Vector2(12, 0));
        // The fuse is kept at its full length, so it burns on every tick of the check and never runs out.
        Check("tick: burning fuse", () => { charge.Fuse = Explosives.FuseSeconds; world.Tick(1 / 60f); Fed(world); });
        Require(world.Find(charge.Id) == charge && Explosives.IsLit(charge), "the charge should still be burning its fuse after the ticks");
    }

    private static void CheckAWorkingSettlementStaysWithinItsBudget(GameData data) {
        var settlement = Settlement(data);
        // Warm up worker trips and the status and cost caches.
        // Only events allocate: the crew cuts two fallen trunks into four Logs, about 1.6 KB a Log with its fog memory, and a store can see a new item.
        // Measured 8,192 bytes over 600 ticks here and 8,440 on CI. The budget still fails if every tick allocates even the smallest object, 24 bytes.
        Check("tick: working settlement", () => { settlement.Tick(1 / 60f); Fed(settlement); }, maxBytesPerRun: 18, warmup: 1200);
    }

    private static void CheckAChestHaulerWithNothingToCarryAllocatesNothing(GameData data) {
        // A chest's hauler with nothing to carry looks on every tick for a place asking for what the chest holds, and for storage or a station giving out what its filter names.
        var storing = new World(data);
        var store = TakeEverything(storing, storing.Add(ThingKind.Chest, storing.Player + new Vector2(3, 0)));
        store.Inventory.Add("wood", 10);
        storing.SetFilter(store, "stone", false, true);
        TakeEverything(storing, storing.Add(ThingKind.Chest, storing.Player + new Vector2(-3, 0))).Inventory.Add("wood_parts", 10);
        WorkerSteps.Bench(storing, storing.Player + new Vector2(0, 4), "wood_hammer");
        var storeHauler = WorkerSteps.Staff(storing, store, JobKind.Haul);
        Check("tick: chest hauler with nothing to carry", () => { storing.Tick(1 / 60f); Fed(storing); });
        Require(storeHauler.Bag.Count == 0 && store.Inventory["wood"] == 10, "the chest's hauler should have had nothing to carry through the ticks");
    }

    private static void CheckIdleWorkersSittingAtACampfireAllocateNothing(GameData data) {
        var resting = FundedWorld(data);
        var fire = resting.Add(ThingKind.Campfire, resting.Player + new Vector2(4, 0));
        var idle = new[] { AddWorker(resting, fire.Pos + new Vector2(2, 2)), AddWorker(resting, fire.Pos + new Vector2(-2, 2)) };
        Check("tick: idle workers sitting at a campfire", () => { resting.Tick(1 / 60f); Fed(resting); }, warmup: 1200);
        Require(idle.All(w => w.WorkState is WorkerWorkState.Resting or WorkerWorkState.Perching) && fire.Burn > 0, "the idle workers should sit at the campfire, which burns with no wood");
    }

    private static void CheckAWorkerHoldingALoadNothingTakesAllocatesNothing(GameData data) {
        var stuck = FundedWorld(data);
        var stoneOnly = stuck.Add(ThingKind.Chest, stuck.Player + new Vector2(3, 0));
        stuck.SetFilter(stoneOnly, "stone", true, true);
        var holder = AddWorker(stuck, stuck.Player + new Vector2(0, 3));
        holder.Bag.Add("wood", 6);
        Check("tick: worker holding a load nothing takes", () => { stuck.Tick(1 / 60f); Fed(stuck); }, warmup: 600);
        Require(holder.Bag["wood"] == 6 && holder.Status.Contains("no accepting storage"), "the worker should hold the wood nothing takes through the ticks");
    }

    private static void CheckSettlementUpdatesStayWithinTheirBudget(GameData data) {
        // The host sends an update thirty times a second, against one the guest confirmed a few updates back, as over a long connection, and the guest merges it.
        // Only entries that changed are new arrays, on the host and again in the guest's merge: about seven worker and station entries an update in a working settlement (measured 10.5 KB an update).
        var hosting = Settlement(data);
        // Two hundred path tiles lie off to one side: they ride in an entry of their own, which an update that lays none does not write again.
        GravelPathSteps.LayWhereFree(hosting, new Vector2I(60, 80), 200);
        // A hundred packed crates lie in chests off to the other side, with an entry of their own too.
        PlayerSteps.StoreCrates(hosting, new Vector2(60, 110), 100);
        var host = new WorldUpdates(); var guest = new WorldUpdates();
        var sent = new Queue<(Snapshot Host, Snapshot Guest)>();
        Check("update: working settlement", () => {
            for (int i = 0; i < 6; i++) hosting.Tick(1 / 60f);
            Fed(hosting);
            var now = host.Capture(hosting);
            var known = sent.Count > 3 ? sent.Dequeue() : default;
            var copy = guest.Merge(known.Guest, host.Delta(now, known.Host));
            if (known.Host != null) { host.Release(known.Host); guest.Release(known.Guest); }
            sent.Enqueue((now, copy));
        }, maxBytesPerRun: 12200, warmup: 200, runs: 300);
        foreach (var (hosted, copied) in sent)
            Require(hosted.Count == copied.Count && hosted.All(pair => copied.TryGetValue(pair.Key, out var entry) && entry.AsSpan().SequenceEqual(pair.Value)), "the guest's merged entries should match the host's");
    }

    private static void CheckPackingForThePostStaysWithinItsBudget(GameData data) {
        var packing = PackingLine(data, out var stock);
        // A crate fills about every twenty seconds and goes to the post, whose cart leaves once six are there; a hundred seconds see several crates and a cart.
        // The warm-up lasts until a cart has been out and back: the first crate carried out costs a one-off 98 KB in about one process in a hundred, which must not land in the measured runs.
        // Opening a crate names it and gives it contents, and a cart leaving or coming back builds its order: those rare events are what this budget allows (measured 1.1 bytes a tick).
        // The measured runs cross dusk, so the dens stay shut: wolves coming out are not packing.
        Check("tick: packing for the post", () => { ShutDens(packing); packing.Tick(1 / 60f); Fed(packing); stock.Inventory.Add("berries", 64 - stock.Inventory["berries"]); stock.Inventory.Add("crate", 64 - stock.Inventory["crate"]); }, maxBytesPerRun: 2, warmup: 12000, runs: 6000);
    }

    private static void CheckCookingWithWaterBottlesAllocatesNothing(GameData data) {
        var kitchen = WaterKitchen(data, out var pantry);
        var table = kitchen.Things.First(t => t.Kind == ThingKind.Cooktable);
        // Bottles go round: poured into the table, carried back to the pile, refilled at the lake; the pile keeps its filters for every fill.
        // The table's water is kept under ten liters: filled to its stack of 64, it would need no bottle for the rest of the check.
        // The warm-up covers a bottle coming back part full, whose status is built once.
        // A bottle filled for the first time since the world loaded becomes an object holding its water, about 1.3 KB once per bottle,
        // and an emptied one is kept to fill again: the four empty bottles in their pile may first fill during the measured runs (measured 1.3 bytes a tick).
        Check("tick: cooking with water bottles", () => {
            kitchen.Tick(1 / 60f); Fed(kitchen); pantry.Inventory.Add("raw_meat", 64 - pantry.Inventory["raw_meat"]); pantry.Inventory.Add("wood", 64 - pantry.Inventory["wood"]);
            table.Inventory.Remove(Water.Liquid, Math.Max(0, table.Inventory[Water.Liquid] - 9));
        }, maxBytesPerRun: 2, warmup: 6000, runs: 3000);
        Require(kitchen.Things.Sum(t => t.Inventory["meat_stew"]) > 0 && kitchen.Workers.All(w => !w.Status.Contains("no accepting storage")), "the water kitchen should cook stew from poured water and store its bottles");
    }

    private static void CheckMinersAtTheFaceAllocateNothing(GameData data) {
        var world = WorkingMine(data, out var mine);
        // Measure steady excavation past the timber limit without stopping to fit supports.
        MineCaveInSteps.SetCaveInRolls(world);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        Work(world, 12, () => world.Workers.All(w => w.WorkState == WorkerWorkState.Digging));
        Require(world.Workers.All(w => w.WorkState == WorkerWorkState.Digging), "the crew must reach the face before measuring");
        // Advance to an exposed deposit so the measured ticks exercise the steady excavation between deposit creation events.
        void ExcavateTick() { world.Tick(1 / 60f); Fed(world); mine.Output!.Clear(); }
        for (int tick = 0; tick < 4800 && mine.MineExcavated < 70; tick++) ExcavateTick();
        Require(mine.MineExcavated == 70, "the crew must expose the deposit before measuring steady excavation");
        var before = new MinePassage(mine);
        Check("tick: miners at the face", ExcavateTick, warmup: 0);
        var passage = new MinePassage(mine);
        Require(passage.OpenLength > before.OpenLength && world.Workers.All(w => passage.Contains(w.Pos) && passage.Depth(w.Pos) > before.OpenLength),
            $"the crew must excavate and walk past the old face during the measured ticks, with the passage growing from {before.OpenLength} to {passage.OpenLength} m");
    }

    private static void CheckATunnelWorkerAtTheAdvancingFaceAllocatesNothing(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        var worker = AddWorker(world, site.Pos);
        worker.Tool = "steel_pick";
        world.SetDuty(worker, site, JobKind.TunnelWork, true);
        Work(world, 10, () => site.Progress > 0);
        Require(site.Progress > 0, "the tunnel worker must have reached the face");
        float progress = site.Progress;
        var start = worker.Pos;
        Check("tick: worker digging the utility tunnel", () => { world.Tick(1 / 60f); Fed(world); }, warmup: 240, runs: 900);
        Require(site.TunnelStage == TunnelStage.UtilityTunnel && site.Progress > progress + 8
            && TunnelTerrain.Along(worker.Pos) > TunnelTerrain.Along(start) + .2f,
            "the worker must keep digging and following the advancing face through the measured ticks");
    }

    private static void CheckATunnelClearingCrewAllocatesNothing(GameData data) {
        var (world, site, crew) = TunnelCrewSteps.NearHourlyBatch(data, 2);
        site.Progress = 0;
        Work(world, 6, () => crew.All(w => w.WorkState == WorkerWorkState.TunnelShoveling));
        float progress = site.Progress;
        Check("tick: tunnel crew shovelling together", () => { world.Tick(1 / 60f); Fed(world); }, warmup: 240);
        Require(site.Progress > progress + 17 && site.TunnelRubble == 0,
            "both equipped workers should keep shovelling between hourly loads throughout the measured ticks");
    }

    private static void CheckPatrollingWolvesAllocateNothing(GameData data) {
        var world = new World(data);
        RunUntilPhase(world, (19 + 50f / 60) / 24);
        SafeTick(world, .1f);
        Require(world.Wolves.Count == 5, "the allocation check needs five wolves out on patrol");
        // A new wolf allocates once on departure. Measure the patrols between departures.
        ShutDens(world);
        // Patrolling wolves walk slowly, so the warm-up runs long enough for their first-time costs to land before the measured runs.
        Check("tick: wolves patrolling", () => { world.Tick(1 / 60f); Fed(world); FreePlayer(world); }, warmup: 2400);
    }

    private static void CheckHuntingWolvesAtNightAllocateNothing(GameData data) {
        var night = new World(data);
        RunUntilPhase(night, data.NightStarts + .05f);
        ShutDens(night);
        // A pack that has smelled the player closes in; the player is kept on their feet so the hunt never ends.
        for (int i = 0; i < 3; i++) PlaceWolf(night, new Wolf { Pos = night.Slide(night.Player, Vector2.Right.Rotated(i * 2.1f) * 15) });
        Check("tick: night, wolves hunting", () => { night.Tick(1 / 60f); Fed(night); FreePlayer(night); }, warmup: 600);
    }

    private static void CheckWolvesFollowingATorchAllocateNothing(GameData data) {
        // Wolves a torch scared off circle the player in follow mode, each given its way round on the first tick.
        var (torchlit, _) = WolfSteps.Followed(data, 3);
        Check("tick: night, wolves following a torch", () => { torchlit.Tick(1 / 60f); Fed(torchlit); }, warmup: 600);
    }

    private static void CheckWolvesCirclingACampfireAllocateNothing(GameData data) {
        // Hunters keep to the edge of the lit campfire the player stands by, each given its way round on the first tick.
        var night = NightWorld(data);
        var centre = night.Player = Terrain.Spawn;
        night.Add(ThingKind.Campfire, centre).Burn = 90;
        for (int i = 0; i < 3; i++) PlaceWolf(night, new Wolf { Pos = centre + Vector2.Right.Rotated(i * 2.1f) * 7 });
        Check("tick: night, wolves circling a campfire", () => { night.Tick(1 / 60f); Fed(night); }, warmup: 600);
    }

    private static void CheckSleepWhileTimeRunsFasterAllocatesNothing(GameData data) {
        // The only player sleeps on a straw bed by day, so every frame runs the extra steps of faster time.
        var world = EmptyWorld(data);
        var bed = StrawBedSteps.Build(world);
        world.Sleep.Start(bed);
        world.Tick(StrawBed.LieDownSeconds + 1);
        float time = world.Time;
        Check("tick: day, everyone asleep while time runs faster", () => { world.Tick(1 / 60f); Fed(world); });
        Require(world.Me.SleepingAt == bed.Id && world.Time - time > 2 * 660 / 60f, "the measured frames should have run faster time");
    }

    private static void CheckWolvesAtACabinsDoorAllocateNothing(GameData data) {
        // Wolves come to the locked door of the cabin the player is in: one scratches at it while the other waits, then both patrol away.
        var (indoors, hut, _) = DoorCheckSteps.ShelteredNight(data, locked: true);
        for (int i = 0; i < 2; i++) PatrolWolf(indoors, new Wolf { Pos = Doorways.DoorPoint(hut) + new Vector2(2 * i - 1, 7) });
        Check("tick: night, wolves at a cabin's door", () => { indoors.Tick(1 / 60f); Fed(indoors); }, warmup: 300);
    }

    private static void CheckAFirebugDartingFromThePlayerAllocatesNothing(GameData data) {
        // The player keeps three metres from a firebug, which darts off and rests in turn.
        var (meadow, bug, _) = FirebugSteps.FirebugNight(data);
        Check("tick: night, a firebug darting from the player", () => { meadow.Player = meadow.Firebugs.At(bug) + new Vector2(-3, 0); meadow.Tick(1 / 60f); Fed(meadow); }, warmup: 600);
    }

    /// <summary>
    /// Fails when <paramref name="work"/>, after <paramref name="warmup"/> runs, allocates more than <paramref name="maxBytesPerRun"/>
    /// bytes per run over <paramref name="runs"/> more. The total counts, so an allocation every few runs fails a budget of 0 too.
    /// </summary>
    public static void Check(string label, Action work, long maxBytesPerRun = 0, int warmup = 60, int runs = 600) {
        for (int i = 0; i < warmup; i++) work();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < runs; i++) work();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        string report = $"{label}: {bytes} B over {runs} runs, {(double)bytes / runs:0.#} B per run (budget {maxBytesPerRun} B)";
        GD.Print(report);
        Require(bytes <= maxBytesPerRun * runs, $"Allocation budget exceeded: {report}");
    }

}
