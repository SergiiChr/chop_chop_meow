using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static SulfurQuarrySteps;
using static WorldSteps;

internal static class SulfurQuarryChecks {
    internal static void Run(GameData data) {
        Test(CheckTheStockedQuarryFitsTheModelBudget, data);
        Test(CheckTheRoundCutHasAWorkingFloorAndAnOpenEntrance, data);
        Test(CheckTheQuarryNeedsAnOpenSiteAndAnEquippedCrew, data);
        Test(CheckEachMinerWorksASeparateFaceAndCarriesToThePallet, data);
        Test(CheckAMinerFinishesTheCarryToThePalletAfterLoading, data);
        Test(CheckTheCrewBringsRepeatedLoadsDownTheStairsAfterReloading, data, slow: true);
        Test(CheckAHaulerTakesSulfurBeforeTheQuarryOutputFills, data);
        Test(CheckSteadyQuarryWorkAllocatesNothing, data);
    }

    private static void CheckTheStockedQuarryFitsTheModelBudget(GameData data) {
        var quarry = new SulfurQuarryProp(new Thing { Kind = ThingKind.SulfurQuarry, Pos = CraterFloor });
        quarry.ShowStock(Worker.BagStack, data);
        int triangles = ModelSteps.Triangles(quarry.Root, visibleOnly: true);
        quarry.Root.Free();
        Require(triangles is > 0 and <= 2500, $"the quarry with a full pallet should fit the building triangle ceiling, got {triangles}");
    }

    private static void CheckTheRoundCutHasAWorkingFloorAndAnOpenEntrance(GameData data) {
        var world = EmptyWorld(data);
        world.Player = CraterFloor + Vector2.Right * 3.25f;
        float original = world.WalkingHeight(CraterFloor);
        var quarry = BuildQuarry(world, Mathf.Pi / 2);
        Require(world.WalkingHeight(quarry.Pos) < original - .8f, "the working floor should be cut below the crater");
        var entrance = quarry.ToWorld(new Vector2(0, 3.3f));
        Require(world.CanStand(quarry.Pos) && world.CanStand(entrance), "the floor and the entrance beside the pallet should be open");
        var ramp = quarry.ToWorld(new Vector2(0, 2));
        Require(world.WalkingHeight(ramp) > world.WalkingHeight(quarry.Pos) + .3f,
            "the ramp should carry walkers above the cut as they climb to the pallet");
        Require(!world.CanStand(quarry.ToWorld(new Vector2(.89f, 2))), "the rail should keep walkers on the planks");
        Require(!world.CanStand(quarry.ToWorld(SulfurQuarry.Pallet)), "a rotated pallet should block walking through its stock");
        var step = (quarry.Pos - entrance).Normalized() * .15f;
        for (int i = 0; i < 22; i++) entrance = world.Slide(entrance, step);
        Require(entrance.DistanceTo(quarry.Pos) < .02f, "a player should be able to walk in through the opening");
        foreach (var rock in new Vector2[] { new(-2, 0), new(2, 0), new(0, -2) })
            Require(!world.CanStand(quarry.ToWorld(rock)), "the terraces should block walking on both sides and along the back");
        var insideRock = quarry.ToWorld(new Vector2(0, -1.7f));
        var clear = world.Slide(insideRock, (quarry.Pos - insideRock).Normalized() * .08f);
        Require(clear.DistanceTo(quarry.Pos) < insideRock.DistanceTo(quarry.Pos), "a player saved at the rock edge should be able to step out");
        Require(world.Construction.Dismantle(quarry) && Mathf.IsEqualApprox(world.WalkingHeight(CraterFloor), original),
            "taking the quarry down should restore the crater floor");
    }

    private static void CheckTheQuarryNeedsAnOpenSiteAndAnEquippedCrew(GameData data) {
        var world = EmptyWorld(data);
        Require(world.Construction.Build(ThingKind.SulfurQuarry, Terrain.Spawn + new Vector2(2, 0)) == null,
            "the quarry should be refused on the valley floor");
        world.Player = CraterFloor + Vector2.Right * 3.25f;
        var quarry = BuildQuarry(world);
        Require(world.Construction.Build(ThingKind.SulfurQuarry, CraterFloor + Vector2.Up * 2) == null,
            "the crater should have room for one quarry plan");
        var workers = Enumerable.Range(0, 4).Select(i => AddWorker(world, world.Player + Vector2.Right * (.3f * i))).ToArray();
        foreach (var worker in workers) world.SetDuty(worker, quarry, JobKind.Mine, true);
        Require(workers.Count(w => World.HasDuty(w, quarry.Id, JobKind.Mine)) == 3 && !World.HasDuty(workers[^1], quarry.Id, JobKind.Mine),
            "the quarry should have three mining positions");
        RunUntil(world, world.Time + 4);
        Require(quarry.Output![SulfurDeposit.Item] == 0, "an untooled crew should produce no Sulfur");
    }

    private static void CheckEachMinerWorksASeparateFaceAndCarriesToThePallet(GameData data) {
        var world = EmptyWorld(data);
        world.Player = CraterFloor + Vector2.Right * 3.25f;
        var quarry = BuildQuarry(world);
        var crew = Enumerable.Range(0, 3).Select(i => AddWorker(world, quarry.Pos + new Vector2((i - 1) * .45f, 2.35f + i * .25f))).ToArray();
        foreach (var miner in crew) {
            miner.Tool = "steel_pick";
            world.SetDuty(miner, quarry, JobKind.Mine, true);
        }
        var faces = new Vector2?[crew.Length];
        var carried = new bool[crew.Length];
        var returned = new int[crew.Length];
        // At this rate the miners meet beside the rail on their second trip.
        const int ticksPerSecond = 45;
        for (int step = 0; step < 24 * ticksPerSecond && returned.Any(count => count < 3); step++) {
            world.Tick(1f / ticksPerSecond, sleeping: true);
            Nourished(world);
            for (int i = 0; i < crew.Length; i++) {
                var miner = crew[i];
                if (miner.WorkState == WorkerWorkState.Digging) {
                    faces[i] ??= miner.Pos;
                    if (carried[i]) {
                        returned[i]++;
                        carried[i] = false;
                    }
                }
                if (miner.Status == "Carrying Sulfur to the pallet" && world.WalkingHeight(miner.Pos) > world.WalkingHeight(quarry.Pos) + .5f)
                    carried[i] = true;
                if (miner.Status == "Unloading Sulfur at the quarry" && miner.Timer <= SulfurQuarry.CarryStart + 1f / ticksPerSecond)
                    Require(miner.Pos.DistanceTo(quarry.ToWorld(SulfurQuarry.Pallet)) < 1.2f, "miners should put Sulfur on the pallet beside the ramp");
            }
        }
        Require(faces.All(point => point.HasValue) && faces.Select(point => Mathf.Round(point!.Value.X * 2)).Distinct().Count() == 3,
            "the three miners should strike from separate positions along the quarry face");
        Require(returned.All(count => count >= 3) && quarry.Output![SulfurDeposit.Item] >= 9,
            "every miner should carry Sulfur up the ramps and return to the face three times without getting stuck behind a rail");
    }

    private static void CheckAMinerFinishesTheCarryToThePalletAfterLoading(GameData data) {
        var world = EmptyWorld(data);
        world.Player = CraterFloor + Vector2.Right * 3.25f;
        var quarry = BuildQuarry(world);
        var miner = AddWorker(world, CraterFloor + Vector2.Down * 1.6f);
        miner.Tool = "steel_pick";
        world.SetDuty(miner, quarry, JobKind.Mine, true);
        RunUntilSulfur(world, miner, w => w.Status == "Carrying Sulfur to the pallet", 6, "the miner should pick up a piece");

        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        var savedMiner = loaded.Workers.Single();
        var pallet = loaded.Find(quarry.Id)!.Output!;
        RunUntilSulfur(loaded, savedMiner, w => pallet[SulfurDeposit.Item] > 0 || w.WorkState == WorkerWorkState.Digging,
            4, "the miner should finish the walk to the pallet");
        Require(pallet[SulfurDeposit.Item] == 1, "the miner should unload the saved piece before breaking out another one");
    }

    private static void CheckTheCrewBringsRepeatedLoadsDownTheStairsAfterReloading(GameData data) {
        var world = new World(data);
        BuildCraterStairs(world);
        // Start early and pay the crew if the second load runs into another shift.
        SkipClock(world, 12 - world.Time);
        var quarry = BuildQuarry(world);
        Vector2 valley = VolcanoCrater.StairFoot + Vector2.Right * 3;
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, valley));
        var miner = AddWorker(world, valley);
        miner.Tool = "steel_pick";
        world.SetDuty(miner, quarry, JobKind.Mine, true);
        world.Player = valley + Vector2.Right;
        RunUntilSulfur(world, miner, w => w.Bag[SulfurDeposit.Item] == 12, 210, "a miner should bring a full load out of the crater");
        Require(quarry.Output![SulfurDeposit.Item] == 0, "the picked-up Sulfur should leave the quarry output");

        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Give(loaded, Inventory.Coins, 60);
        var restoredMiner = loaded.Workers.Single();
        var restoredChest = loaded.Find(chest.Id)!;
        Require(loaded.Find(quarry.Id)?.Kind == ThingKind.SulfurQuarry && restoredMiner.Bag[SulfurDeposit.Item] == 12,
            "the quarry and the load in hand should both survive a save");
        RunUntilSulfur(loaded, restoredMiner, _ => restoredChest.Inventory[SulfurDeposit.Item] >= 24, 1250,
            "the same miner should carry two full loads down the real stair route without spending any hand deposit");
        Require(restoredChest.Inventory[SulfurDeposit.Item] == 24, "storage should gain the two loads once each");
        Require(loaded.ThingsOf(ThingKind.SulfurDeposit).All(deposit => deposit.Remaining == SulfurDeposit.Stock),
            "working the quarry should leave both hand deposits full");
    }

    private static void CheckAHaulerTakesSulfurBeforeTheQuarryOutputFills(GameData data) {
        var world = EmptyWorld(data);
        world.Player = CraterFloor + Vector2.Right * 3.25f;
        var quarry = BuildQuarry(world);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, CraterFloor + Vector2.Down * 4));
        var miner = AddWorker(world, CraterFloor + Vector2.Down * 1.6f);
        miner.Tool = "steel_pick";
        world.SetDuty(miner, quarry, JobKind.Mine, true);
        var hauler = AddWorker(world, chest.Pos + Vector2.Left * .7f);
        world.SetDuty(hauler, quarry, JobKind.Haul, true);
        RunUntilSulfur(world, hauler, w => w.Bag[SulfurDeposit.Item] > 0, 10, "the hauler should pick up a piece");
        Require(hauler.Pos.DistanceTo(quarry.ToWorld(SulfurQuarry.Pallet)) < 1.2f,
            "the hauler should collect from the pallet outside the cut");
        RunUntilSulfur(world, hauler, _ => chest.Inventory[SulfurDeposit.Item] > 0, 8,
            "a Haul worker without a pickaxe should make the first delivery before the pallet fills");
        Require(chest.Inventory[SulfurDeposit.Item] + quarry.Output![SulfurDeposit.Item] < 12
            && miner.Bag[SulfurDeposit.Item] == 0 && hauler.Tool == "", "the hauler should have brought out a partial stack with no mining tool");
    }

    private static void CheckSteadyQuarryWorkAllocatesNothing(GameData data) {
        var world = EmptyWorld(data);
        world.Player = CraterFloor + Vector2.Right * 3.25f;
        var quarry = BuildQuarry(world);
        var miner = AddWorker(world, CraterFloor + Vector2.Down * 1.6f);
        miner.Tool = "steel_pick";
        world.SetDuty(miner, quarry, JobKind.Mine, true);
        RunUntilSulfur(world, miner, _ => quarry.Output![SulfurDeposit.Item] == 1, 6, "the miner should have worked one round");
        AllocationChecks.Check("tick: Sulfur quarry breaking and collecting", () => { world.Tick(1 / 60f); Nourished(world); });
        Require(quarry.Output![SulfurDeposit.Item] > 1, "more Sulfur should reach the pallet during the measured ticks");
    }
}
