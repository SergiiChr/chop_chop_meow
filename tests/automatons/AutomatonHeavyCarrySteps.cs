using ChopChopMeow;
using Godot;
using static Checks;
using static GatheringSteps;
using static SetupSteps;
using static WorldSteps;

internal static class AutomatonHeavyCarrySteps {
    internal static Thing StockedAutomaton(World world, Vector2 at) {
        var actor = world.Add(ThingKind.Automaton, at);
        actor.Automaton!.Supplies.Add(SteamEngineSlot.Coal, 2);
        actor.Automaton.Supplies.Add(Water.Liquid, 1);
        return actor;
    }

    internal static Thing CutLog(World world) {
        Give(world, "steel_axe");
        var tree = world.Add(ThingKind.Tree, Terrain.Spawn + new Vector2(2, 0), 4);
        HoldGather(world, tree, 5);
        HoldGather(world, world.ThingsOf(ThingKind.FallenTrunk)[0], 6);
        var logs = world.ThingsOf(ThingKind.Log);
        Require(logs.Count == 1, "Cutting the fallen trunk should leave one intact Log.");
        return logs[0];
    }
}
