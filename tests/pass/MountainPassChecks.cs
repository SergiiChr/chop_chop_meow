using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static ExplosiveSteps;
using static WorldSteps;

/// <summary>Blasting a way over the hills between the valley and the Badlands.</summary>
public static class MountainPassChecks {
    public static void Run(GameData data) {
        Test(CheckRockClosesThePassInANewWorld, data);
        Test(CheckOneBlastBringsDownOnlyTheSectionItReaches, data);
        Test(CheckSeveralChargesJoinTheValleyAndTheBadlands, data);
        Test(CheckClearedSectionsComeBackFromASave, data);
        Test(CheckABlastElsewhereLeavesThePassClosed, data);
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
        Require(deposits.Count == 2 && deposits.All(deposit => deposit.Small && deposit.Remaining == World.StonePile / 3),
            $"the fallen rock should leave two small deposits of a third of an ordinary one's stone, but left {string.Join(", ", deposits.Select(deposit => deposit.Remaining))}");
        Require(left.Count(thing => thing.Kind == ThingKind.LooseStone) == 3, $"the fallen rock should leave three heaps of loose stone, but left {left.Count(thing => thing.Kind == ThingKind.LooseStone)}");
        Require(world.Explosives.Recent[^1].PassSections == 1, $"the blast should tell every window that the first rock alone came down, but it tells of sections {world.Explosives.Recent[^1].PassSections:b}");
        MountainPassSteps.WalkTrail(world, PassTerrain.ValleyEnd, PassTerrain.BadlandsEnd);
        float second = MountainPass.Span(1).Valley;
        Require(world.Player.Y < MountainPass.Span(0).Valley - 2 && world.Player.Y > second - .2f,
            $"the player should walk through the first gap and stop at the second rock, but they reached {world.Player}");
    }

    private static void CheckSeveralChargesJoinTheValleyAndTheBadlands(GameData data) {
        var world = EmptyWorld(data);
        for (int section = 0; section < MountainPass.Sections; section++) {
            Require(!world.Pass.Open, $"the pass should still be closed with {section} charges used");
            MountainPassSteps.WalkTrail(world, PassTerrain.ValleyEnd, MountainPassSteps.Face(section));
            Require(world.Player.DistanceTo(MountainPassSteps.Face(section)) < .3f, $"the player should reach rock {section + 1} through the gaps, but stands at {world.Player}");
            SetOff(world, PutDownCharge(world, MountainPassSteps.Face(section)), PassTerrain.ValleyEnd + new Vector2(0, 8));
        }
        Require(world.Pass.Open, $"{MountainPass.Sections} charges, one at each rock, should open the pass");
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
}
