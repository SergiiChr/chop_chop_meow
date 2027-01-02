using ChopChopMeow;
using Godot;
using static Checks;
using static GatheringSteps;
using static SetupSteps;
using static WorldSteps;

internal static class HeavyCarryChecks {
    public static void Run(GameData data) {
        Test(CheckSharedStrengthAddsUp);
        Test(CheckOnePlayerFellsAnAdultTreeCutsItsTrunkAndSplitsALog, data);
        Test(CheckFinalCutWaitsForRoomToLiftTheLogs, data);
        Test(CheckSaveKeepsTheFallenTrunkAndPartlySplitLogs, data);
        Test(CheckWorkersCarryALogCutFromATrunk, data);
        Test(CheckOneWorkerCannotLiftTheSteelBeam, data);
        Test(CheckTheCarriersGripTheSteelBeamBeforeLiftingAndReleaseItAfterLowering, data);
        Test(CheckTwoWorkersCarryASteelBeamAroundAnObstacle, data);
        Test(CheckPlayerCanTakeOverAndTheWorkerResumes, data);
        Test(CheckAWorldReloadLeavesOneGroundedLoad, data);
        Test(CheckReturningPlayerCanCancelTheirWorkersCarry, data);
    }

    private static void CheckSharedStrengthAddsUp() {
        Require(!Strength.Meets(2, [Strength.Ordinary]), "one ordinary person cannot lift a Log or Steel beam");
        Require(Strength.Meets(2, [Strength.Ordinary, Strength.Ordinary]), "two ordinary people can lift the heavy load together");
        Require(Strength.Meets(2, [new Strength(2)]), "one person with twice the Strength can lift the heavy load alone");
        Require(!Strength.Meets(3, [Strength.Ordinary, Strength.Ordinary]), "a cart with more resistance than its pushers can handle stays still");
    }

    private static void CheckOnePlayerFellsAnAdultTreeCutsItsTrunkAndSplitsALog(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "steel_axe");
        int wood = world.Backpack["wood"];
        var tree = world.Add(ThingKind.Tree, Terrain.Spawn + new Vector2(2, 0), 42);
        HoldGather(world, tree, 18);
        var trunks = world.ThingsOf(ThingKind.FallenTrunk);
        var logs = world.ThingsOf(ThingKind.Log);
        Require(trunks.Count == 1 && logs.Count == 0 && world.Backpack["wood"] == wood, "felling should leave one fallen trunk with no Logs or backpack Wood yet");
        var trunk = trunks[0];
        Require(!world.HeavyCarry.Start(trunk, tree.Pos, false), "the trunk cannot be ordered carried before it is cut into Logs");
        HoldGather(world, trunk, 6);
        Require(world.Find(trunk.Id) == null && logs.Count == 2 && world.Backpack["wood"] == wood, "cutting the trunk leaves two separate Logs on the ground");
        Require(logs[0].Pos.DistanceTo(logs[1].Pos) > 2.8f && logs[0].OfTree == tree.Id && logs[1].OfTree == tree.Id,
            "two individually selectable Logs should lie apart along the cut trunk");
        var other = logs[1];
        HoldGather(world, logs[0], 6);
        Require(logs.Count == 1 && logs[0] == other && world.Backpack["wood"] == wood + 21, "one player splits one Log into ordinary Wood at its spot");
        HoldGather(world, other, 6);
        Require(logs.Count == 0 && world.Backpack["wood"] == wood + 42, "both Logs together should yield the full Wood from the tree");
    }

    private static void CheckFinalCutWaitsForRoomToLiftTheLogs(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "steel_axe");
        var tree = world.Add(ThingKind.Tree, Terrain.Spawn + new Vector2(2, 0), 42);
        HoldGather(world, tree, 18);
        var trunk = world.ThingsOf(ThingKind.FallenTrunk)[0];
        UntilTreesLie(world);
        for (int i = 0; i < 2; i++) {
            world.Player = trunk.Pos + Vector2.Right;
            world.Gather(trunk, data.GatherSeconds);
        }
        var blocker = world.Add(ThingKind.Chest, trunk.Pos);
        AddWorker(world, trunk.Pos + Vector2.Left * 2);
        AddWorker(world, trunk.Pos + Vector2.Right * 2);
        HoldGather(world, trunk, 6);
        Require(world.Find(trunk.Id) == trunk && trunk.Progress == 2 && trunk.Remaining == 42 && world.ThingsOf(ThingKind.Log).Count == 0,
            "a chest in the carriers' standing room should leave both cuts and all the Wood in the fallen trunk");
        Require(world.GatherBlock(trunk)?.Contains("clear ground", System.StringComparison.OrdinalIgnoreCase) == true,
            "the player should be told why the final cut is blocked");
        world.Deserialize(world.Serialize());
        var savedTrunk = world.Find(trunk.Id)!;
        Require(savedTrunk.Progress == 2 && savedTrunk.Remaining == 42, "the blocked cut should still be ready to finish after loading");
        Require(world.Construction.Dismantle(world.Find(blocker.Id)!), "the player should be able to clear the obstruction");
        HoldGather(world, savedTrunk, 6);
        var logs = world.ThingsOf(ThingKind.Log);
        Require(logs.Count == 2 && logs[0].Remaining + logs[1].Remaining == 42, "clearing ground should let the same cut finish without losing Wood");
        var log = logs[0];
        Require(world.HeavyCarry.Start(log, log.Pos + Vector2.Down * 3, false), "the newly cut Log should have room for both carriers");
        world.HeavyCarry.Stop(log.Id);
        var other = logs[1];
        Require(world.HeavyCarry.Start(other, other.Pos + Vector2.Down * 3, false), "the other Log should have room for both carriers too");
    }

    private static void CheckSaveKeepsTheFallenTrunkAndPartlySplitLogs(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "steel_axe");
        var tree = world.Add(ThingKind.Tree, Terrain.Spawn + new Vector2(2, 0), 42);
        HoldGather(world, tree, 18);
        var trunk = world.ThingsOf(ThingKind.FallenTrunk)[0];
        HoldGather(world, trunk, 1.2f);
        string partlyCut = world.Serialize();
        HoldGather(world, trunk, 6);
        world.Deserialize(partlyCut);
        var restored = world.ThingsOf(ThingKind.FallenTrunk);
        Require(restored.Count == 1 && restored[0].Pos == trunk.Pos && restored[0].Rotation == trunk.Rotation
            && restored[0].Remaining == 42 && restored[0].Progress == 1 && world.ThingsOf(ThingKind.Log).Count == 0,
            "loading before the final stroke keeps the trunk where it fell and the cut already made");
        HoldGather(world, restored[0], 6);
        var first = world.ThingsOf(ThingKind.Log)[0];
        HoldGather(world, first, 1.2f);
        string partlySplit = world.Serialize();
        HoldGather(world, first, 6);
        world.Deserialize(partlySplit);
        var saved = world.ThingsOf(ThingKind.Log);
        Require(world.ThingsOf(ThingKind.FallenTrunk).Count == 0 && saved.Count == 2 && saved[0].Id == first.Id
            && saved[0].Remaining == 13 && saved[1].Remaining == 21 && world.Backpack["wood"] == 8,
            "loading after the cut keeps both Logs with only the unsplit Wood still in them");
    }

    private static void CheckWorkersCarryALogCutFromATrunk(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "steel_axe");
        var tree = world.Add(ThingKind.Tree, Terrain.Spawn + new Vector2(2, 0), 4);
        HoldGather(world, tree, 5);
        HoldGather(world, world.ThingsOf(ThingKind.FallenTrunk)[0], 6);
        var log = world.ThingsOf(ThingKind.Log)[0];
        var start = log.Pos;
        var destination = start + Vector2.Down * 3;
        AddWorker(world, start + Vector2.Left * 2);
        Require(!world.HeavyCarry.Start(log, destination, false), "one ordinary worker cannot lift the whole Log alone");
        AddWorker(world, start + Vector2.Right * 2);
        Require(world.HeavyCarry.Start(log, destination, false), "two workers should be able to lift a Log cut from a trunk");
        Require(world.GatherBlock(log) != null, "splitting waits while the Log is reserved by its carriers");
        Work(world, 15, () => log.HeavyOrderBy == 0);
        Require(log.Pos.DistanceTo(destination) < .08f && log.Id == world.ThingsOf(ThingKind.Log)[0].Id,
            "the two workers should set the same Log down at its destination");
        HoldGather(world, log, 5);
        Require(world.Find(log.Id) == null && world.Backpack["wood"] == 4, "one player can split the Log where the pair sets it down");
    }

    private static void CheckOneWorkerCannotLiftTheSteelBeam(GameData data) {
        var (world, load, first, second) = HeavyCarrySteps.BeamAndWorkers(data);
        world.Fire(second);
        Require(!world.HeavyCarry.Start(load, load.Pos + Vector2.Down * 3, withPlayer: false), "one worker cannot carry a Steel beam alone");
        Require(load.HeavyOrderBy == 0 && first.HeavyCarryId == 0, "refusing an understaffed lift must leave the worker and beam available");
    }

    private static void CheckTheCarriersGripTheSteelBeamBeforeLiftingAndReleaseItAfterLowering(GameData data) {
        var (world, beam, _, _) = HeavyCarrySteps.BeamAndWorkers(data);
        var model = new HeavyCarryProp(beam.Kind);
        try {
            const float dt = 1f / 60;
            var start = beam.Pos;
            model.Place(world, beam, true, dt);
            Require(world.HeavyCarry.Start(beam, start + Vector2.Down * 3, withPlayer: false), "The two workers should approach the Steel beam.");
            bool reaching = false, lifting = false, carried = false, releasing = false;
            for (int frame = 0; frame < 240; frame++) {
                float before = model.Grasp;
                world.Tick(dt);
                model.Place(world, beam, true, dt);
                Require(Mathf.Abs(before - model.Grasp) < .11f, "The carriers should ease into and out of their crouch.");
                if (model.Lift > 0) Require(model.Grasp == 1, "Both carriers should stay in contact while the Steel beam is off the ground.");
                if (beam.HeavyCarried && model.Grasp is > 0 and < 1) {
                    reaching = true;
                    Require(model.Center.IsEqualApprox(start), "The Steel beam must stay put until the carriers take hold.");
                }
                lifting |= model.Lift is > 0 and < 1;
                carried |= model.Lift == 1;
                releasing |= !beam.HeavyCarried && model.Grasp is > 0 and < 1;
            }
            Require(reaching && lifting && carried && releasing && model.Grasp == 0, "The carriers must take hold, lift, lower and let go.");
        } finally { model.Root.Free(); }
    }

    private static void CheckTwoWorkersCarryASteelBeamAroundAnObstacle(GameData data) {
        var (world, load, first, second) = HeavyCarrySteps.BeamAndWorkers(data);
        Vector2 start = load.Pos;
        Vector2 destination = start + Vector2.Down * 7;
        var obstacle = world.Add(ThingKind.Hut, start + Vector2.Down * 3.5f);
        Require(world.HeavyCarry.Start(load, destination, withPlayer: false), "two workers should accept a request to carry a Steel beam");
        bool lifted = false, detoured = false, clear = true;
        for (int i = 0; i < 650 && load.HeavyOrderBy != 0; i++) {
            world.Tick(.05f);
            if (!load.HeavyCarried) continue;
            lifted = true;
            detoured |= Mathf.Abs(load.Pos.X - start.X) > 1.6f;
            clear &= first.Pos.DistanceTo(obstacle.Pos) > 1.55f && second.Pos.DistanceTo(obstacle.Pos) > 1.55f && load.Pos.DistanceTo(obstacle.Pos) > 1.55f;
        }
        Require(lifted && detoured && clear, "the crew must carry the beam in one piece around the hut with both people clear");
        Require(load.Pos.DistanceTo(destination) < .08f && first.HeavyCarryId == 0 && second.HeavyCarryId == 0,
            $"the crew must set down the same beam at its destination, still at {load.Pos}, {first.Status}, {second.Status}");
    }

    private static void CheckPlayerCanTakeOverAndTheWorkerResumes(GameData data) {
        var (world, load, _, _) = HeavyCarrySteps.BeamAndWorkers(data);
        Vector2 destination = load.Pos + Vector2.Down * 8;
        world.Player = load.Pos + Vector2.Left * 2;
        Require(world.HeavyCarry.Start(load, destination, withPlayer: true), "the player can take one end with a worker");
        Work(world, 6, () => load.HeavyCarried);
        Vector2 before = load.Pos;
        for (int i = 0; i < 10; i++) { world.HeavyCarry.Steer(Vector2.Up); world.Tick(.05f); }
        Require(load.Pos.Y < before.Y - .4f, "movement keys must override the worker's intended direction at once");
        var released = load.Pos;
        world.HeavyCarry.Steer(Vector2.Zero);
        for (int i = 0; i < 4; i++) world.Tick(.1f);
        Require(load.Pos == released, "the crew must wait for half a second when the player releases the controls");
        Work(world, 3, () => load.Pos.Y > released.Y + .4f);
        Require(load.Pos.Y > released.Y + .4f, "the worker should resume towards the destination after half a second");
        world.HeavyCarry.Stop(load.Id);
        Require(!load.HeavyCarried && world.Me.HeavyCarryId == 0, "setting down should free the worker and the player");
    }

    private static void CheckAWorldReloadLeavesOneGroundedLoad(GameData data) {
        var (world, load, _, _) = HeavyCarrySteps.BeamAndWorkers(data);
        Require(world.HeavyCarry.Start(load, load.Pos + Vector2.Down * 8, withPlayer: false), "start a carry before saving");
        Work(world, 5, () => load.HeavyCarried);
        world.Tick(.2f);
        Require(load.HeavyCarried, "save while the workers are still carrying the Steel beam");
        var reopened = new World(data, generate: false);
        reopened.Deserialize(world.Serialize());
        var saved = reopened.ThingsOf(ThingKind.SteelBeam);
        Require(saved.Count == 1 && saved[0].Id == load.Id && saved[0].Pos == load.Pos && !saved[0].HeavyCarried && saved[0].HeavyOrderBy == 0,
            "loading keeps one grounded beam where the crew last held it");
    }
    private static void CheckReturningPlayerCanCancelTheirWorkersCarry(GameData data) {
        var (world, load, first, second) = HeavyCarrySteps.BeamAndWorkers(data);
        var guest = world.Arrive("woodcutter", 2);
        world.As(guest, () => world.MoveTo(load.Pos));
        Require(world.As(guest, () => world.HeavyCarry.Start(load, load.Pos + Vector2.Down * 7, withPlayer: false)), "a guest can send two workers to carry a beam");
        world.Depart(guest.Id);
        Require(load.HeavyOrderBy != 0 && first.HeavyCarryId == load.Id && second.HeavyCarryId == load.Id, "workers can finish an order while the player is away");
        var back = world.Arrive("woodcutter", 8);
        Require(load.HeavyOrderBy == back.Id, "the same player's new connection should own the carry order");
        world.As(back, () => world.HeavyCarry.Stop(load.Id));
        Require(load.HeavyOrderBy == 0 && first.HeavyCarryId == 0 && second.HeavyCarryId == 0, "the returning player can cancel the carry");
    }
}
