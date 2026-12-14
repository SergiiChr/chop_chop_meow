using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class AutomatonHeavyCarryChecks {
    internal static void Run(GameData data) {
        Test(CheckTheAutomatonCarriesOneCastSteelBeamFromTheMold, data);
        Test(CheckTheAutomatonCarriesOneCutLogAndSetsItDownOnLoad, data);
        Test(CheckTheAutomatonTurnsWithTheLoadToReachAnOffAxisDestination, data);
        Test(CheckTheAutomatonStopsWhenAPathClosesOrItsSuppliesRunOut, data);
    }

    private static void CheckTheAutomatonCarriesOneCastSteelBeamFromTheMold(GameData data) {
        var world = EmptyWorld(data);
        var furnace = IndustrialCokeFurnaceSteps.Furnace(world, CastingOutcome.Sound);
        IndustrialCokeFurnaceSteps.StockFurnace(world, furnace);
        IndustrialCokeFurnaceSteps.Start(world, furnace, CastingAction.Refill);
        IndustrialCokeFurnaceSteps.ReachPour(world, furnace);
        IndustrialCokeFurnaceSteps.Start(world, furnace, CastingAction.Pour);
        IndustrialCokeFurnaceSteps.FinishPour(world, furnace);
        var beam = world.ThingsOf(ThingKind.SteelBeam)[0];
        var start = beam.Pos;
        var destination = start + Vector2.Down * 5;
        var actor = AutomatonHeavyCarrySteps.StockedAutomaton(world, start + Vector2.Down * 2.4f);
        world.Player = actor.Pos + Vector2.Right * 2;
        Require(world.AutomatonHeavyCarry.Start(actor, beam, destination), "One Automaton should accept the cast beam straight from its mold.");
        SafeTick(world, 8, until: () => beam.HeavyCarried && beam.Pos.DistanceTo(start) > 1);
        Require(beam.HeavyCarried && beam.Pos.DistanceTo(start) > 1 && world.Workers.Count == 0,
            "One Automaton should move the actual cast beam without a worker.");
        SafeTick(world, 8, until: () => beam.HeavyOrderBy == 0);
        Require(beam.Pos.DistanceTo(destination) < .04f && !beam.HeavyCarried && world.Find(beam.Id) == beam,
            "The same beam should lie at the selected point after the carry.");
        Require(actor.Automaton!.Engine.CoalLeft is > 0 and < 1 && actor.Automaton.Engine.WaterLeft == actor.Automaton.Engine.CoalLeft
            && world.Automatons.Condition(actor) < 1, "The carry should use Coal, water and condition.");
    }

    private static void CheckTheAutomatonCarriesOneCutLogAndSetsItDownOnLoad(GameData data) {
        var world = EmptyWorld(data);
        var log = AutomatonHeavyCarrySteps.CutLog(world);
        var start = log.Pos;
        var across = Vector2.FromAngle(log.Rotation).Orthogonal();
        var actor = AutomatonHeavyCarrySteps.StockedAutomaton(world, start - across * 2.4f);
        world.Player = actor.Pos + Vector2.FromAngle(log.Rotation) * 2;
        Require(world.AutomatonHeavyCarry.Start(actor, log, start + across * 6),
            "One Automaton should accept a Log cut from a fallen trunk.");
        Require(world.GatherBlock(log) != null && !world.HeavyCarry.Start(log, start + across * 4, false),
            "A reserved Log cannot be split or assigned to another carry.");
        SafeTick(world, 8, until: () => log.HeavyCarried && log.Pos.DistanceTo(start) > 1);
        Require(log.HeavyCarried && log.Pos.DistanceTo(start) > 1, "The Automaton should carry this Log on its own.");
        var savedAt = log.Pos;
        double condition = world.Automatons.Condition(actor);
        world.Deserialize(world.Serialize());
        var restored = world.Find(log.Id)!;
        var restoredActor = world.Find(actor.Id)!;
        Require(restored.Pos == savedAt && !restored.HeavyCarried && restored.HeavyOrderBy == 0
            && world.Automatons.Condition(restoredActor) == condition,
            "Loading should leave the same Log on the ground, the Automaton free and the work already charged.");
        world.Player = restoredActor.Pos + Vector2.FromAngle(restored.Rotation) * 2;
        Require(world.AutomatonHeavyCarry.Start(restoredActor, restored, start + across * 6),
            "The freed Automaton should be able to take another order for the same Log.");
        world.HeavyCarry.Stop(restored.Id);
        Require(restored.HeavyOrderBy == 0 && !restored.HeavyCarried && restored.Pos == savedAt,
            "Canceling the carry should release both the Log and the Automaton.");
    }

    private static void CheckTheAutomatonTurnsWithTheLoadToReachAnOffAxisDestination(GameData data) {
        var world = EmptyWorld(data);
        var start = new Vector2(26, 26);
        var beam = world.Add(ThingKind.SteelBeam, start, 1);
        var actor = AutomatonHeavyCarrySteps.StockedAutomaton(world, start + Vector2.Up * 1.2f);
        world.Player = actor.Pos + Vector2.Left * 2;
        var destination = start + new Vector2(4, 3);
        Require(world.AutomatonHeavyCarry.Start(actor, beam, destination), "The open clearing should leave room to turn the whole beam.");
        SafeTick(world, 12, until: () => beam.HeavyOrderBy == 0);
        Require(beam.Pos.DistanceTo(destination) < .04f && Mathf.Abs(Mathf.Sin(beam.Rotation)) > .5f
            && !beam.HeavyCarried && world.Workers.Count == 0,
            "The Automaton should turn the beam with its tracks and set it down at the off-axis destination.");
    }

    private static void CheckTheAutomatonStopsWhenAPathClosesOrItsSuppliesRunOut(GameData data) {
        var world = EmptyWorld(data);
        var start = new Vector2(26, 26);
        var beam = world.Add(ThingKind.SteelBeam, start, 1);
        var actor = AutomatonHeavyCarrySteps.StockedAutomaton(world, start + Vector2.Up * 2.4f);
        world.Player = actor.Pos + Vector2.Right * 2;
        var destination = start + Vector2.Down * 5;
        Require(world.AutomatonHeavyCarry.Start(actor, beam, destination), "The way should initially be clear.");
        SafeTick(world, 8, until: () => beam.HeavyCarried && beam.Pos.Y > start.Y + .5f);
        Require(beam.HeavyCarried && beam.Pos.Y > start.Y + .5f, "The beam should start along the accepted route.");
        var chest = world.Add(ThingKind.Chest, start + new Vector2(1.48f, 3));
        SafeTick(world, 8, until: () => beam.HeavyOrderBy == 0);
        Require(!beam.HeavyCarried && beam.Pos.Y < chest.Pos.Y - .35f && beam.Pos.Y > start.Y + .5f,
            "A chest touching only the projecting end should stop the carry and leave the beam before it.");
        world.Player = chest.Pos;
        Require(world.Construction.Dismantle(chest), "Opening the path should remove the blocking chest.");
        var engine = actor.Automaton!.Engine;
        float spend = (float)(30 * (engine.WaterLeft + actor.Automaton.Supplies[Water.Liquid]) - .4);
        world.Automatons.RunActivity(actor, spend);
        world.Player = actor.Pos + Vector2.Right * 2;
        var before = beam.Pos;
        Require(world.AutomatonHeavyCarry.Start(actor, beam, destination), "The player can order the rest of the clear route.");
        SafeTick(world, 8, until: () => beam.HeavyOrderBy == 0);
        Require(!beam.HeavyCarried && beam.Pos.DistanceTo(before) < .6f && engine.WaterLeft < .00001,
            "Running out of water should set the beam down at the last powered position.");
    }
}
