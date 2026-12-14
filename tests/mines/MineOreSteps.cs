using System.Text.Json.Nodes;
using ChopChopMeow;
using static Checks;
using static SetupSteps;

/// <summary>Hands-on work at a face and the ore it uncovers.</summary>
internal static class MineOreSteps {
    public static void ExcavateAndCollectStone(World world, Thing mine, int layers) {
        while (mine.MineExcavated < layers) {
            ExcavateLayer(world, mine);
            world.Player = Mines.Door(mine);
            Require(world.Transfer(mine.Output!, world.Backpack, "stone", 1) == 1, "stone must be takeable at the entrance");
            Drop(world, "stone");
        }
    }

    /// <summary>A copy brought forward to the current version, with the milestone absent as in a mine dug before safety settings.</summary>
    public static string CopyMineSaveBeforeSafety(World world) {
        var copy = JsonNode.Parse(world.Serialize())!.AsObject();
        var milestones = copy["Milestones"]!.AsArray();
        int before = milestones.Count;
        for (int i = milestones.Count - 1; i >= 0; i--)
            if (milestones[i]!.GetValue<string>() == "mine_timber_limit") milestones.RemoveAt(i);
        Require(milestones.Count == before - 1, "remove the timber-limit milestone to represent the earlier save");
        return copy.ToJsonString(GameData.Json);
    }

    public static Thing OpenIronMine(World world) {
        var cliff = Cliff.Of(ThingKind.Iron);
        var mine = world.Add(ThingKind.Mine, cliff.MineSpot);
        OpenMine(mine);
        world.Player = Mines.Door(mine);
        return mine;
    }

    public static void ExcavateLayer(World world, Thing mine) {
        int depth = mine.MineExcavated;
        WorkMineFace(world, mine);
        Require(mine.MineExcavated == depth + 1, "one pickaxe stroke at the mine face must excavate another layer");
    }

    public static void WorkMineFace(World world, Thing mine) {
        var passage = new MinePassage(mine);
        world.Player = passage.At(passage.OpenLength - MinePassage.StandBack);
        Require(world.CanStand(world.Player), $"the passage must be walkable up to its face at {passage.OpenLength} m");
        world.ResetGather();
        world.Gather(mine, 2);
    }

    public static int WorkOreToExhaustion(World world, Thing mine, Thing deposit) {
        var passage = new MinePassage(mine);
        world.Player = passage.At(passage.Depth(deposit.Pos));
        string item = World.ResourceItem(deposit);
        int taken = 0;
        while (deposit.Remaining > 0) {
            world.ResetGather();
            int before = deposit.Remaining;
            world.Gather(deposit, world.Data.GatherSeconds);
            int got = Drop(world, item);
            Require(got > 0 && got == before - deposit.Remaining, $"the backpack must receive all {item} that leaves the deposit");
            taken += got;
        }
        return taken;
    }
}
