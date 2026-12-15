using ChopChopMeow;
using static AutomatonExcavationSteps;
using static Checks;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

internal static class AutomatonExcavationChecks {
    internal static void Run(GameData data) {
        Test(() => CheckAnAutomatonExcavatesTheSameLayersFaster(data));
        Test(() => CheckTheAutomatonWaitsForStoneToBeTakenAndBacksOut(data));
        Test(() => CheckAWorkingAutomatonLoadResumesAndStopsWithoutWater(data));
        Test(() => CheckABlockedApproachSpendsNoSupplies(data));
    }

    private static void CheckAnAutomatonExcavatesTheSameLayersFaster(GameData data) {
        var (world, mine, actor) = SetUpExcavation(data);
        var start = new MinePassage(mine).Face;
        SendToMineFace(world, actor, mine);
        float began = world.Time;
        SafeTick(world, 12, step: .05f, until: () => mine.MineExcavated == 4);
        float machineSeconds = world.Time - began;
        Require(mine.Output!["stone"] == 4 && start.IsEqualApprox(new MinePassage(mine).Face - new MinePassage(mine).Inward),
            "Four layers should add one metre of floor and four stone to the ordinary mine output.");

        var manual = FundedWorld(data);
        var other = manual.Add(ThingKind.Mine, mine.Pos);
        OpenMine(other);
        var worker = AddWorker(manual, Mines.Door(other));
        worker.Tool = "steel_pick";
        manual.SetDuty(worker, other, JobKind.Mine, true);
        SafeTick(manual, 10, step: .05f, until: () => worker.WorkState == WorkerWorkState.Digging);
        Require(worker.WorkState == WorkerWorkState.Digging && new MinePassage(other).AtFace(worker.Pos), "The ordinary worker should reach an identical face.");
        began = manual.Time;
        SafeTick(manual, 12, step: .05f, until: () => other.MineExcavated == 4);
        float workerSeconds = manual.Time - began;
        Require(other.Output!["stone"] == 4 && new MinePassage(other).Face == new MinePassage(mine).Face,
            "The worker and Automaton should excavate the same amount and produce the same stone.");
        Require(machineSeconds < workerSeconds * .7f,
            $"The Automaton should excavate four layers faster from its first work tick ({machineSeconds:0.00}s versus {workerSeconds:0.00}s).");
    }

    private static void CheckTheAutomatonWaitsForStoneToBeTakenAndBacksOut(GameData data) {
        var (world, mine, actor) = SetUpExcavation(data);
        SendToMineFace(world, actor, mine);
        // Leave one stone's space to exercise the normal stop at a full output.
        mine.Output!.Add("stone", mine.Output.StackSize - 1);
        SafeTick(world, 5, step: .05f, until: () => actor.Automaton?.Excavation?.Stage == ExcavationStage.WaitingForOutput);
        Require(mine.Output["stone"] == mine.Output.StackSize && mine.MineExcavated == 1, "The machine should fill the last space with one stone.");
        double active = actor.Automaton!.ActiveSeconds;
        SafeTick(world, 2);
        Require(actor.Automaton.ActiveSeconds == active && mine.MineExcavated == 1, "A full output should pause both excavation and powered activity.");
        mine.Output.Remove("stone", 2);
        SafeTick(world, 6, step: .05f, until: () => mine.MineExcavated == 2);
        Require(mine.MineExcavated == 2 && actor.Automaton.ActiveSeconds > active, "Work should resume once stone has been taken.");

        var passage = new MinePassage(mine);
        world.Player = actor.Pos - passage.Inward * 1.3f;
        world.AutomatonExcavation.Stop(actor);
        Require(actor.Automaton.Excavation == null, "Stopping work should release the Automaton.");
        world.Automatons.OrderMove(actor, passage.At(.72f, .5f));
        SafeTick(world, 6, step: .05f, until: () => actor.Automaton.Move == null);
        Require(actor.Pos.DistanceTo(passage.At(.72f)) < .02f, "A Move inside the mine should back along its center.");
        var outside = passage.At(-3.5f, .65f);
        world.Automatons.OrderMove(actor, outside);
        SafeTick(world, 9, step: .05f, until: () => actor.Automaton.Move == null);
        Require(actor.Pos.DistanceTo(outside) < .02f && mine.MineExcavated == 2, "Move should back the machine out of the mouth without excavating.");
    }

    private static void CheckAWorkingAutomatonLoadResumesAndStopsWithoutWater(GameData data) {
        var (world, mine, actor) = SetUpExcavation(data);
        SendToMineFace(world, actor, mine);
        var restored = new World(data, false);
        restored.Deserialize(world.Serialize());
        var loaded = restored.Find(actor.Id)!;
        var loadedMine = restored.Find(mine.Id)!;
        Require(loaded.Automaton?.Excavation?.Site == loadedMine.Id && loadedMine.Progress == mine.Progress && loaded.Pos == actor.Pos,
            "Loading should restore the active order, position and partial excavation.");
        SafeTick(restored, 35, step: .1f, until: () => loaded.Automaton!.Excavation == null);
        Require(loaded.Automaton!.Excavation == null && loaded.Automaton.Supplies[SteamEngineSlot.Coal] > 0
            && loaded.Automaton.Engine.WaterLeft < .0001 && loadedMine.MineExcavated > 4,
            "The restored order should finish more layers and stop when its water runs out.");
        int layers = loadedMine.MineExcavated;
        float progress = loadedMine.Progress;
        SafeTick(restored, 2);
        Require(loadedMine.MineExcavated == layers && loadedMine.Progress == progress, "An out-of-water Automaton should leave the face where it stopped.");
    }

    private static void CheckABlockedApproachSpendsNoSupplies(GameData data) {
        var (world, mine, actor) = SetUpExcavation(data);
        world.Add(ThingKind.Chest, new MinePassage(mine).At(-.8f));
        world.AutomatonExcavation.Start(actor, mine);
        SafeTick(world, 3);
        Require(actor.Automaton!.Excavation == null && actor.Automaton.ActiveSeconds == 0 && mine.Output!.Count == 0,
            "A blocked approach should refuse excavation without charging powered time or producing stone.");
    }
}
