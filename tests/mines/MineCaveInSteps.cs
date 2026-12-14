using System;
using ChopChopMeow;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class MineCaveInSteps {
    /// <summary>Lets a check exercise an unsafe face without depending on the host's random rolls.</summary>
    public static void SetCaveInRolls(World world, params float[] rolls) => world.Mines.CaveIns.Rolls = new CaveInRolls(rolls);

    public static Worker AddMinerWithTimber(World world, Thing mine, int timber) {
        var passage = new MinePassage(mine);
        TakeEverything(world, world.Add(ThingKind.Chest, passage.At(-3.5f, 2.5f)));
        var miner = AddWorker(world, passage.Door);
        miner.Tool = "steel_pick";
        Give(world, "wood", timber);
        Require(world.Mines.Supply(mine, "wood", timber) == timber, "the crew must have timber in Supply");
        world.SetDuty(miner, mine, JobKind.Mine, true);
        return miner;
    }

    private sealed class CaveInRolls(float[] rolls) : Random {
        private int next;

        public override float NextSingle() => next < rolls.Length ? rolls[next++] : .99f;
    }
}
