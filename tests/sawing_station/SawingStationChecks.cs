using ChopChopMeow;
using Godot;
using static Checks;
using static SawingStationSteps;
using static SetupSteps;
using static WorldSteps;

internal static class SawingStationChecks {
    private static readonly Vector2 Clearing = Terrain.Spawn + new Vector2(1, -4);

    internal static void Run(GameData data) {
        Test(CheckTheLastStrokeLeavesBoardsOnTheFrameBeforeTheySlideOff);
        Test(CheckTheCarriedLogSettlesOntoTheRollers);
        Test(CheckSawingStationKeepsBothEndsAndDeliveryOpen, data);
        Test(CheckWorkshopApronCannotOverlapTheLogDeliveryArea, data);
        Test(CheckThePreviewPlanStaysOnTheHotbarAfterLoading, data);
        Test(CheckCanceledStationDeliveryReleasesTheLogAndFrame, data);
        Test(CheckCrewDeliversAWholeLogAndBothWorkersSaw, data);
        Test(CheckTwoPlayersSawFromOppositeEnds, data);
        Test(CheckTakingTheJointSawPausesWorkAtAnAdjacentAnvil, data);
        Test(CheckLiftingACollapsedPlayerLetsGoOfTheJointSaw, data);
        Test(CheckAnInterruptedJointCutSurvivesLoading, data);
        Test(d => SawingThroughput.Compare(d, Clearing), data);
    }

    private static void CheckTheCarriedLogSettlesOntoTheRollers() {
        var frame = new SawingStationProp();
        try {
            frame.Step(default, 0, false);
            var loaded = new SawingState(21, 20, 0, 0, 0, false);
            var before = new Vector3(2.05f, .89f, 0);
            for (int i = 0; i < 60; i++) {
                frame.Step(loaded, 1f / 60, true);
                var center = WoodOnFrame(frame, boards: false);
                Require(center != null && before.DistanceTo(center.Value) < .10f, $"the Log should move continuously from both hands to the frame, got {before} to {center}");
                before = center!.Value;
            }
            Require(before.DistanceTo(new Vector3(0, .91f, 0)) < .02f, "the Log should rest in the cradle");
            frame.Step(default, 0, false);
            frame.Step(loaded, 0, false);
            Require(WoodOnFrame(frame, boards: false) == before, "seeing the loaded station again should show the mounted Log without replaying delivery");
        } finally { frame.Root.Free(); }
    }

    private static void CheckTheLastStrokeLeavesBoardsOnTheFrameBeforeTheySlideOff() {
        var frame = new SawingStationProp();
        try {
            frame.Step(new SawingState(21, 20, 1.78f, -1, -2, true), 0, false);
            frame.Step(default, 1f / 60, true);
            var start = WoodOnFrame(frame, boards: true);
            Require(start is Vector3 { Y: > .75f } && Mathf.Abs(start.Value.X) < .1f, "the boards must start where the Log was cut");
            frame.Step(default, 0, true);
            Require(WoodOnFrame(frame, boards: true) == start, "pausing should freeze the boards");
            frame.Step(default, .5f, true);
            Require(WoodOnFrame(frame, boards: true) is Vector3 { X: < -.6f and > -2.05f, Y: > 0 }, "the boards should travel from the frame to the pickup spot");
            frame.Step(default, 1, true);
            Require(WoodOnFrame(frame, boards: true) == null, "only the loose stack should remain after landing");
            Require(ModelSteps.Triangles(frame.Root) <= 2500, "the loaded Sawing station must fit the station triangle budget");
            frame.Step(new SawingState(21, 20, 1.78f, 0, 0, false), 0, false);
            frame.Step(default, 0, false);
            Require(WoodOnFrame(frame, boards: true) == null, "coming back to an empty station should not replay an unseen cut");
        } finally { frame.Root.Free(); }
    }

    private static void CheckSawingStationKeepsBothEndsAndDeliveryOpen(GameData data) {
        for (int turn = 0; turn < 4; turn++) {
            var world = EmptyWorld(data);
            float rotation = turn * (Mathf.Pi / 2);
            var firstEnd = Clearing + (Vector2.Up * 1.98f).Rotated(rotation);
            var delivery = Clearing + (Vector2.Right * 2.05f).Rotated(rotation);
            var blocker = world.Add(ThingKind.Chest, firstEnd);
            world.SawingStation.Preview = true;
            world.Player = Clearing + Vector2.Left * 3;
            Require(world.Construction.Build(ThingKind.SawingStation, Clearing, rotation) == null, "a chest at an end should prevent placing the plan");
            world.Player = blocker.Pos;
            Require(world.Construction.Dismantle(blocker), "the chest should come down");
            var station = PlaceSawingStation(world, Clearing, rotation);
            Require(world.CanStandDry(firstEnd) && world.CanStandDry(Clearing * 2 - firstEnd) && world.CanStandDry(delivery),
                "both standing spots and the delivery area should be reachable beside the built frame");
            for (int side = -1; side <= 1; side += 2) {
                var grip = station.ToWorld(new Vector2(-.30f, side * 1.63f));
                Require(!world.CanStand(grip), "walking away after a cut must take people around the parked saw handles");
                var outwards = (Vector2.Down * (side * .08f)).Rotated(rotation);
                Require(world.Slide(grip, outwards).IsEqualApprox(grip + outwards), "a player loaded inside a handle must be able to step out");
            }
            Give(world, "wood", 20);
            var output = station.ToWorld(SawingStation.OutputOffset);
            Require(world.Construction.PlacementBlock(ThingKind.Chest, firstEnd) != null &&
                world.Construction.PlacementBlock(ThingKind.Chest, delivery) != null &&
                world.Construction.PlacementBlock(ThingKind.Chest, output) != null,
                "another building should leave room for the operators, carriers and planks");
            Require(station.Rotation == rotation, "the placed station should keep the chosen quarter turn");
        }
    }

    private static void CheckWorkshopApronCannotOverlapTheLogDeliveryArea(GameData data) {
        var world = EmptyWorld(data);
        world.Add(ThingKind.Workshop, Clearing + new Vector2(4, -10));
        world.SawingStation.Preview = true;
        world.Player = Clearing + Vector2.Left * 3;
        Require(world.Construction.PlacementBlock(ThingKind.SawingStation, Clearing) == "Leave the Workshop and its exit clear.",
            "the station should keep the delivery area clear of the Workshop checkout apron");
    }

    private static void CheckThePreviewPlanStaysOnTheHotbarAfterLoading(GameData data) {
        var world = EmptyWorld(data);
        world.SawingStation.Preview = true;
        world.SetHotbar(7, ThingKind.SawingStation.Id());
        string save = world.Serialize();
        world.SetHotbar(7, "");
        world.SawingStation.Preview = false;
        world.Deserialize(save);
        Require(world.HotbarItem(7) == "sawing_station" && world.MapDiscovery.Of("sawing_station") == MapState.Undiscovered,
            "loading with the preview off should retain the plan assignment and keep it out of the Recipe map");
        string savedWithPreviewOff = world.Serialize();
        world.SawingStation.Preview = true;
        world.Deserialize(savedWithPreviewOff);
        Require(world.HotbarItem(7) == "sawing_station" && world.MapDiscovery.Of("sawing_station") == MapState.NotMade,
            "enabling the preview again should restore the saved plan and its Recipe map entry");
    }

    private static void CheckCanceledStationDeliveryReleasesTheLogAndFrame(GameData data) {
        var world = EmptyWorld(data);
        var station = PlaceSawingStation(world, Clearing);
        var at = Clearing + Vector2.Right * 5;
        var log = world.Add(ThingKind.Log, at, 21, Mathf.Pi / 2);
        world.Player = at;
        AddWorker(world, at + Vector2.Up * 2);
        AddWorker(world, at + Vector2.Down * 2);
        Require(world.HeavyCarry.Start(log, station.Pos, false, station), "both workers should take the delivery order");
        Advance(world, 5, () => log.HeavyCarried && at.DistanceTo(log.Pos) > .4f);
        world.HeavyCarry.Stop(log.Id);
        Require(!log.HeavyCarried && log.HeavyOrderBy == 0 && world.Find(log.Id) == log && station.Sawing.LogWood == 0,
            "canceling during delivery should keep the same Log on the ground and leave the frame empty");
        DeliverLog(world, station, log, false);
        Require(world.Construction.Dismantle(station), "the Sawing station should come down even with a Log on it");
        Require(world.ThingsOf(ThingKind.Log).Count == 1 && world.ThingsOf(ThingKind.Log)[0].Remaining == 21,
            "taking down the frame should leave its unsawn Log in the delivery area");
    }

    private static void CheckCrewDeliversAWholeLogAndBothWorkersSaw(GameData data) {
        var world = EmptyWorld(data);
        var station = PlaceSawingStation(world, Clearing);
        var at = Clearing + Vector2.Right * 5;
        var log = world.Add(ThingKind.Log, at, 21, Mathf.Pi / 2);
        world.Player = at + Vector2.Left;
        var first = AddWorker(world, at + Vector2.Up * 2);
        Require(!world.HeavyCarry.Start(log, station.Pos, false, station), "one worker cannot deliver the whole Log");
        var second = AddWorker(world, at + Vector2.Down * 2);
        DeliverLog(world, station, log, false);
        world.SetDuty(first, station, JobKind.Saw, true);
        SafeTick(world, 3);
        Require(station.Sawing.Seconds == 0 && world.ThingsOf(ThingKind.LoosePlanks).Count == 0, "one operator cannot cut alone");
        world.SetDuty(second, station, JobKind.Saw, true);
        Advance(world, 10, () => station.Sawing.Cutting);
        AllocationChecks.Check("tick: two workers on the joint saw", () => world.Tick(TickSeconds), warmup: 3, runs: 8);
        float active = (3 + 8) * TickSeconds + Advance(world, 6, () => station.Sawing.LogWood == 0);
        Require(active < 4 && world.ThingsOf(ThingKind.LoosePlanks)[0].Remaining == 20,
            "two operators should make twenty Wood planks from one full Log in under half a handheld cut");
        var planks = world.ThingsOf(ThingKind.LoosePlanks)[0];
        world.Player = planks.Pos;
        world.Me.Selected = "";
        world.Gather(planks, 0);
        Require(world.Backpack["planks"] == 20 && world.Find(planks.Id) == null, "the finished planks should be picked up by the frame");
    }

    private static void CheckTwoPlayersSawFromOppositeEnds(GameData data) {
        var world = EmptyWorld(data);
        var station = PlaceSawingStation(world, Clearing);
        var stock = Clearing + Vector2.Right * 5;
        var log = world.Add(ThingKind.Log, stock, 21, Mathf.Pi / 2);
        world.Player = stock;
        AddWorker(world, stock + Vector2.Up * 2);
        AddWorker(world, stock + Vector2.Down * 2);
        DeliverLog(world, station, log, false);
        var host = world.Me;
        var guest = world.Arrive("joint-saw-guest", 12);
        host.Pos = guest.Pos = SawingStation.Stand(station, 0);
        world.SawingStation.Join(station, 0);
        world.As(guest, () => world.SawingStation.Join(station, 0));
        SafeTick(world, .5f);
        Require(station.Sawing.First == host.Id && station.Sawing.Second == 0 && station.Sawing.Seconds == 0,
            "a second player at the same end cannot take the first player's grip or cut the Log");
        guest.Pos = SawingStation.Stand(station, 1);
        world.As(guest, () => world.SawingStation.Join(station, 1));
        Advance(world, 5, () => station.Sawing.LogWood == 0);
        Require(world.ThingsOf(ThingKind.LoosePlanks)[0].Remaining == 20,
            "two players on opposite ends should produce a single stack of twenty Wood planks");
    }

    private static void CheckTakingTheJointSawPausesWorkAtAnAdjacentAnvil(GameData data) {
        var world = EmptyWorld(data);
        var station = PlaceSawingStation(world, Clearing);
        var grip = SawingStation.Stand(station, 0);
        var anvilAt = grip + Vector2.Left * 1.25f;
        world.Player = anvilAt + Vector2.Left * 2;
        Give(world, data.Buildings[ThingKind.Anvil].Cost);
        Require(world.Construction.Build(ThingKind.Anvil, anvilAt) is Thing, "the Anvil must be legal beside the joint saw");
        var anvil = world.ThingsOf(ThingKind.Anvil)[0];
        SlotPlainestTools(world, anvil);
        var stock = Clearing + Vector2.Right * 5;
        var log = world.Add(ThingKind.Log, stock, 21, Mathf.Pi / 2);
        world.Player = stock;
        AddWorker(world, stock + Vector2.Up * 2);
        AddWorker(world, stock + Vector2.Down * 2);
        DeliverLog(world, station, log, false);
        world.Player = grip;
        Require(world.AtStation(anvil), "the operator at the joint saw must also be in hammering reach of the Anvil");
        Give(world, "steel_bar");
        world.QueueBatch(anvil, "steel_parts");
        Advance(world, 2, () => anvil.Progress > 0);
        float hammered = anvil.Progress;

        var other = world.Arrive("other-joint-saw-operator", 12);
        world.SawingStation.Join(station, 0);
        SafeTick(world, .1f);
        Require(station.Sawing.Seconds == 0 && anvil.Progress == hammered, "one operator holding the saw should advance neither job");
        world.As(other, () => {
            world.Player = SawingStation.Stand(station, 1);
            world.SawingStation.Join(station, 1);
        });
        SafeTick(world, .4f);
        float sawn = station.Sawing.Seconds;
        Require(sawn > 0 && anvil.Progress == hammered,
            $"the joint cut advanced by {sawn:F2} s and the Anvil advanced by {anvil.Progress - hammered:F2} s; only the joint cut should advance");

        var smith = world.Arrive("independent-anvil-operator", 13);
        world.As(smith, () => world.Player = anvilAt + Vector2.Left);
        SafeTick(world, .2f);
        Require(station.Sawing.Seconds > sawn && anvil.Progress > hammered,
            "a different player should still be able to hammer while both saw operators cut");
        world.As(smith, () => world.Player = anvilAt + Vector2.Left * 4);
        sawn = station.Sawing.Seconds;
        hammered = anvil.Progress;
        world.SawingStation.Leave(station);
        SafeTick(world, .25f);
        Require(station.Sawing.Seconds == sawn && !station.Sawing.Cutting && anvil.Progress > hammered,
            "leaving one end should pause the cut and let the same player resume hammering");
    }

    private static void CheckLiftingACollapsedPlayerLetsGoOfTheJointSaw(GameData data) {
        var world = EmptyWorld(data);
        var station = PlaceSawingStation(world, Clearing);
        station.Sawing = new(21, 20, 0, 0, 0, false);
        world.Player = SawingStation.Stand(station, 0);
        world.SawingStation.Join(station, 0);
        world.As(world.Arrive("other-joint-saw-operator", 12), () => {
            world.Player = SawingStation.Stand(station, 1);
            world.SawingStation.Join(station, 1);
        });
        SafeTick(world, .3f);
        Require(station.Sawing.Cutting, "both players should be sawing before the collapse");
        var patient = world.Arrive("collapsed-neighbor", 13);
        patient.Pos = world.Player + Vector2.Up * .5f;
        patient.TemperatureCollapse = TemperatureCollapseCause.Cold;
        Require(world.Rescue.Lift(patient.Id), "the operator should be able to lift the collapsed player beside them");
        float sawn = station.Sawing.Seconds;
        SafeTick(world, .3f);
        Require(patient.RescueCarrier == world.Me.Id && station.Sawing is { First: 0, Cutting: false } && station.Sawing.Seconds == sawn,
            "carrying the player should let go of the joint saw and pause the cut");
    }

    private static void CheckAnInterruptedJointCutSurvivesLoading(GameData data) {
        var world = EmptyWorld(data);
        var station = PlaceSawingStation(world, Clearing);
        var stock = Clearing + Vector2.Right * 5;
        var log = world.Add(ThingKind.Log, stock, 13, Mathf.Pi / 2);
        world.Player = stock + Vector2.Up * 2;
        var worker = AddWorker(world, stock + Vector2.Down * 2);
        DeliverLog(world, station, log, true);
        world.Player = SawingStation.Stand(station, 0);
        world.SawingStation.Join(station, 0);
        world.SetDuty(worker, station, JobKind.Saw, true);
        Advance(world, 8, () => station.Sawing.Seconds > .5f);
        float cut = station.Sawing.Seconds;
        string save = world.Serialize();
        world.Player += Vector2.Left;
        SafeTick(world, 2);
        Require(station.Sawing.Seconds == cut && !station.Sawing.Cutting, "walking away should stop the shared cut");
        world.Player = SawingStation.Stand(station, 0);
        world.SawingStation.Join(station, 0);
        Advance(world, 5, () => station.Sawing.LogWood == 0);
        world.SawingStation.Preview = false;
        world.Deserialize(save);
        station = world.Find(station.Id)!;
        Require(station.Sawing.LogWood == 13 && station.Sawing.Seconds == cut && station.Sawing.First == 0 &&
            station.Sawing.Second == 0 && world.ThingsOf(ThingKind.LoosePlanks).Count == 0,
            "loading with the preview off should restore the partly sawn Log and release its old crew");
        Require(world.MapDiscovery.Of(ThingKind.SawingStation.Id()) == MapState.Undiscovered,
            "the saved station should stay in the world without advertising a plan in the Recipe map");
        world.Player = SawingStation.Stand(station, 0);
        world.SawingStation.Join(station, 0);
        Advance(world, 5, () => station.Sawing.LogWood == 0);
        Require(world.ThingsOf(ThingKind.LoosePlanks)[0].Remaining == 13,
            "finishing after loading should consume the original Log and yield its remaining share once");
    }
}
