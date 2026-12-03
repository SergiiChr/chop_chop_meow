using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;

/// <summary>Finding and mining the saltpeter in the cave's passages.</summary>
public static class SaltpeterChecks {
    public static void Run(GameData data) {
        Test(CheckDepositsOfManySizesLieSpreadThroughThePassages, data);
        Test(CheckThePlayerMinesSaltpeterWithAPickaxe, data);
        Test(CheckADepositIsDrawnSmallerTheLessItHolds, data);
        Test(CheckAMinedDepositStaysMinedAfterALoad, data);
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
        Require(world.Goals.Status(GoalId.Expansion) == GoalStatus.Hidden, "the Expansion goal should stay hidden until a player has saltpeter");
        Give(world, "steel_pick");
        world.Gather(deposit, data.GatherSeconds);
        int mined = world.Backpack[Saltpeter.Item];
        Require(mined > 0 && deposit.Remaining == held - mined, "a player with a pickaxe should mine saltpeter out of the deposit");
        Require(world.Goals.Status(GoalId.Expansion) == GoalStatus.Active, "the first saltpeter should bring up the Expansion goal");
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
}
