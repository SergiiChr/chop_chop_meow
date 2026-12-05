using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;
using static WorkerSteps;

/// <summary>Checks of the crew's day: taking the ferry to Town at dusk and coming back on it at dawn.</summary>
public static class DailyRoutineChecks {
    public static void Run(GameData data) {
        Test(CheckCrewSignsOutAtDuskKeepingLoadsAndJobs, data);
        Test(CheckWorkersHeadForTheFerryAtWalkingPace, data);
        Test(CheckCrewComesBackAtDawnPaidAndKeepsItsJobs, data);
    }

    private static void CheckCrewSignsOutAtDuskKeepingLoadsAndJobs(GameData data) {
        var crew = StartDayCrew(data);
        var (world, tree, _, _, forge, cutter, pumper, _) = crew;
        var sign = SignOutCrew(crew);
        Require(world.Workers.All(w => !world.Sees(w)), "a worker in Town should be out of sight");
        Require(cutter.Bag["wood"] == 2, "signing out should keep carried items");
        Require(cutter.Assignment == tree.Id, "signing out should keep the cutter's assignment");
        Require(pumper.Assignment == forge.Id, "signing out should keep the pumper's assignment");
        Require(world.FetchBlock(sign) == "Your workers have signed out until morning.", "nobody should run for prices after signing out");
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Workers.All(w => w.Passage == Passage.Town), "workers in Town should stay there after loading");
    }

    /// <summary>A worker heading for the ferry at dusk and a runner off for prices walk as fast as a worker walks.</summary>
    private static void CheckWorkersHeadForTheFerryAtWalkingPace(GameData data) {
        var post = ByTheSea - Terrain.Seaward * 20;
        var world = EmptyWorld(data);
        var sign = world.Add(ThingKind.Signpost, post);
        var walker = AddWorker(world, sign.Pos + Vector2.One);
        RunUntil(world, data.DuskStarts * data.DaySeconds + .2f);
        var from = walker.Pos;
        SafeTick(world, 1);
        Require(Math.Abs(walker.Pos.DistanceTo(from) - World.WorkerSpeed) < .3f, $"a worker heading home should walk at walking pace, not {walker.Pos.DistanceTo(from):0.00} tiles a second");
        world = EmptyWorld(data);
        sign = world.Add(ThingKind.Signpost, post);
        var runner = AddWorker(world, sign.Pos + Vector2.One);
        world.Assign(runner, sign);
        Require(world.FetchPrices(sign), "a morning runner should set off for prices");
        from = runner.Pos;
        SafeTick(world, 1);
        Require(Math.Abs(runner.Pos.DistanceTo(from) - World.WorkerSpeed) < .3f, $"a runner off for prices should walk at walking pace, not {runner.Pos.DistanceTo(from):0.00} tiles a second");
    }

    private static void CheckCrewComesBackAtDawnPaidAndKeepsItsJobs(GameData data) {
        var crew = StartDayCrew(data);
        var (world, tree, chest, _, forge, cutter, pumper, hauler) = crew;
        SignOutCrew(crew);
        RunUntil(world, data.DaySeconds - 1);
        world.SetFilter(chest, Inventory.Everything, false, true);
        Require(world.Workers.All(w => w.Passage == Passage.Town), "until dawn the crew should stay in Town");
        SafeTick(world, 2);
        Require(world.Workers.All(w => w.Passage == Passage.Aboard), "as dawn breaks the crew should be on the ferry back");
        Work(world, 400, () => cutter.Pos.DistanceTo(tree.Pos) < 3 && pumper.Pos.DistanceTo(forge.Pos) < 3);
        Require(world.Workers.All(w => w.Passage == Passage.None && w.WageDebt == 0),
            "after dawn paid workers should all be back ashore and owed nothing");
        Require(cutter.Pos.DistanceTo(tree.Pos) < 3, "at dawn the cutter should walk back to work from the ferry");
        Require(pumper.Pos.DistanceTo(forge.Pos) < 3, "at dawn the pumper should walk back to work from the ferry");
        Require(cutter.Assignment == tree.Id, "a night away should keep the cutter's assignment");
        Require(pumper.Assignment == forge.Id, "a night away should keep the pumper's assignment");
        Require(hauler.Assignment == forge.Id, "a night away should keep the hauler's assignment");
    }
}
