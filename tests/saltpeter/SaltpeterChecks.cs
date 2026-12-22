using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static SaltpeterSteps;
using static WorldSteps;

/// <summary>Finding and mining the saltpeter in the cave's passages.</summary>
public static class SaltpeterChecks {
    public static void Run(GameData data) {
        Test(CheckDepositsOfManySizesLieSpreadThroughThePassages, data);
        Test(CheckThePlayerMinesSaltpeterWithAPickaxe, data);
        Test(CheckADepositIsDrawnSmallerTheLessItHolds, data);
        Test(CheckAMinedDepositStaysMinedAfterALoad, data);
        Test(CheckDawnAddsMoreSaltpeterInAForestedValley, data);
        Test(CheckMiningLeavesTheOldWallBare, data);
        Test(CheckTheNextDepositsSurviveSaving, data);
        Test(CheckRenewalDoesNotReturnToAMinedWallAfterLoading, data);
        Test(CheckANewDepositAvoidsAPlayerAtItsWall, data);
        Test(CheckSleepingThroughDawnClearsABlastedDeposit, data);
        Test(CheckASaveWithoutItsSiteHistoryIsRefused, data);
    }

    private static void CheckASaveWithoutItsSiteHistoryIsRefused(GameData data) {
        var world = new World(data);
        var save = System.Text.Json.Nodes.JsonNode.Parse(world.Serialize())!.AsObject();
        Require(save.Remove("UsedSaltpeterSites"), "a furnished world should save which renewal sites it has used");
        bool refused = false;
        try { new World(data).Deserialize(save.ToJsonString()); } catch (System.InvalidOperationException) { refused = true; }
        Require(refused, "a furnished save without its used renewal sites should be refused rather than worked out from its deposits");
    }

    private static void CheckDepositsOfManySizesLieSpreadThroughThePassages(GameData data) {
        var world = new World(data);
        var deposits = world.ThingsOf(ThingKind.Saltpeter).ToArray();
        Require(deposits.Length >= 12, $"at least twelve deposits should lie in the passages, got {deposits.Length}");
        Require(deposits.All(deposit => deposit.Remaining is >= 10 and <= 200), "every deposit should hold from 10 to 200 saltpeter");
        Require(deposits.Any(deposit => deposit.Remaining < 60) && deposits.Any(deposit => deposit.Remaining > 120), "small and large deposits should both be found");
        foreach (var deposit in deposits) {
            float floor = deposit.CaveFloor!.Value;
            var into = Vector2.FromAngle(deposit.Rotation);
            Require(ValleyCaves.Map.Ground.Depth(new Vector3(deposit.Pos.X, floor + Saltpeter.Knee, deposit.Pos.Y)) > 0
                && ValleyCaves.Map.Ground.Depth(new Vector3(deposit.Pos.X - into.X * .1f, floor + Saltpeter.Knee, deposit.Pos.Y - into.Y * .1f)) <= 0,
                $"the deposit at {deposit.Pos} should sit in the face of a wall, with rock behind it and open passage in front");
            var front = deposit.Pos - into * Saltpeter.StandOff;
            Require(ValleyCaves.Map.Stand(front, floor, out var spot) && spot.Stance != CaveStance.Crawling,
                $"a player should be able to walk or bend up to the deposit at {deposit.Pos}");
        }
        float widest = deposits.Max(a => deposits.Max(b => a.Pos.DistanceTo(b.Pos)));
        Require(widest > 80, $"the deposits should be spread through the caves, but the two furthest apart are {widest:0} m apart");
        Require(world.Things.All(thing => thing.Kind != ThingKind.Saltpeter || thing.CaveFloor != null), "saltpeter should be found only in the caves");
    }

    private static void CheckThePlayerMinesSaltpeterWithAPickaxe(GameData data) {
        var world = new World(data);
        var deposit = world.ThingsOf(ThingKind.Saltpeter)[0];
        int held = deposit.Remaining;
        var front = deposit.Pos - Vector2.FromAngle(deposit.Rotation) * Saltpeter.StandOff;
        PutInCave(world, new Vector3(front.X, deposit.CaveFloor!.Value, front.Y));
        Drop(world, "steel_pick");
        world.Gather(deposit, data.GatherSeconds);
        Require(world.Backpack[Saltpeter.Item] == 0 && deposit.Remaining == held, "saltpeter must stay in its deposit when the player has no pickaxe");
        Require(world.Goals.Status(GoalId.BuildTunnel) == GoalStatus.Hidden, "the tunnel goal should stay hidden underground before reaching the Badlands");
        Give(world, "steel_pick");
        world.Gather(deposit, data.GatherSeconds);
        int mined = world.Backpack[Saltpeter.Item];
        Require(mined > 0 && deposit.Remaining == held - mined, "a player with a pickaxe should mine saltpeter out of the deposit");
        Require(world.Goals.Status(GoalId.BuildTunnel) == GoalStatus.Hidden, "mining saltpeter before reaching the Badlands must leave the tunnel goal hidden");
    }

    private static void CheckADepositIsDrawnSmallerTheLessItHolds(GameData data) {
        float least = Saltpeter.Size(10), middle = Saltpeter.Size(100), most = Saltpeter.Size(200);
        Require(least < middle && middle < most, "a deposit should be drawn larger the more it holds");
        Require(most / least is > 1.5f and < 2.5f, $"the largest deposit should be about twice as wide as the smallest, but is {most / least:0.00} times");
    }

    private static void CheckAMinedDepositStaysMinedAfterALoad(GameData data) {
        var world = new World(data);
        var deposit = world.ThingsOf(ThingKind.Saltpeter)[0];
        int held = deposit.Remaining;
        var front = deposit.Pos - Vector2.FromAngle(deposit.Rotation) * Saltpeter.StandOff;
        PutInCave(world, new Vector3(front.X, deposit.CaveFloor!.Value, front.Y));
        Give(world, "steel_pick");
        world.Gather(deposit, data.GatherSeconds);
        string saved = world.Serialize();
        world.Gather(deposit, data.GatherSeconds);
        world.Deserialize(saved);
        Require(world.Find(deposit.Id) is Thing loaded && loaded.Remaining < held && loaded.Remaining == held - world.Backpack[Saltpeter.Item],
            "a load should bring the deposit back as it was saved, with what was mined still out of it");
    }

    private static void CheckDawnAddsMoreSaltpeterInAForestedValley(GameData data) {
        var forested = new World(data);
        var logged = new World(data);
        BatColonySteps.FellValleyTrees(logged);
        for (int night = 1; night <= 10; night++) {
            var newForested = AtNextDawn(forested);
            var newLogged = AtNextDawn(logged);
            Require(newForested.Length == 4, $"the full colony should leave four new deposits on night {night}, got {newForested.Length}");
            if (night == 1)
                Require(newLogged.Length == 3, "the first dawn after logging should use the smaller, updated colony");
            if (night >= 8)
                Require(logged.Bats.Population(BatHabitats.Valley) == 4 && newLogged.Length == 1 && newLogged[0].Remaining == 10,
                    $"the minimum colony should leave one small deposit on night {night}");
        }
    }

    private static void CheckMiningLeavesTheOldWallBare(GameData data) {
        var world = new World(data);
        var original = Active(world);
        MineOut(world, original[0]);
        MineOut(world, original[1]);
        Require(Active(world).Length == 11, "two mined deposits must stay empty until dawn");
        var added = AtNextDawn(world);
        Require(world.Find(original[0].Id) == null && world.Find(original[1].Id) == null, "dawn should discard mined-out deposits");
        Require(added.Length == 4 && added.All(deposit => original.All(old => DifferentWall(old, deposit))),
            "dawn should give the forested valley four deposits at fresh walls and leave the old walls bare");
        foreach (var deposit in added) {
            var front = Front(deposit);
            Require(ValleyCaves.Map.Stand(ValleyCaves.Ground(front), front.Y, out var spot) && spot.Stance != CaveStance.Crawling,
                "a new deposit must have a walkable or crouching floor in front of it");
            int held = deposit.Remaining;
            PutInCave(world, front);
            world.Gather(deposit, data.GatherSeconds);
            Require(deposit.Remaining < held, "a pickaxe must mine the new deposit from the floor by its wall");
        }
    }

    private static void CheckTheNextDepositsSurviveSaving(GameData data) {
        var world = new World(data);
        var initial = Active(world);
        MineOut(world, initial[0]);
        string save = world.Serialize();
        var expected = AtNextDawn(world);
        world.Deserialize(save);
        Require(Active(world).Length == 12, "loading before dawn must leave the mined deposit empty and wait for dawn");
        var restored = AtNextDawn(world);
        Require(restored.Select(deposit => (deposit.Pos, deposit.CaveFloor, deposit.Remaining))
            .SequenceEqual(expected.Select(deposit => (deposit.Pos, deposit.CaveFloor, deposit.Remaining))),
            "reloading must keep the next dawn's deposit locations and amounts");
    }

    private static void CheckRenewalDoesNotReturnToAMinedWallAfterLoading(GameData data) {
        var world = new World(data);
        var first = AtNextDawn(world)[0];
        MineOut(world, first);
        WarpOutOfCave(world.Me, Terrain.Spawn);
        world.Deserialize(world.Serialize());
        for (int night = 0; night < 100; night++) {
            var added = AtNextDawn(world);
            Require(added.All(deposit => DifferentWall(first, deposit)), "a mined wall must remain bare when the search returns to it");
            if (added.Length == 0) return;
        }
        Require(false, "the check must reach a dawn that examines every renewal site");
    }

    private static void CheckANewDepositAvoidsAPlayerAtItsWall(GameData data) {
        var world = new World(data);
        string save = world.Serialize();
        var expected = AtNextDawn(world)[0];
        world.Deserialize(save);
        PutInCave(world, Front(expected));
        var away = AtNextDawn(world);
        Require(away.Length == 4 && away.All(deposit => DifferentWall(deposit, expected)),
            "dawn should add the full four deposits while skipping the wall a player is standing at");
    }

    private static void CheckSleepingThroughDawnClearsABlastedDeposit(GameData data) {
        var world = new World(data);
        var initial = Active(world);
        var deposit = initial.First(deposit => {
            var stand = Front(deposit);
            return ValleyCaves.Map.Stand(ValleyCaves.Ground(stand), stand.Y, out var spot) && spot.Stance == CaveStance.Standing;
        });
        PutInCave(world, Front(deposit));
        var charge = ChargeBeside(world, deposit);
        ExplosiveSteps.LightFuse(world, charge);
        WarpOutOfCave(world.Me, Terrain.Spawn);
        ExplosiveSteps.Burn(world, Explosives.FuseSeconds + .3f);
        Require(deposit.Remaining == 0 && Active(world).Length == 12, "a blast must exhaust the deposit");
        var bed = StrawBedSteps.Build(world);
        RunUntilPhase(world, .72f);
        RemoveWolves(world, _ => true);
        ShutDens(world);
        world.Sleep.Start(bed);
        world.Tick(.5f);
        Require(world.Me.SleepingAt == bed.Id, "the player must fall asleep before dawn");
        UntilAllAwake(world);
        Require(world.Day == 2 && Active(world).Length == 16 && world.Find(deposit.Id) == null,
            "crossing dawn during sleep must add four deposits and discard the blasted one");
    }
}
