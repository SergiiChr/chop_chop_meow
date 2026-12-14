using ChopChopMeow;
using static AutomatonHeavyCarrySteps;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class AutomatonExcavationSteps {
    internal static (World World, Thing Mine, Thing Actor) SetUpExcavation(GameData data) {
        var world = FundedWorld(data);
        var cliff = Cliff.Of(ThingKind.Iron);
        var mine = world.Add(ThingKind.Mine, cliff.MineSpot);
        OpenMine(mine);
        var passage = new MinePassage(mine);
        var actor = StockedAutomaton(world, passage.At(-3, -.65f));
        world.Player = passage.At(-4.5f, -.65f);
        return (world, mine, actor);
    }

    internal static void SendToMineFace(World world, Thing actor, Thing mine) {
        world.AutomatonExcavation.Start(actor, mine);
        Require(actor.Automaton?.Excavation?.Stage == ExcavationStage.Approach, "The order should start outside the mouth.");
        Require(mine.MineExcavated == 0, "Ordering work should leave the rock face intact.");
        SafeTick(world, 8, step: .05f, until: () => actor.Automaton?.Excavation?.Stage == ExcavationStage.Working);
        Require(actor.Automaton?.Excavation?.Stage == ExcavationStage.Working && new MinePassage(mine).AtFace(actor.Pos),
            "The Automaton should drive through the mouth and start working at the real rock face.");
    }
}
