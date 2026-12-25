using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>Runs Repair duty on an anvil with a repair supplied by the check.</summary>
internal static class RepairChecks {
    public static void Run(GameData data) {
        Test(CheckWorkerResumesRepairAfterLoading, data);
        Test(CheckMotivatedWorkerRepairsFaster, data);
    }

    private static void CheckWorkerResumesRepairAfterLoading(GameData data) {
        var world = FundedWorld(data);
        var anvil = world.Add(ThingKind.Anvil, new Vector2(22, 20));
        var worker = AddWorker(world, anvil.Pos + new Vector2(0, 2));
        world.SetDuty(worker, anvil, JobKind.Repair, true);
        Require(!World.HasDuty(worker, anvil.Id, JobKind.Repair), "an anvil with no repair should not offer Repair duty");
        anvil.Repair = new RepairWork { SecondsLeft = 4 };
        world.SetDuty(worker, anvil, JobKind.Repair, true);
        Require(World.HasDuty(worker, anvil.Id, JobKind.Repair), "a repairable place should offer Repair duty");
        RunUntilOnDutyFor(world, 15);
        Work(world, 1);
        Require(anvil.Repair.SecondsLeft == 4 && worker.Status.Contains("repair"), "the worker should wait for a hammer without doing work");

        var rack = world.Add(ThingKind.Toolstation, worker.Pos + Vector2.Right);
        rack.Inventory.Add("steel_hammer", 1);
        Work(world, 12, () => anvil.Repair.SecondsLeft < 4);
        Require(anvil.Repair.SecondsLeft is > 0 and < 4 && worker.Tool == "steel_hammer", "the worker should collect the hammer, reach the anvil, and start repair");
        float remaining = anvil.Repair.SecondsLeft;
        var saved = world.Serialize();
        Work(world, 7, () => anvil.Repair.SecondsLeft == 0);
        Require(anvil.Repair.SecondsLeft == 0, "the first run should finish the repair");
        world.Deserialize(saved);
        var loaded = world.Find(anvil.Id)!;
        var crew = world.Workers.Single(w => w.Id == worker.Id);
        Require(loaded.Repair?.SecondsLeft == remaining && World.HasDuty(crew, loaded.Id, JobKind.Repair),
            "loading should restore the work left and the duty");
        Work(world, 7, () => loaded.Repair.SecondsLeft == 0);
        Require(loaded.Repair.SecondsLeft == 0, "the restored worker should finish the repair");
        Work(world, .5f);
        Require(crew.WorkState != WorkerWorkState.Repairing && World.HasDuty(crew, loaded.Id, JobKind.Repair),
            "the worker should stop hammering when the repair is complete and keep the duty");
    }

    private static void CheckMotivatedWorkerRepairsFaster(GameData data) {
        var world = FundedWorld(data);
        RunUntilOnDutyFor(world, 2);
        var first = world.Add(ThingKind.Anvil, new Vector2(22, 20));
        var second = world.Add(ThingKind.Anvil, first.Pos + Vector2.Right * 4);
        first.Repair = new RepairWork { SecondsLeft = 4 };
        second.Repair = new RepairWork { SecondsLeft = 4 };
        var baseWorker = AddWorker(world, first.Pos + Vector2.Down);
        var motivated = AddWorker(world, second.Pos + Vector2.Down, WorkerTier.Motivated);
        baseWorker.Tool = motivated.Tool = "steel_hammer";
        world.SetDuty(baseWorker, first, JobKind.Repair, true);
        world.SetDuty(motivated, second, JobKind.Repair, true);

        SafeTick(world, 1, step: .25f);
        Require(first.Repair.SecondsLeft == 3 && second.Repair.SecondsLeft == 2.75f,
            $"After one second of Repair, Base should have 3 seconds left and Motivated 2.75, got {first.Repair.SecondsLeft} and {second.Repair.SecondsLeft}.");
    }
}
