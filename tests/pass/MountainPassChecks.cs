using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static ExplosiveSteps;
using static SetupSteps;
using static WorldSteps;

/// <summary>Blasting a way over the hills between the valley and the Badlands.</summary>
public static class MountainPassChecks {
    public static void Run(GameData data) {
        Test(CheckRockClosesThePassInANewWorld, data);
        Test(CheckOneBlastBringsDownOnlyTheSectionItReaches, data);
        Test(CheckSeveralChargesJoinTheValleyAndTheBadlands, data);
        Test(CheckClearedSectionsComeBackFromASave, data);
        Test(CheckABlastElsewhereLeavesThePassClosed, data);
        Test(CheckAWorkerCrossesTheOpenedPassToGatherInTheBadlands, data);
        Test(CheckAWorkerMinesTheStoneLeftOnThePass, data);
    }

    private static void CheckRockClosesThePassInANewWorld(GameData data) {
        var world = EmptyWorld(data);
        Require(world.CanStand(PassTerrain.ValleyEnd) && world.CanStand(PassTerrain.BadlandsEnd), "both ends of the trail should be open ground");
        Require(!world.Pass.Open, "a new world's pass should be closed");
        MountainPassSteps.WalkTrail(world, PassTerrain.ValleyEnd, PassTerrain.BadlandsEnd);
        Require(world.Player.Y > MountainPass.Span(0).Valley - .2f, $"the first rock should stop a player from the valley, but they reached {world.Player}");
        MountainPassSteps.WalkTrail(world, PassTerrain.BadlandsEnd, PassTerrain.ValleyEnd);
        Require(world.Player.Y < MountainPass.Span(MountainPass.Sections - 1).Badlands + .2f, $"the last rock should stop a player from the Badlands, but they reached {world.Player}");
    }

    private static void CheckOneBlastBringsDownOnlyTheSectionItReaches(GameData data) {
        var world = EmptyWorld(data);
        var face = MountainPassSteps.Face(0);
        SetOff(world, PutDownCharge(world, face), PassTerrain.ValleyEnd + new Vector2(0, 8));
        Require(world.Pass.Cleared(0), "a blast at the first rock's face should bring it down");
        for (int section = 1; section < MountainPass.Sections; section++)
            Require(!world.Pass.Cleared(section), $"section {section + 1} is out of the first blast's reach and should stand");
        var (valley, badlands) = MountainPass.Span(0);
        var left = world.Things.Where(thing => PassTerrain.Contains(thing.Pos) && thing.Pos.Y < valley && thing.Pos.Y > badlands).ToList();
        var deposits = left.Where(thing => thing.Kind == ThingKind.Stone).ToList();
        Require(deposits.Count == 2 && deposits.All(deposit => deposit.Small && deposit.Remaining == 21),
            $"the fallen rock should leave two small deposits of 21 stone, a third of an ordinary one's, but left {string.Join(", ", deposits.Select(deposit => deposit.Remaining))}");
        Require(left.Count(thing => thing.Kind == ThingKind.LooseStone) == 3, $"the fallen rock should leave three heaps of loose stone, but left {left.Count(thing => thing.Kind == ThingKind.LooseStone)}");
        Require(world.Explosives.Recent[^1].PassSections == 1, $"the blast should tell every window that the first rock alone came down, but it tells of sections {world.Explosives.Recent[^1].PassSections:b}");
        MountainPassSteps.WalkTrail(world, PassTerrain.ValleyEnd, PassTerrain.BadlandsEnd);
        float second = MountainPass.Span(1).Valley;
        Require(world.Player.Y < MountainPass.Span(0).Valley - 2 && world.Player.Y > second - .2f,
            $"the player should walk through the first gap and stop at the second rock, but they reached {world.Player}");
    }

    private static void CheckSeveralChargesJoinTheValleyAndTheBadlands(GameData data) {
        var world = EmptyWorld(data);
        MountainPassSteps.BlastOpen(world);
        MountainPassSteps.WalkTrail(world, PassTerrain.ValleyEnd, PassTerrain.BadlandsEnd);
        Require(world.Player.DistanceTo(PassTerrain.BadlandsEnd) < .3f && !world.Caves.Underground, $"the open pass should lead to the Badlands, but the player stands at {world.Player}");
        MountainPassSteps.WalkTrail(world, PassTerrain.BadlandsEnd + Vector2.Up * 3, PassTerrain.ValleyEnd);
        Require(world.Player.DistanceTo(PassTerrain.ValleyEnd) < .3f, $"the open pass should lead back to the valley, but the player stands at {world.Player}");
    }

    private static void CheckClearedSectionsComeBackFromASave(GameData data) {
        var world = EmptyWorld(data);
        string before = world.Serialize();
        SetOff(world, PutDownCharge(world, MountainPassSteps.Face(0)), PassTerrain.ValleyEnd + new Vector2(0, 8));
        string after = world.Serialize();
        world.Deserialize(before);
        Require(!world.Pass.Cleared(0), "the save made before the blast should have the first rock standing");
        world.Deserialize(after);
        Require(world.Pass.Cleared(0) && !world.Pass.Cleared(1), "the save made after the blast should have only the first rock down");
    }

    private static void CheckABlastElsewhereLeavesThePassClosed(GameData data) {
        var world = EmptyWorld(data);
        var away = PassTerrain.ValleyEnd + new Vector2(0, 7);
        Require(world.CanStand(away), "the valley floor seven metres from the trail's end should be open");
        SetOff(world, PutDownCharge(world, away), away + new Vector2(0, 9));
        for (int section = 0; section < MountainPass.Sections; section++)
            Require(!world.Pass.Cleared(section), "a blast out of reach of the rock should bring none of it down");
        Require(world.Explosives.Recent[^1].PassSections == 0, "a blast out of reach of the rock should tell of no fallen rock");
    }

    private static void CheckAWorkerCrossesTheOpenedPassToGatherInTheBadlands(GameData data) {
        var world = EmptyWorld(data);
        MountainPassSteps.BlastOpen(world);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, PassTerrain.ValleyEnd + new Vector2(0, 6)));
        var heap = world.Add(ThingKind.LooseStone, PassTerrain.BadlandsEnd + Vector2.Up * 6, 2);
        Require(BadlandsTerrain.Contains(heap.Pos) && world.CanStand(heap.Pos + Vector2.Down), $"the heap at {heap.Pos} should lie on open ground of the Badlands");
        var worker = AddWorker(world, chest.Pos + Vector2.One);
        world.Player = chest.Pos + new Vector2(3, 3);
        world.Assign(worker, heap);
        bool crossed = false;
        for (float waited = 0; waited < 240 && chest.Inventory["stone"] < 2; waited += Step) {
            SafeTick(world, Step);
            crossed |= BadlandsTerrain.Contains(worker.Pos) && !PassTerrain.Contains(worker.Pos);
        }
        Require(crossed, $"the worker should walk over the opened pass into the Badlands, but got as far as {worker.Pos}: {worker.Status}");
        // On the way back they also pick up loose stone the blasts left on the trail.
        Require(world.Find(heap.Id) == null && chest.Inventory["stone"] >= 2, $"the worker should carry the Badlands' stone back to the valley's chest, which holds {chest.Inventory["stone"]}: {worker.Status}");
    }

    private static void CheckAWorkerMinesTheStoneLeftOnThePass(GameData data) {
        var world = EmptyWorld(data);
        MountainPassSteps.BlastOpen(world);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, PassTerrain.ValleyEnd + new Vector2(0, 6)));
        var (valley, badlands) = MountainPass.Span(MountainPass.Sections - 1);
        var deposit = world.Things.First(thing => thing.Kind == ThingKind.Stone && thing.Small && thing.Pos.Y < valley && thing.Pos.Y > badlands);
        var worker = AddWorker(world, chest.Pos + Vector2.One);
        worker.Tool = "steel_pick";
        world.Player = chest.Pos + new Vector2(3, 3);
        world.Assign(worker, deposit);
        for (float waited = 0; waited < 240 && chest.Inventory["stone"] == 0; waited += Step) SafeTick(world, Step);
        Require(chest.Inventory["stone"] > 0 && deposit.Remaining < World.SmallStonePile,
            $"the worker should mine the small deposit on the far part of the pass and bring its stone to the chest, but the deposit holds {deposit.Remaining}: {worker.Status}");
    }
}
