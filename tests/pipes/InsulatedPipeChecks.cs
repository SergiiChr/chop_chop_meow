using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class InsulatedPipeChecks {
    public static void Run(GameData data) {
        Test(CheckOneHarvestAndOneRopeMakeFourPipeInsulation, data);
        Test(CheckTheSamePlanLaysAndUpgradesPipes, data);
        Test(CheckAutumnTracksAllLaidPipes, data);
    }

    private static void CheckOneHarvestAndOneRopeMakeFourPipeInsulation(GameData data) {
        var world = EmptyWorld(data);
        var bench = world.Add(ThingKind.Bench, Terrain.Spawn);
        world.Player = bench.Pos + Vector2.One;
        Require(data.Recipes.ContainsKey("cloth"), "the bench should make Cloth from Cotton");
        Give(world, "cotton", 4);
        world.QueueBatch(bench, "cloth");
        SafeTick(world, 15, until: () => bench.Inventory["cloth"] > 0);
        world.Collect(bench);
        Require(world.Backpack["cloth"] == 1 && world.Backpack["cotton"] == 2, "weaving one Cloth should leave two Cotton for the padding");
        Give(world, "nettle_rope");
        world.QueueBatch(bench, "pipe_insulation");
        SafeTick(world, 15, until: () => bench.Inventory["pipe_insulation"] > 0);
        world.Collect(bench);
        Require(world.Backpack["pipe_insulation"] == 4 && world.Backpack["cotton"] == 0 && world.Backpack["cloth"] == 0
            && world.Backpack["nettle_rope"] == 0, "the bench should bind the remaining Cotton and Cloth with Nettle rope");
    }

    private static void CheckAutumnTracksAllLaidPipes(GameData data) {
        var world = EmptyWorld(data);
        var tile = new Vector2I(80, 80);
        world.Player = tile + Vector2.Down;
        const GoalId goal = GoalId.InsulatePipes;
        Require(world.Goals.Status(goal) == GoalStatus.Hidden, "the insulation task should wait until autumn");
        SkipClock(world, 60 * data.DaySeconds - world.Time);
        Require(world.Goals.Status(goal) == GoalStatus.Active, "autumn should introduce the insulation task");
        Give(world, "steel_pipe", 2);
        Give(world, "pipe_insulation", 2);
        world.Construction.Build(ThingKind.SteelPiping, tile);
        world.Construction.Build(ThingKind.InsulatedPipe, tile + Vector2I.Right);
        Require(world.Goals.Status(goal) == GoalStatus.Active, "one exposed section should keep the task open");
        world.Construction.Build(ThingKind.InsulatedPipe, tile);
        Require(world.Goals.Status(goal) == GoalStatus.Completed, "upgrading the last section should complete the task");
        Give(world, "steel_pipe");
        world.Construction.Build(ThingKind.SteelPiping, tile + Vector2I.Left);
        Require(world.Goals.Status(goal) == GoalStatus.Active, "extending the network with a bare pipe should reopen the task");
    }

    private static void CheckTheSamePlanLaysAndUpgradesPipes(GameData data) {
        var world = EmptyWorld(data);
        var tile = new Vector2I(80, 80);
        world.Player = tile + Vector2.Down;
        const ThingKind plan = ThingKind.InsulatedPipe;
        Give(world, "steel_pipe", 2);
        world.Construction.Build(plan, tile);
        Require(!world.SteelPipes.Laid(tile) && world.Backpack["steel_pipe"] == 2, "missing Pipe insulation must leave the Steel pipe in the backpack");
        Give(world, "pipe_insulation", 3);
        world.Construction.Build(plan, tile);
        var elbow = tile + Vector2I.Right;
        world.Construction.Build(ThingKind.SteelPiping, elbow, Mathf.Pi, PipeShape.Elbow);
        Require(world.SteelPipes.Insulated(tile) && world.Backpack["steel_pipe"] == 0 && world.Backpack["pipe_insulation"] == 2,
            "a new section should spend one Steel pipe and one Pipe insulation");
        world.Construction.Build(plan, elbow, 0, PipeShape.Cross);
        world.Construction.Build(plan, elbow);
        string save = world.Serialize();
        Require(world.Construction.TakeUpPipe(elbow), "the upgraded elbow should come up before reloading");
        world.Deserialize(save);
        Require(world.SteelPipes.Insulated(elbow) && world.SteelPipes.RotationAt(elbow) == Mathf.Pi
            && world.SteelPipes.ShapeAt(elbow) == PipeShape.Elbow && world.SteelPipes.ConnectionMask(tile) == 1,
            "an upgrade should preserve the existing elbow, orientation and connection after loading");
        Require(world.Backpack["pipe_insulation"] == 1, "upgrading twice should only spend one Pipe insulation");
    }
}
