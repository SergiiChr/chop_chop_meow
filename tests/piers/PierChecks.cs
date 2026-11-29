using System.Collections.Generic;
using ChopChopMeow;
using Godot;
using static Checks;
using static PierSteps;
using static SetupSteps;
using static WorldSteps;

public static class PierChecks {
    public static void Run(GameData data) {
        Test(CheckPierFitsCurvedShore, data);
        Test(CheckMarkedPiersLeaveRoomForBothLaunches, data);
        Test(CheckReservedHullUsesAnOpenCourse, data);
        Test(CheckPierLeavesEverySandSquareDiggable, data);
        Test(CheckTheDeckAndStepsMatchTheModel, data);
        Test(CheckWalkingOverRaisedSurfaces, data);
        Test(CheckBootsClearTheLipAndPlantOnBothLevels, data);
        Test(CheckCarryingAVesselLeavesOneHandToClimb, data);
        Test(CheckSurfaceFootPlacementAllocatesNothing, data);
        Test(CheckMarkedPierTakesMaterialsImmediately, data);
        Test(CheckPartlySuppliedPierResumesDeliveries, data);
        Test(CheckWorkerBuildsPierAndHaulsForDryDock, data);
        Test(CheckWorkersHandOffTheSameHull, data);
        Test(CheckPlayersTakeTurnsAndKeepHullProgress, data);
        Test(CheckLoadingFreesPlayerShedsAndRetainsBothHulls, data);
        Test(CheckPlayerWalksOntoTheDeckAfterPushing, data);
        Test(CheckShedMakesThreeBoats, data);
        Test(CheckLaunchWaitsForTheReservedBerthToClear, data);
        Test(CheckLaunchPassesOccupiedDocks, data);
        Test(CheckSavedLaunchStillReachesTheThirdDock, data);
        Test(CheckBoatWaitsForTrafficOnItsWayIntoDock, data);
    }

    private static void CheckPierFitsCurvedShore(GameData data) {
        foreach (float across in new[] { -25f, -5, 0, 15, 30 }) {
            var world = EmptyWorld(data);
            var pier = MarkPier(world, across);
            var bank = PierSite.Approach(pier);
            Require(world.CanStand(bank) && !Terrain.Sea(bank), "the Pier needs a dry approach");
            Require(!world.CanStand(PierSite.Door(pier)) && Terrain.Sea(PierSite.Door(pier)), "the closed Pier must not create walkable water");
            pier.PierStage = PierStage.Open;
            Require(world.CanStand(PierSite.Door(pier)), "an open Pier must be walkable");
            Require(world.CanStand(pier.ToWorld(new Vector2(-7, -3))), "the sand beside its approach must stay available");
            Require(world.Construction.Build(ThingKind.Pier, world.Player) == null, "a Pier must not overlap another Pier");
        }
        var inland = EmptyWorld(data);
        Require(inland.Construction.Build(ThingKind.Pier, inland.Player) == null, "a Pier must not go up away from the sea");
    }

    private static void CheckMarkedPiersLeaveRoomForBothLaunches(GameData data) {
        foreach (var (first, second) in new[] { (-23f, -13.5f), (-13.5f, -23f) }) {
            var world = EmptyWorld(data);
            MarkPier(world, first);
            var shore = PierSite.Snap(Terrain.Point(0, second));
            world.Player = shore - Terrain.Seaward * 3;
            Require(world.Construction.Build(ThingKind.Pier, shore) == null,
                "a marked Pier must protect the water its boats will use on a curved shore");
            MarkPier(world, 15);
        }
        var clear = EmptyWorld(data);
        MarkPier(clear);
        MarkPier(clear, 9.5f);
    }

    private static void CheckReservedHullUsesAnOpenCourse(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world, -23);
        pier.BoatBerth = 2;
        pier.BoatStage = BoatStage.Launch;
        pier.BoatProgress = 1;
        var neighbor = PlaceFinishedPier(world, -13.5f);
        string save = world.Serialize();
        neighbor.Pos += Terrain.Sideways * 30;
        world.Deserialize(save);
        pier = world.Find(pier.Id)!;
        Require(world.Boats.OpenBerth(pier) == 2, "new hulls must skip the two obstructed courses");
        world.Player = PierSite.Door(pier);
        world.Piers.StartBoat(pier);
        world.Tick(.1f);
        world.Boats.Tick(30);
        Require(world.Boats.Docked(pier, 2) != null && world.Boats.Docked(pier, 1) == null && pier.BoatBerth == 0,
            "a saved hull must launch into the clear outside berth when a neighboring deck blocks the old reservation");
    }

    private static void CheckPierLeavesEverySandSquareDiggable(GameData data) {
        var world = EmptyWorld(data);
        var anchor = PierSite.Snap(Terrain.Point(0, 0)).Round();
        RunUntil(world, 4 * data.DaySeconds);
        SandSteps.EquipBeachShovel(world);
        var dune = new List<Vector2>();
        for (int x = -8; x <= 8; x++)
            for (int y = -8; y <= 8; y++) {
                var square = anchor + new Vector2(x, y);
                if (Beach.IsSand(square) && world.Holes.Block(square) == null) dune.Add(square);
            }
        var pier = PlaceFinishedPier(world);
        Require(dune.Count > 10, "the test must cover a stretch of the beach");
        foreach (var square in dune) Require(world.Holes.Block(square) == null, $"sand {square} must stay collectible with the Pier in place");

        var under = pier.ToWorld(new Vector2(PierSite.Shed.X, PierSite.StairCenter(2))).Round();
        Require(dune.Contains(under) && PierSite.CoversTile(pier, under), "the stair must overlap a collectible sand square");
        world.Player = under - PierSite.Seaward(pier) * .7f;
        SandSteps.DigSand(world, under, 1);
        var beside = pier.ToWorld(new Vector2(-5.8f, -2.5f)).Round();
        world.Player = beside - PierSite.Seaward(pier) * .7f;
        SandSteps.DigSand(world, beside, 2);
        Require(world.Backpack[Beach.Sand] == Beach.SandPerSquare * 2, "both beneath and beside the steps must yield their usual sand");
    }

    private static void CheckCarryingAVesselLeavesOneHandToClimb(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var intoDeck = PierSite.Seaward(pier);
        var edge = pier.ToWorld(new Vector2(.05f, PierSite.MainDeck.Position.Y));
        foreach (var (skin, vessel) in new[] { (ActorSkin.Player, Water.Empty), (ActorSkin.Worker, Bucket.Item) }) {
            var rig = new ActorRig(skin);
            try {
                WorkerWaterView.Carry(rig, new Pose(), vessel, false);
                var carryGrip = rig.Fist(false);
                foreach (bool up in new[] { true, false }) {
                    var direction = up ? intoDeck : -intoDeck;
                    float yaw = ActorAnimation.Yaw(direction, 0);
                    var surface = new SurfaceStep();
                    var plant = new PalmPlant();
                    for (int frame = 0; frame <= 150; frame++) {
                        var at = edge + direction * ((frame - 75) * .02f);
                        var gait = ActorAnimation.PoseAt(ActorAction.Walk, frame / 60f, true);
                        var pose = surface.Stand(world, gait, at, yaw, 1 / 60f);
                        rig.Root.Transform = new Transform3D(new Basis(Vector3.Up, surface.Yaw), WorldView.To3(at + surface.Offset, surface.Height));
                        pose = surface.Brace(pose, rig.Root.Transform, leftFree: true, rightFree: false);
                        WorkerWaterView.Carry(rig, pose, vessel, false);
                        surface.PlaceBoots(rig);
                        plant.Observe(rig, true, world, edge, intoDeck);
                        // When the grip is out of reach, the arm can only bring the vessel as close as its length allows.
                        var shoulder = ArmReach.Shoulder(pose, Transform3D.Identity, left: false);
                        float shortfall = Mathf.Max(0, shoulder.DistanceTo(carryGrip) - ActorRig.UpperArm - ActorRig.Forearm);
                        float missed = rig.Fist(false).DistanceTo(carryGrip);
                        Require(missed < shortfall + .003f,
                            $"{skin} carrying {vessel} across the Pier at frame {frame}: the grip missed by {missed:F3} m with {shortfall:F3} m out of reach");
                    }
                    Require(plant.TookWeight, $"the {skin} carrying {vessel} must plant the free hand on the Pier");
                }
            } finally { rig.Root.Free(); }
        }
    }

    private static void CheckSurfaceFootPlacementAllocatesNothing(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var edge = pier.ToWorld(new Vector2(.38f, PierSite.MainDeck.Position.Y));
        var forward = PierSite.Seaward(pier);
        float yaw = ActorAnimation.Yaw(forward, 0);
        var surface = new SurfaceStep();
        int frame = 0;
        AllocationChecks.Check("pose: walking over the deck edge", () => {
            float time = frame++ / 60f;
            var at = edge + forward * Mathf.Sin(4 * time);
            surface.Stand(world, ActorAnimation.PoseAt(ActorAction.Jog, time, true), at, yaw, 1 / 60f);
        });
    }

    private static void CheckWalkingOverRaisedSurfaces(GameData data) {
        foreach (bool stairs in new[] { false, true })
            foreach (bool up in new[] { false, true }) {
                var world = EmptyWorld(data);
                var pier = PlaceFinishedPier(world, stairs && up ? -8 : 0);
                var edge = pier.ToWorld(new Vector2(stairs ? PierSite.Shed.X : .38f, stairs ? -1.69f : PierSite.MainDeck.Position.Y));
                var direction = PlayerControl.KeyDirection(stairs && up ? 0 : up ? -1 : 1, up ? 1 : -1);
                world.Player = edge - direction * 1.5f;
                var surface = new SurfaceStep();
                float yaw = ActorAnimation.Yaw(direction, 0), time = 0;
                float last = world.WalkingHeight(world.Player), largest = 0;
                int between = 0;
                for (int frame = 0; frame < 240 && (world.Player - edge).Dot(direction) < 1.65f; frame++) {
                    var lastAt = world.Player;
                    if (frame > 0) world.MovePlayer(direction * (data.WalkSpeed / 60), 1 / 60f);
                    time += ActorAnimation.Advance(ActorAction.Jog, 1 / 60f, world.Player.DistanceTo(lastAt));
                    var pose = ActorAnimation.PoseAt(ActorAction.Jog, time, true);
                    surface.Stand(world, pose, world.Player, yaw, 1 / 60f);
                    largest = Mathf.Max(largest, Mathf.Abs(surface.Height - last));
                    if (surface.Height is > .05f and < PierSite.DeckHeight - .05f) between++;
                    last = surface.Height;
                }
                string path = $"{(stairs ? "stairs" : "deck edge")} {(up ? "up" : "down")}";
                Require(Mathf.Abs(surface.Height - (up ? PierSite.DeckHeight : 0)) < .025f,
                    $"the walker must reach the other surface on the {path}: {surface.Height:F3}");
                Require(largest < .13f && between >= 6, $"the walker must transfer weight over the {path}: {largest:F3} m in one frame, {between} intermediate frames");
                world.Player = up ? Terrain.Spawn : pier.ToWorld(new Vector2(0, 0));
                surface.Stand(world, new Pose(), world.Player, yaw, 1 / 60f);
                Require(Mathf.IsEqualApprox(surface.Height, world.WalkingHeight(world.Player)), "a returning or teleported actor must appear on the surface where they stand");
            }
    }

    /// <summary>
    /// Follows both boots and the free hand from approach through landing. Each contact has to stay in place
    /// while the body changes height, and a held tool has to clear the same lip at the same time.
    /// </summary>
    private static void CheckBootsClearTheLipAndPlantOnBothLevels(GameData data) {
        var axeHead = AxeHeadCorners();
        Require(axeHead.Length > 0, "the held axe must have a solid head");
        foreach (var (shore, angle, speed, gait, cameraTurn) in new[] {
            (0f, 0f, data.WalkSpeed, ActorAction.Jog, (float?)null),
            (-5f, .24f, World.WorkerSpeed, ActorAction.Walk, null),
            (0f, -.20f, data.MoveSpeed(true), ActorAction.Run, null),
            (0f, 1.40f, data.WalkSpeed, ActorAction.Jog, null),
            (0f, 0f, data.WalkSpeed, ActorAction.Jog, Mathf.Pi),
            (0f, 0f, data.WalkSpeed, ActorAction.Jog, Mathf.Pi / 2),
            (0f, 0f, data.WalkSpeed, ActorAction.Jog, -Mathf.Pi / 2)
        }) {
            var world = EmptyWorld(data);
            var pier = PlaceFinishedPier(world, shore);
            var intoDeck = PierSite.Seaward(pier);
            var edge = pier.ToWorld(new Vector2(.05f, PierSite.MainDeck.Position.Y));
            var rig = new ActorRig(gait == ActorAction.Walk ? ActorSkin.Worker : ActorSkin.Player);
            try {
                foreach (var (up, gaitPhase) in new[] { (true, 0f), (true, .5f), (false, 0f), (false, .5f) }) {
                    var direction = intoDeck.Rotated(angle) * (up ? 1 : -1);
                    var start = edge - direction * 1.50f;
                    world.Player = start;
                    float yaw = ActorAnimation.Yaw(direction.Rotated(cameraTurn ?? 0), 0), time = gaitPhase * ActorAnimation.Duration(gait);
                    var surface = new SurfaceStep();
                    var previous = new LegAtLip[2];
                    var handPlants = new PalmPlant[2];
                    bool armed = gaitPhase > 0, torch = !armed && gait == ActorAction.Jog && cameraTurn == null && angle == 0;
                    int planted = 0, longestPlant = 0;
                    var landed = new bool[2];
                    string crossing = $"{gait} {(up ? "up" : "down")} the deck lip at gait phase {gaitPhase}, approach {angle:F2}, camera turn {cameraTurn:F2}";
                    for (int frame = 0; frame < 300 && (world.Player - start).Dot(direction) < 4; frame++) {
                        var lastAt = world.Player;
                        if (frame > 0) world.MovePlayer(direction * (speed / 60), 1 / 60f);
                        time += ActorAnimation.Advance(gait, 1 / 60f, world.Player.DistanceTo(lastAt));
                        var pose = surface.Stand(world, ActorAnimation.PoseAt(gait, time, true), world.Player, yaw, 1 / 60f, cameraTurn.HasValue);
                        var at = world.Player + surface.Offset;
                        var root = new Transform3D(new Basis(Vector3.Up, surface.Yaw), new Vector3(at.X, surface.Height, at.Y));
                        rig.Root.Transform = root;
                        pose = armed ? surface.CarryTool(pose) : pose;
                        if (torch) pose = pose with { RaiseL = 30, OutL = 4, ElbowL = 60 };
                        if (armed && cameraTurn == null && angle == 0) CheckTorchAndAxeStayInHand(surface, rig, pose);
                        pose = surface.Brace(pose, root, leftFree: !torch, rightFree: !armed);
                        rig.Show(pose, armed ? "steel_axe" : null, false, lit: torch);
                        surface.PlaceBoots(rig);
                        var atLip = Mathf.Abs((world.Player - edge).Dot(direction)) < .85f ? crossing : null;
                        if (!torch) handPlants[0].Observe(rig, true, world, edge, intoDeck, atLip, frame);
                        if (!armed) handPlants[1].Observe(rig, false, world, edge, intoDeck, atLip, frame);
                        // The extra stride on level ground is for observing both landings after the lip.
                        if (armed && Mathf.Abs((world.Player - edge).Dot(intoDeck)) <= 1.5f) {
                            foreach (var vertex in axeHead) {
                                var corner = root * rig.Holds(vertex);
                                var deck = world.Piers.Height(new Vector2(corner.X, corner.Z));
                                Require(deck == null || corner.Y >= deck - .015f,
                                    $"{crossing} frame {frame}: the carried axe head reaches {corner.Y:F3} m over the planks");
                            }
                        }
                        var left = ShownLegAtLip(rig, true, root, edge, intoDeck);
                        var right = ShownLegAtLip(rig, false, root, edge, intoDeck);
                        bool settled = true;
                        for (int side = 0; side < 2; side++) {
                            var foot = side == 0 ? left : right;
                            foot.CheckClear(crossing, frame);
                            if (frame > 0 && Mathf.Abs(foot.Center) < .70f) {
                                float lift = Mathf.Max(Mathf.Abs(foot.Toe.Y - previous[side].Toe.Y), Mathf.Abs(foot.Heel.Y - previous[side].Heel.Y));
                                Require(lift < .14f, $"{crossing} frame {frame}: boot jumped {lift:F3} m in one frame at the lip");
                            }
                            settled &= foot.GroundCenter.DistanceTo(previous[side].GroundCenter) < .009f;
                            if (longestPlant > 0 && (up ? foot.OnDeck : foot.OnSand)) landed[side] = true;
                            previous[side] = foot;
                        }
                        bool straddles = left.OnSand && right.OnDeck || right.OnSand && left.OnDeck;
                        planted = settled && straddles && left.GroundCenter.DistanceTo(right.GroundCenter) > .34f ? planted + 1 : 0;
                        longestPlant = Mathf.Max(longestPlant, planted);
                    }
                    Require(handPlants[0].TookWeight || handPlants[1].TookWeight,
                        $"{crossing}: a free palm must stay planted on the planks and bear weight as the hips change height");
                    Require(longestPlant >= 4, $"{crossing}: the body must take its weight on a wide step with a planted foot on each level");
                    Require(landed[0] && landed[1], $"{crossing}: both boots must finish the step on the destination surface");
                }
            } finally { rig.Root.Free(); }
        }
    }

    private static void CheckTheDeckAndStepsMatchTheModel(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        for (int i = 0; i < PierSite.StairCount; i++) {
            var tread = pier.ToWorld(new Vector2(PierSite.Shed.X, PierSite.StairCenter(i)));
            Require(world.Piers.Height(tread) == PierSite.StairTop(i), "walking height must match each of the modeled stair treads");
        }
        var finger = pier.ToWorld(new Vector2(0, 8));
        Require(world.Piers.Height(finger) == PierSite.DeckHeight && Terrain.BedDepth(finger) > .4f,
            "the offshore part of the deck keeps its full height above the deeper sea bed");
        Require(!world.CanStand(pier.ToWorld(new Vector2(PierSite.Shed.X, 5))),
            "the slip beyond the deck cutout must be open water, not an invisible floor");
        Require(world.Construction.PlacementBlock(ThingKind.Hole, finger.Round()) == "Leave the Pier deck and steps clear.",
            "the shovel may not make a planting hole through the deck");
    }

    private static void CheckMarkedPierTakesMaterialsImmediately(GameData data) {
        var world = EmptyWorld(data);
        var pier = MarkPier(world);
        world.Player = PierSite.Approach(pier);
        Require(world.Piers.Need(pier, "planks") == 100 && world.Piers.Need(pier, "stone_brick") == 100,
            "a newly marked Pier must immediately request both building materials");
        Give(world, "planks", 110);
        Give(world, "stone_brick", 100);
        Require(world.Piers.Supply(pier, "planks", 110) == 100 && world.Backpack["planks"] == 10, "the Pier must take exactly 100 planks");
        Require(world.Piers.Supply(pier, "stone_brick", 100) == 100, "the Pier must take both stacks of stone bricks");
        world.Tick(.05f);
        Require(pier.PierStage == PierStage.Supplied && pier.Inventory.Count == 0, "the Pier must spend its delivered materials");
        world.Gather(pier, world.Piers.StageSeconds);
        Require(pier.PierStage == PierStage.Supplied, "fitting the Pier requires a hammer");
        Give(world, "wood_hammer", 1);
        world.Gather(pier, world.Piers.StageSeconds);
        Require(pier.PierStage == PierStage.Open, "fitting a supplied Pier opens it");
    }

    private static void CheckPartlySuppliedPierResumesDeliveries(GameData data) {
        foreach (var stage in new[] { PierStage.Marked, PierStage.Prepared }) {
            var world = EmptyWorld(data);
            var pier = MarkPier(world);
            pier.PierStage = stage;
            pier.Progress = 7;
            pier.Inventory.Add("planks", 40);
            world.Deserialize(world.Serialize());
            pier = world.Find(pier.Id)!;
            world.Player = PierSite.Approach(pier);
            Give(world, "planks", 60);
            Give(world, "stone_brick", 100);
            Require(world.Piers.Supply(pier, "planks", 60) == 60 && world.Piers.Supply(pier, "stone_brick", 100) == 100,
                "the site must credit saved deliveries and take the balance");
            world.Tick(.05f);
            Require(pier.PierStage == PierStage.Supplied && pier.Progress == 0, "hammer work must start fresh after the remaining materials arrive");
        }
    }

    private static void CheckWorkerBuildsPierAndHaulsForDryDock(GameData data) {
        var world = FundedWorld(data);
        var pier = MarkPier(world, 15);
        var rack = TakeEverything(world, world.Add(ThingKind.Toolstation, pier.ToWorld(new Vector2(-1f, -4))));
        rack.Inventory.Add("wood_hammer", 1);
        var store = TakeEverything(world, world.Add(ThingKind.Chest, pier.ToWorld(new Vector2(-4, -4))));
        var boatStore = TakeEverything(world, world.Add(ThingKind.Chest, pier.ToWorld(new Vector2(-4, -6))));
        foreach (var (item, amount) in data.PierMaterials)
            Require(store.Inventory.Add(item, amount) == amount, "the chest must hold the Pier materials");
        foreach (var (item, amount) in data.BoatMaterials)
            Require(boatStore.Inventory.Add(item, amount) == amount, "another chest must hold the boat materials");
        var worker = AddWorker(world, store.Pos);
        world.SetDuty(worker, pier, JobKind.Haul, true);
        Work(world, data.DaySeconds, () => pier.PierStage == PierStage.Supplied);
        Require(pier.PierStage == PierStage.Supplied, $"a hauler alone must supply a newly marked Pier: {worker.Status}");
        world.SetDuty(worker, pier, JobKind.Build, true);
        Work(world, data.DaySeconds * 4, () => pier.PierStage == PierStage.Open);
        Require(pier.PierStage == PierStage.Open, $"one worker with storage and tools must build the Pier: {pier.PierStage} {worker.Status}");
        Work(world, 25);
        foreach (var (item, amount) in data.BoatMaterials)
            Require(store.Inventory[item] + boatStore.Inventory[item] == amount, "workers must leave boat materials in storage until the boat is marked");
        Require(pier.Inventory.Count == 0 && pier.BoatBerth == 0, "a newly opened Pier waits for its first boat");
        world.Piers.SetBoatMark(pier, true);
        Work(world, data.DaySeconds * 2, () => pier.BoatBuilder == -worker.Id);
        Require(pier.BoatBuilder == -worker.Id, "the marked boat should be supplied and started by the worker");
        world.Piers.SetBoatMark(pier, false);
        Work(world, data.DaySeconds * 2, () => world.Boats.Docked(pier, 0) != null);
        Require(world.Boats.Docked(pier, 0) != null && store.Inventory.Count + boatStore.Inventory.Count == 0,
            $"the worker must haul the boat materials, enter the shed and launch its hull: {worker.Status}");
    }

    private static void CheckWorkersHandOffTheSameHull(GameData data) {
        var world = FundedWorld(data);
        var pier = PlaceFinishedPier(world);
        SupplyHull(world, pier);
        world.Piers.SetBoatMark(pier, true);
        var first = AddWorker(world, PierSite.Approach(pier));
        var second = AddWorker(world, PierSite.Approach(pier) + Terrain.Sideways);
        world.SetDuty(first, pier, JobKind.Build, true);
        world.SetDuty(second, pier, JobKind.Build, true);
        Work(world, 7, () => pier.BoatBuilder != 0);
        Require(pier.BoatBuilder == -first.Id || pier.BoatBuilder == -second.Id, "one worker must reach and start work inside the shed");
        var builder = pier.BoatBuilder == -first.Id ? first : second;
        var waiting = builder == first ? second : first;
        float before = pier.BoatProgress;
        world.Tick(.6f);
        Require(Mathf.IsEqualApprox(pier.BoatProgress - before, .6f / Piers.BoatSeconds(BoatStage.Keel)),
            "with two assigned workers only the one in the shed may advance the hull");
        world.Player = PierSite.Door(pier);
        world.Piers.StartBoat(pier);
        Require(world.Me.PierShed == 0, "a player cannot enter and displace a worker building a hull");
        world.SetDuty(builder, pier, JobKind.Build, false);
        Work(world, 7, () => pier.BoatBuilder == -waiting.Id);
        Require(pier.BoatBuilder == -waiting.Id && pier.BoatProgress > before && pier.BoatBerth == 1,
            "a reassigned worker releases the shed and the waiting worker continues the same supplied hull");
    }

    private static void CheckPlayersTakeTurnsAndKeepHullProgress(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        SupplyHull(world, pier);
        Give(world, "stone", 2);
        Require(world.Craft("stone_chisel"), "a hand recipe must be queued before entering");
        world.Player = PierSite.Door(pier);
        world.Piers.StartBoat(pier);
        Require(world.Me.PierShed == pier.Id, "the builder must enter the shed");
        var stand = world.Player;
        world.MovePlayer(Vector2.Up);
        Require(world.Player == stand, "movement must lock when work starts");
        world.Tick(2);
        float progress = pier.BoatProgress;
        Require(world.CraftTime == 0 && world.CraftRate == 0, "fitting a hull must pause hand crafting");
        var neighbor = world.Arrive("neighbor", 2);
        using (world.ActAs(neighbor)) {
            world.Player = PierSite.Door(pier);
            world.Piers.StartBoat(pier);
            Require(neighbor.PierShed == 0, "only one player may build a hull at a time");
        }
        world.Piers.Leave();
        Require(progress > 0 && pier.BoatProgress == progress && world.Player == PierSite.Door(pier), "leaving should return the builder to the door and keep unfinished work");
        using (world.ActAs(neighbor)) {
            world.Piers.StartBoat(pier);
            world.Tick(1);
            Require(neighbor.PierShed == pier.Id && pier.BoatProgress > progress, "a new builder should resume the very same hull");
        }
        world.Depart(neighbor.Id);
        Require(pier.BoatBuilder == 0 && pier.BoatProgress > progress, "disconnecting should free the shed without losing work");
    }

    private static void CheckLoadingFreesPlayerShedsAndRetainsBothHulls(GameData data) {
        var world = EmptyWorld(data);
        world.Vacate();
        var owner = world.Arrive("owner", 41);
        var guest = world.Arrive("guest", 76);
        var first = PlaceFinishedPier(world);
        var second = PlaceFinishedPier(world, 20);
        foreach (var (builder, pier) in new[] { (owner, first), (guest, second) }) {
            using var actor = world.ActAs(builder);
            SupplyHull(world, pier);
            world.Player = PierSite.Door(pier);
            world.Piers.StartBoat(pier);
        }
        world.Tick(1);
        world.Deserialize(world.Serialize());
        world.Vacate();
        world.Arrive("owner", 53);
        foreach (var old in new[] { first, second }) {
            var pier = world.Find(old.Id)!;
            Require(pier.BoatBuilder == 0 && pier.BoatProgress > 0 && pier.BoatProgress == old.BoatProgress,
                "loading must release every player's shed and retain that hull's work, even before its builder rejoins");
            world.Player = PierSite.Door(pier);
            world.Piers.StartBoat(pier);
            Require(pier.BoatBuilder == 53, "the returning player must be able to resume either hull with their new peer ID");
            world.Piers.Leave();
        }
    }

    private static void CheckPlayerWalksOntoTheDeckAfterPushing(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world, -5);
        SupplyHull(world, pier);
        world.Player = PierSite.Door(pier);
        world.Piers.StartBoat(pier);
        pier.BoatStage = BoatStage.Launch;
        pier.BoatProgress = .98f;
        world.Tick(.02f);
        var previous = world.Player;
        bool walking = false;
        for (int frame = 0; frame < 150; frame++) {
            world.Tick(1 / 60f);
            float stride = previous.DistanceTo(world.Player);
            Require(stride < .09f && world.Piers.Walkable(world.Player), "the builder must step off the slip continuously on dry decking");
            walking |= pier.BoatBerth == 0 && stride > .01f;
            previous = world.Player;
        }
        Require(walking && world.Me.PierShed == 0 && world.Player.DistanceTo(pier.ToWorld(new(-.2f, 3.55f))) < .25f,
            "the player must finish walking on the open deck beside the shed while the boat is still gliding");
        Require(world.Boats.Arriving(pier, 0), "the boat must continue to its dock during the walk");
        world.MovePlayer(PierSite.Seaward(pier) * .2f);
        Require(world.Player.DistanceTo(previous) > .15f, "the builder must regain movement at the end of the walk");
    }

    private static void CheckShedMakesThreeBoats(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        for (int berth = 0; berth < 3; berth++) {
            SupplyHull(world, pier);
            Require(pier.BoatBerth == 0 && pier.Inventory.Has(data.BoatMaterials), "an unmarked boat waits for its builder before spending anything");
            world.Player = PierSite.Door(pier);
            world.Piers.StartBoat(pier);
            Require(pier.BoatBerth == berth + 1, "starting the next hull must reserve an unoccupied berth");
            world.Tick(Piers.BoatSeconds(BoatStage.Keel) + .1f);
            Require(pier.BoatStage == BoatStage.Planking, "fitting the keel and ribs must finish before planking");
            world.Tick(Piers.BoatSeconds(BoatStage.Planking) + .1f);
            Require(pier.BoatStage == BoatStage.Launch, "planking must finish before launch");
            world.Tick(1);
            Require(pier.BoatProgress > 0 && world.Player == PierSite.BuilderStand(pier), "launch work should move the builder as the hull is pushed");
            world.Tick(Piers.BoatSeconds(BoatStage.Launch));
            Require(world.Boats.Docked(pier, berth) == null && pier.BoatBuilder == 0 && world.Boats.Arriving(pier, berth),
                "the last push must free the builder and set the new boat afloat before it reaches its dock");
            var boat = world.ThingsOf(ThingKind.Boat)[berth];
            var released = boat.Pos;
            Require(released.DistanceTo(pier.ToWorld(PierSite.Shed + Vector2.Down * PierSite.LaunchDistance)) < .12f,
                "the boat must start just where it leaves the slip");
            world.Boats.Tick(.25f);
            Require(boat.Pos.DistanceTo(released) is > .05f and < 1, "the empty boat must move on from the push without jumping");
            world.Tick(2);
            world.Boats.Tick(30);
            Require(world.Boats.Docked(pier, berth) == boat && boat.Pos.IsEqualApprox(world.Boats.DockPoint(pier, berth)),
                "the empty boat must glide all the way into its own dock");
        }
        world.Piers.SetBoatMark(pier, true);
        Require(world.Piers.Need(pier, "planks", hauling: true) == 0, "a full dock must stop requesting another load");
        world.Deserialize(world.Serialize());
        pier = world.Find(pier.Id)!;
        Require(pier.BoatMarked, "the boat recipe must keep its hard hat when the settlement reloads");
        SupplyHull(world, pier);
        Require(pier.BoatBerth == 0 && world.Piers.BoatBlock(pier) == "All three berths are taken.", "a fourth hull must not start until a berth opens");
    }

    private static void CheckSavedLaunchStillReachesTheThirdDock(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.Launch(pier, 2);
        // Version 26 placed the last dock slightly closer to shore, making its final approach longer.
        boat.Boat!.LaunchLeft = new BoatLaunch(new(-.15f, 10.65f)).Seconds;
        var start = boat.Pos;
        world.Deserialize(world.Serialize());
        pier = world.Find(pier.Id)!;
        boat = world.Find(boat.Id)!;
        world.Boats.Tick(1 / 60f);
        Require(boat.Pos.DistanceTo(start) is > 0 and < .08f, "a saved launch should resume smoothly from the slip");
        world.Boats.Tick(30);
        Require(world.Boats.Docked(pier, 2) == boat, "the saved boat must reach the third dock at its current position");
    }

    private static void CheckLaunchPassesOccupiedDocks(GameData data) {
        for (int berth = 0; berth < Boats.Berths; berth++) {
            var world = EmptyWorld(data);
            var pier = PlaceFinishedPier(world);
            for (int other = 0; other < Boats.Berths; other++)
                if (other != berth) world.Boats.PlaceDocked(pier, other);
            var boat = world.Boats.Launch(pier, berth);
            world.Boats.Tick(30);
            Require(world.Boats.Docked(pier, berth) == boat, $"a launch into dock {berth + 1} must pass the other two occupied docks");
        }
    }

    private static void CheckBoatWaitsForTrafficOnItsWayIntoDock(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.Launch(pier, 0);
        var crossing = world.Add(ThingKind.Boat, boat.Pos + PierSite.Seaward(pier) * 3.7f);
        crossing.Boat!.Heading = boat.Boat!.Heading;
        world.Boats.Tick(30);
        var held = boat.Pos;
        Require(world.Boats.Arriving(pier, 0), "a boat crossing the course must hold up an empty boat on its way into dock");
        world.Boats.Tick(1);
        Require(boat.Pos == held, "the launching hull must wait without passing through the other boat");
        world.Player = held;
        Require(!world.Boats.Board(boat), "a launch must finish before anyone takes its oars");
        crossing.Pos += PierSite.Seaward(pier) * 20;
        world.Boats.Tick(30);
        Require(world.Boats.Docked(pier, 0) == boat, "clearing the course must let the waiting boat finish its launch");
    }

    private static void CheckLaunchWaitsForTheReservedBerthToClear(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        SupplyHull(world, pier);
        world.Player = PierSite.Door(pier);
        world.Piers.StartBoat(pier);
        world.Tick(Piers.BoatSeconds(BoatStage.Keel) + .1f);
        world.Tick(Piers.BoatSeconds(BoatStage.Planking) + .1f);
        var loose = world.Add(ThingKind.Boat, world.Boats.DockPoint(pier, 0));
        world.Tick(Piers.BoatSeconds(BoatStage.Launch) + .1f);
        Require(world.Piers.LaunchBlocked(pier) && world.Boats.Docked(pier, 0) == null && world.ThingsOf(ThingKind.Boat).Count == 1,
            "a boat passing through a reserved berth must stop a launch without displacing either hull");
        loose.Pos += PierSite.Seaward(pier) * 16;
        world.Tick(.1f);
        Require(world.Boats.Arriving(pier, 0) && pier.BoatBuilder == 0, "the finished hull must launch as soon as the berth clears");
        world.Boats.Tick(2);
        world.Deserialize(world.Serialize());
        pier = world.Find(pier.Id)!;
        Require(world.Boats.Arriving(pier, 0) && world.Boats.OpenBerth(pier) != 0, "the destination must stay reserved when reloading a launch");
        world.Boats.Tick(30);
        Require(world.Boats.Docked(pier, 0) != null, "the voyage into dock must finish after a reload");
    }

}
