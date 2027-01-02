using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static CokeOvenSteps;
using static SetupSteps;
using static WorldSteps;

internal static class CokeOvenChecks {
    internal static void Run(GameData data) {
        Test(CheckOvenModelStaysWithinTheBuildingTriangleCeiling);
        Test(CheckTheMasonryAndStepsLeaveTheHatchAndApproachClear);
        Test(CheckTheLoaderHoldsThePanAndClearsTheSteps);
        Test(CheckTheDoorAndRakeStayInTheOperatorsHands);
        Test(CheckFourPiecesDropThroughTheHatchInSuccession);
        Test(CheckTheWorkerBracesOnTheRimBeforeFallingThrough);
        Test(CheckTheTimberLimitRevealsARealTownOrderAndOneReadUnlocksBothPlans, data);
        Test(CheckOvenPlanNeedsItsSchematicAndLeavesRoomAtAllFourRotations, data);
        Test(CheckTheOvenLeavesEveryoneAndTheArrivalPointClear, data);
        Test(CheckTheOvenUsesTheSettlementsOwnedLand, data);
        Test(CheckAWorkerBesideTheSmallerOvenCanStillReachTheSteps, data);
        Test(CheckLargeStructuresLeaveTheOvenLoadingStandClear);
        Test(CheckAnExistingSettlementLoadsWithoutOvenState, data);
        Test(CheckSixSecondLoadStartsTheBatchAtThePour, data);
        Test(CheckAPlayerCanLoadTheHatchAndTheBatchFinishesDuringAbsence, data);
        Test(CheckAGuestCanLoadOnArrivalAndCancelByMovingAgain, data);
        Test(CheckAWorkerHaulsCoalAndCokeAtEveryOvenRotation, data);
        Test(CheckAnInterruptedHaulLeavesCokeAtTheWindow, data);
        Test(CheckTheBottomWindowCannotBeReachedThroughAChest, data);
        Test(CheckOnlyOnePlayerCanRakeAndResumeAtTheBottomWindow, data);
        Test(CheckASavedLoadResumesForTheSamePlayerOnANewPeer, data);
        Test(CheckAResumedPourSpendsCoalOnlyOnce, data);
        Test(CheckTheFirstOvenSavesStillResumeAnIdentifiableLoader, data);
        Test(CheckStartingANewLoadDiscardsAnAbsentPlayersProgress, data);
        Test(CheckOrdinaryWorkersCanLoadTheHatchOrFall, data);
        Test(CheckASkilledWorkerLoadsSafelyEvenOnTheFatalDraw, data);
    }

    private static void CheckOvenModelStaysWithinTheBuildingTriangleCeiling() {
        var prop = WorldModels.Build(new Thing { Kind = ThingKind.BeehiveCokeOven });
        try {
            int triangles = ModelSteps.Triangles(prop.Root);
            Require(triangles <= 2500, $"The whole oven including its loading pan should fit the building triangle ceiling, got {triangles}.");
        } finally { prop.Root.Free(); }
    }

    private static void CheckTheMasonryAndStepsLeaveTheHatchAndApproachClear() {
        var oven = new BeehiveCokeOvenProp();
        try {
            var corners = oven.Body.GetChildren().OfType<MeshInstance3D>().Where(part => part != oven.Glow)
                .SelectMany(part => part.Mesh.GetFaces().Select(point => part.Transform * point)).ToArray();
            float reach = corners.Max(point => new Vector2(point.X, point.Z).Length());
            Require(reach <= BeehiveCokeOven.Footprint, $"The raking door, steps and masonry should fit the oven site. They reach {reach} m.");
            float radius = corners.Where(point => point.Y > 1.15f).Min(point => new Vector2(point.X, point.Z).Length());
            Require(radius is > .46f and < .48f, "The opening should stay clear for the loader all the way down to the bed.");
            Require(Mathf.IsEqualApprox(corners.Max(point => point.Y), BeehiveCokeOven.HatchHeight),
                "The top of the brickwork should meet the loader’s hands at the rim.");
        } finally { oven.Root.Free(); }
    }

    private static void CheckTheLoaderHoldsThePanAndClearsTheSteps() {
        foreach (var skin in new[] { ActorSkin.Player, ActorSkin.Worker }) {
            var rig = new ActorRig(skin);
            try {
                for (int frame = 0; frame <= 60 * BeehiveCokeOven.LoadingSeconds; frame++) {
                    var (root, pose, pan) = CokeOvenMotion.Load(frame / (60 * BeehiveCokeOven.LoadingSeconds), 0);
                    rig.Show(pose, null, false);
                    Require((root * rig.Fist(true)).DistanceTo(pan * CokeOvenMotion.LeftGrip) < .01f &&
                        (root * rig.Fist(false)).DistanceTo(pan * CokeOvenMotion.RightGrip) < .01f,
                        $"Both hands should meet the grips on the {skin}’s pan at frame {frame}.");
                    foreach (bool left in (System.ReadOnlySpan<bool>)[true, false]) {
                        var knee = root * rig.KneeJoint(left);
                        Require(knee.Z < -1f || knee.Y > 1.48f, $"The {skin}’s knee should clear the top step at frame {frame}.");
                    }
                }
            } finally { rig.Root.Free(); }
        }
    }

    private static void CheckTheDoorAndRakeStayInTheOperatorsHands() {
        foreach (var skin in new[] { ActorSkin.Player, ActorSkin.Worker }) {
            var rig = new ActorRig(skin);
            try {
                Vector3? lastElbow = null;
                for (int frame = 0; frame <= 60 * CokeOvenWindow.Seconds; frame++) {
                    float progress = frame / (60 * CokeOvenWindow.Seconds);
                    var (root, pose, door, rake) = CokeRakingMotion.Stroke(progress, 0);
                    rig.Show(pose, null, false);
                    var left = root * rig.Fist(true);
                    var right = root * rig.Fist(false);
                    var elbow = root * rig.Elbow(false);
                    Require(lastElbow == null || elbow.DistanceTo(lastElbow.Value) < .07f,
                        $"The {skin}’s elbow should follow the handle without a jump at frame {frame}.");
                    lastElbow = elbow;
                    Require(left.DistanceTo(rake * (Vector3.Up * .579f)) < .01f, $"The {skin} should hold the rake at frame {frame}.");
                    if (progress is <= .24f or >= .78f)
                        Require(right.DistanceTo(CokeRakingMotion.Hinge + door * CokeRakingMotion.Handle) < .01f,
                            $"The {skin} should turn the door by its handle at frame {frame}.");
                    if (progress is >= .37f and <= .66f)
                        Require(right.DistanceTo(rake * (Vector3.Up * .803f)) < .01f,
                            $"The {skin} should pull the rake with both hands at frame {frame}.");
                    var knee = door.Inverse() * (root * rig.KneeJoint(false) - CokeRakingMotion.Hinge);
                    var edge = new Vector2(knee.X + .07f, Mathf.Max(knee.Z - .752f, 0));
                    Require(edge.Length() > .1f, $"The door must clear the {skin}’s knee at frame {frame}.");
                }
            } finally { rig.Root.Free(); }
        }
        for (int i = 0; i < BeehiveCokeOven.CokePerBatch; i++) {
            var inside = CokeRakingMotion.Piece(i, .48f).Origin;
            var outside = CokeRakingMotion.Piece(i, .8f).Origin;
            Require(inside.X < 1.75f && inside.Y > .13f && outside.X > 1.91f && outside.Y < .13f,
                "The rake should draw each piece from inside the oven, over the sill and onto the paving stone.");
        }
    }

    private static void CheckFourPiecesDropThroughTheHatchInSuccession() {
        int last = -1;
        for (int piece = 0; piece < BeehiveCokeOven.CoalPerBatch; piece++) {
            int crossed = -1;
            var previous = CokeOvenMotion.Coal(piece, CokeOvenMotion.Tipped, 0);
            for (int frame = 1; frame <= 60 * CokeOvenMotion.PourEnds; frame++) {
                float time = frame / 60f;
                var now = CokeOvenMotion.Coal(piece, CokeOvenMotion.Tipped, time);
                Require(now.Origin.Y <= previous.Origin.Y, $"Piece {piece} should keep sliding or falling.");
                if (previous.Origin.Y > BeehiveCokeOven.HatchHeight && now.Origin.Y <= BeehiveCokeOven.HatchHeight) {
                    crossed = frame;
                    Require(new Vector2(now.Origin.X, now.Origin.Z).Length() < .38f, $"Piece {piece} should clear the inside edge of the brickwork.");
                    var falling = CokeOvenMotion.Coal(piece, CokeOvenMotion.Fall(time).Pan, time);
                    Require(now.IsEqualApprox(falling), "The falling worker’s pan should leave the released Coal behind.");
                }
                previous = now;
            }
            Require(crossed > last && previous.Origin.Y < .2f, $"Piece {piece} should cross the hatch in turn and reach the recessed bed.");
            last = crossed;
        }
    }

    private static void CheckTheWorkerBracesOnTheRimBeforeFallingThrough() {
        var pour = CokeOvenMotion.Load(BeehiveCokeOven.PourAt, 0);
        var start = CokeOvenMotion.Fall(0);
        Require(pour.Root.IsEqualApprox(start.Root) && pour.Pan.IsEqualApprox(start.Pan), "A slip should begin at the pour without a jump.");
        var rig = new ActorRig(ActorSkin.Worker);
        try {
            foreach (bool left in new[] { true, false }) {
                for (int frame = 0; frame <= 60 * CokeOvenMotion.Impact; frame++) {
                    var (root, pose, _) = CokeOvenMotion.Fall(frame / 60f);
                    rig.Show(pose, null, false);
                    var (toe, heel) = rig.BootSole(left);
                    Require(Mathf.Min((root * toe).Y, (root * heel).Y) >= BeehiveCokeOvenProp.Apron.X - .005f,
                        $"The worker’s boots should stay clear of the top step during the slip at frame {frame}.");
                }
                var impact = CokeOvenMotion.Fall(CokeOvenMotion.Impact);
                rig.Show(impact.Body, null, false);
                var hand = impact.Root * rig.Fist(left);
                float radius = new Vector2(hand.X, hand.Z).Length();
                Require(radius is > .469f and < .54f && Mathf.Abs(hand.Y - BeehiveCokeOven.HatchHeight) < .06f,
                    "Both hands should catch the brick rim at impact.");
            }
        } finally { rig.Root.Free(); }
    }

    private static void CheckTheTimberLimitRevealsARealTownOrderAndOneReadUnlocksBothPlans(GameData data) {
        const string book = Schematics.MetalworkingBook;
        var world = FundedWorld(data);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = post.Pos;
        Require(world.Goals.Status(GoalId.Metalworking) == GoalStatus.Hidden && !world.Buy(post, book, 1),
            "Town must refuse orders before the steel-support goal opens at the timber limit.");

        var mine = MineOreSteps.OpenIronMine(world);
        Give(world, "steel_pick");
        MineCaveInSteps.SetCaveInRolls(world);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        MineOreSteps.ExcavateAndCollectStone(world, mine, 67);
        Require(MinePassage.Length(mine) == 19.75f && world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Hidden
            && world.Goals.Status(GoalId.Metalworking) == GoalStatus.Hidden, "Both goals should stay hidden just before the timber limit.");
        MineOreSteps.ExcavateAndCollectStone(world, mine, 68);
        world.Player = post.Pos;
        Require(MinePassage.Length(mine) == 20 && world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Active
            && world.Goals.Status(GoalId.Metalworking) == GoalStatus.Active && !world.Schematics.MetalworkingOrdered,
            "The 20 m excavation should reveal Steel supports and Buy the book together.");
        Require(world.Buy(post, book, 1) && world.Schematics.MetalworkingOrdered && !world.Schematics.MetalworkingDelivered,
            "Buying the book should place a Town order without delivering it or granting the plan.");
        world.Deserialize(world.Serialize());
        post = world.Find(post.Id)!;
        UntilCartsReturn(world);
        Require(world.Schematics.MetalworkingDelivered && post.Output![book] == 1 && !world.Schematics.CanRead(book)
            && !world.Construction.PlanKnown(ThingKind.BeehiveCokeOven) && !world.Construction.PlanKnown(ThingKind.IndustrialCokeFurnace),
            "The delivered book must wait in the mailbox until carried and read.");
        Require(world.Transfer(post.Output!, world.Backpack, book, 1) == 1 && world.Schematics.CanRead(book),
            "The delivered book should become readable when carried.");
        world.Schematics.Read(book);
        Require(world.Schematics.HasRead(book) && !world.Schematics.CanRead(book) && world.Construction.PlanKnown(ThingKind.BeehiveCokeOven)
            && world.Construction.PlanKnown(ThingKind.IndustrialCokeFurnace),
            "A single read must teach the settlement both plans permanently.");
        world.Deserialize(world.Serialize());
        Require(world.Construction.PlanKnown(ThingKind.BeehiveCokeOven) && world.Construction.PlanKnown(ThingKind.IndustrialCokeFurnace),
            "Both learned plans must survive a reload.");
        Oven(world);
        Require(world.Goals.Status(GoalId.Metalworking) == GoalStatus.Completed, "Building the oven must complete the goal.");
    }

    private static void CheckOvenPlanNeedsItsSchematicAndLeavesRoomAtAllFourRotations(GameData data) {
        for (int turn = 0; turn < 4; turn++) {
            var world = EmptyWorld(data);
            Require(world.Construction.PlacementBlock(ThingKind.BeehiveCokeOven, OvenSite) == "This building needs its schematic.",
                "A build command cannot bypass a locked plan.");
            var oven = Oven(world, turn * (Mathf.Pi / 2));
            var exit = BeehiveCokeOven.Stand(oven);
            Require(!world.CanStand(oven.Pos.Lerp(exit, .86f)) && world.CanStandDry(exit),
                "The dome and its steps should block walking and leave the loading stand clear.");
            Give(world, data.Buildings[ThingKind.Chest].Cost);
            foreach (var stand in new[] { exit, CokeOvenWindow.At(oven) }) {
                Require(world.CanStandDry(stand), "The loading steps and bottom window must both be accessible.");
                Vector2 blocking = stand + (stand - oven.Pos).Normalized() * .76f;
                world.Player = blocking + Vector2.Right * 2;
                Require(world.Construction.PlacementBlock(ThingKind.Chest, blocking) != null,
                    "A new solid building should not block either oven approach.");
            }
        }
    }

    private static void CheckTheOvenLeavesEveryoneAndTheArrivalPointClear(GameData data) {
        const ThingKind kind = ThingKind.BeehiveCokeOven;
        var world = EmptyWorld(data);
        LearnOvenPlan(world);
        Give(world, data.Buildings[kind].Cost);
        world.Player = OvenSite + Vector2.Left * 3;
        Require(world.Construction.PlacementBlock(kind, OvenSite) == null, "The whole site should start clear.");
        Require(world.Construction.Build(kind, Terrain.Spawn + Vector2.Up * 2) == null, "The steps must leave the arrival point clear.");
        world.Player = OvenSite + Vector2.Down * 2;
        Require(world.Construction.Build(kind, OvenSite) == null, "The steps must not trap the builder.");
        AddWorker(world, world.Player);
        world.Player = OvenSite + Vector2.Left * 3;
        Require(world.Construction.Build(kind, OvenSite) == null, "The steps must not trap a worker.");
        Require(world.Backpack["stone_brick"] == 24 && world.Backpack["iron_bar"] == 4, "Blocked placement should spend no materials.");
    }

    private static void CheckTheOvenUsesTheSettlementsOwnedLand(GameData data) {
        const ThingKind kind = ThingKind.BeehiveCokeOven;
        var world = EmptyWorld(data);
        LearnOvenPlan(world);
        Give(world, data.Buildings[kind].Cost);
        SetCoins(world, 5_000);
        world.Player = BadlandsTerrain.Point(8, 36);
        world.Look();
        var site = BadlandsTerrain.Point(10, 33).Round();

        Require(world.Construction.PlacementBlock(kind, site) == LandClaims.OutsideOwnedLand && world.Construction.Build(kind, site) == null,
            "The learned plan must still be refused on State property.");
        Require(world.Backpack["stone_brick"] == 24 && world.Backpack["iron_bar"] == 4,
            "An oven refused on State property must leave its materials in the backpack.");
        Require(world.LandClaims.Buy(2, site), "The player should be able to buy the claim where the oven was refused.");
        world.Deserialize(world.Serialize());
        Require(world.Construction.Build(kind, site) != null, "The bought claim must let the oven go up after reloading.");
    }

    private static void CheckLargeStructuresLeaveTheOvenLoadingStandClear() {
        const ThingKind kind = ThingKind.BeehiveCokeOven;
        var workshop = new Vector2(0, -WorkshopSite.HalfLength - 2.5f);
        var pier = new Vector2(0, -4.6f);
        Require(WorkshopSite.Overlaps(Vector2.Zero, 0, kind, workshop, 0)
            && !WorkshopSite.Overlaps(Vector2.Zero, 0, kind, workshop, Mathf.Pi),
            "A Workshop must leave room for the loading stand as well as the dome.");
        Require(PierSite.OverlapsSite(Vector2.Zero, 0, pier, kind, 0)
            && !PierSite.OverlapsSite(Vector2.Zero, 0, pier, kind, Mathf.Pi),
            "A Pier must leave room for the loading stand as well as the dome.");
    }

    private static void CheckAnExistingSettlementLoadsWithoutOvenState(GameData data) {
        var world = EmptyWorld(data);
        var chest = world.Add(ThingKind.Chest, OvenSite);
        chest.Inventory.Add("coal", 4);
        var worker = AddWorker(world, OvenSite + Vector2.Right * 2, WorkerTier.Motivated);
        world.SetDuty(worker, chest, JobKind.Haul, true);

        // An oven-free settlement writes the same save fields that main wrote before this feature.
        string save = world.Serialize();
        Require(!save.Contains("\"CokeOvenLoading\""), "An oven-free save should omit the new loading field.");
        world.Deserialize(save);
        var loaded = world.Workers.Single(w => w.Id == worker.Id);
        Require(world.Find(chest.Id)?.Inventory["coal"] == 4 && loaded.Tier == WorkerTier.Motivated
            && World.HasDuty(loaded, chest.Id, JobKind.Haul), "Existing items, worker tiers and jobs should survive the read.");
        Require(world.Goals.Status(GoalId.Metalworking) == GoalStatus.Hidden, "Existing saves should start with Metalworking locked.");
    }

    private static void CheckSixSecondLoadStartsTheBatchAtThePour(GameData data) {
        var world = EmptyWorld(data);
        var oven = Oven(world);
        world.Player = BeehiveCokeOven.Stand(oven);
        LoadCoal(world, oven);
        world.CokeOven.Load(oven);
        SafeTick(world, 3);
        Require(!oven.Processing && oven.Inventory["coal"] == 4, "The pan should still hold all four Coal on the climb.");
        SafeTick(world, 2.9f);
        Require(oven.Processing && oven.Inventory["coal"] == 0 && oven.CokeOvenLoading != null,
            "The batch should already be running while the loader steps back down.");
        SafeTick(world, .2f);
        Require(oven.CokeOvenLoading == null, "The loader should finish the descent after six seconds.");
        SafeTick(world, 23.5f - oven.Progress);
        Require(oven.Inventory["coke"] == 0, "The batch should still be firing half a second before it finishes.");
        SafeTick(world, .75f);
        Require(oven.Inventory["coke"] == 3, "The batch should finish 24 seconds after the pour.");
    }

    private static void CheckAPlayerCanLoadTheHatchAndTheBatchFinishesDuringAbsence(GameData data) {
        var world = EmptyWorld(data);
        var oven = Oven(world);
        world.Player = BeehiveCokeOven.Stand(oven);
        LoadCoal(world, oven);
        SafeTick(world, 5);
        Require(!oven.Processing && oven.Inventory["coal"] == 4, "Coal at the steps must wait for a loader.");

        world.CokeOven.Load(oven);
        WaitForLoading(world, oven);
        world.Player = OvenSite + Vector2.Right * 3;
        SafeTick(world, 4);
        Require(oven.CokeOvenLoading == null && !oven.Processing && oven.Inventory["coal"] == 4,
            "Walking away mid-load should leave the batch of Coal at the steps.");

        world.Player = BeehiveCokeOven.Stand(oven);
        world.CokeOven.Load(oven);
        WaitForLoading(world, oven);
        world.Deserialize(world.Serialize());
        oven = world.Find(oven.Id)!;
        SafeTick(world, 4, until: () => oven.Processing);
        Require(oven.Processing && oven.Inventory["coal"] == 0, "Loading from a save should start the batch and spend just one load of Coal.");
        world.Player += Vector2.Right * 12;
        world.Deserialize(world.Serialize());
        oven = world.Find(oven.Id)!;
        WaitForCoke(world, oven);
        world.Player = BeehiveCokeOven.Stand(oven);
        world.Collect(oven);
        Require(oven.CokeOvenRaking == null && oven.Inventory["coke"] == 3, "Coke cannot come out through the loading steps.");
        world.Player = CokeOvenWindow.At(oven);
        world.Collect(oven);
        SafeTick(world, 2.8f);
        Require(oven.CokeOvenRaking is { Progress: > .9f } && oven.Inventory["coke"] == 3, "The Coke should wait until the door closes.");
        SafeTick(world, .3f);
        Require(world.Backpack["coke"] == 3 && oven.Inventory["coke"] == 0, "Three seconds at the bottom window should collect the finished Coke.");
    }

    private static void CheckAGuestCanLoadOnArrivalAndCancelByMovingAgain(GameData data) {
        var world = EmptyWorld(data);
        var oven = Oven(world);
        var stand = BeehiveCokeOven.Stand(oven);
        oven.Inventory.Add("coal", 4);
        var guest = world.Arrive("loader", 21);
        world.As(guest, () => world.Player = stand + Vector2.Down);

        // The action reports the guest's final position before the host processes the load command.
        world.As(guest, () => world.MoveTo(stand));
        world.Run(guest, new Command(Verb.LoadCokeOven, oven.Id, 0, "", 0, default));
        Require(oven.CokeOvenLoading is { OperatorId: 21 }, "The host should accept the load as the guest reaches the stand.");
        SafeTick(world, .25f);
        Require(oven.CokeOvenLoading is { OperatorId: 21, Progress: > 0 }, "The host should keep loading after the guest's arrival tick.");

        world.As(guest, () => world.MoveTo(stand + Vector2.Down * .1f));
        SafeTick(world, .25f);
        Require(oven.CokeOvenLoading == null && !oven.Processing && oven.Inventory["coal"] == 4,
            "Moving again before the pour should cancel loading and leave all four Coal, even while the guest remains within reach.");
    }

    private static void CheckAWorkerHaulsCoalAndCokeAtEveryOvenRotation(GameData data) {
        for (int turn = 0; turn < 4; turn++) {
            var world = EmptyWorld(data);
            var oven = Oven(world, turn * (Mathf.Pi / 2));
            var stand = BeehiveCokeOven.Stand(oven);
            var outward = (stand - oven.Pos).Normalized();
            var chest = TakeEverything(world, world.Add(ThingKind.Chest, stand + outward * 3));
            chest.Inventory.Add("coal", 4);
            var hauler = AddWorker(world, chest.Pos + outward);
            world.SetDuty(hauler, oven, JobKind.Haul, true);

            SafeTick(world, 15, until: () => oven.Inventory["coal"] == 4);
            Require(oven.Inventory["coal"] == 4 && chest.Inventory["coal"] == 0,
                $"A hauler should bring four Coal to the oven at rotation {turn}. Worker status: {hauler.Status}.");
            world.Player = stand;
            world.CokeOven.Load(oven);
            SafeTick(world, 42, until: () => oven.CokeOvenRaking is { Progress: > .1f });
            Require(oven.CokeOvenRaking is { Worker: true } && hauler.Pos.DistanceTo(CokeOvenWindow.At(oven)) < .2f,
                $"A hauler should reach the bottom window at rotation {turn}. Worker status: {hauler.Status}.");
            SafeTick(world, 2);
            Require(oven.Inventory["coke"] == 3 && hauler.Bag["coke"] == 0, "The hauler must finish raking before taking the Coke.");
            SafeTick(world, 12, until: () => chest.Inventory["coke"] == 3);
            Require(chest.Inventory["coke"] == 3 && oven.Inventory["coke"] == 0,
                $"A hauler should carry all three Coke from the oven at rotation {turn}. Worker status: {hauler.Status}.");
        }
    }

    private static void CheckTheBottomWindowCannotBeReachedThroughAChest(GameData data) {
        var world = EmptyWorld(data);
        var oven = Oven(world);
        oven.Inventory.Add("coke", 3);
        var window = CokeOvenWindow.At(oven);
        var beside = window + Vector2.Down * .09f;
        // The path between two open spots grazes the chest, as can happen in an older yard.
        var chest = world.Add(ThingKind.Chest, window + new Vector2(.449f, .045f));
        Require(world.CanStand(window) && world.CanStand(beside) && !world.CanStand(window.Lerp(beside, .5f)),
            "The chest rim should divide the two spots.");
        world.Player = beside;
        world.Collect(oven);
        Require(oven.CokeOvenRaking == null, "A nearby player must still walk around the chest.");
        var worker = AddWorker(world, beside);
        TakeEverything(world, world.Add(ThingKind.Chest, window + Vector2.Down * 3));
        world.SetDuty(worker, oven, JobKind.Haul, true);
        world.Tick(1f / 60);
        Require(oven.CokeOvenRaking == null, "A nearby worker must still walk around the chest.");
        RemoveThings(world, t => t == chest);
        SafeTick(world, 7, until: () => worker.Bag["coke"] == 3);
        Require(worker.Bag["coke"] == 3, "The hauler should collect the same stock once the way is open.");
    }

    private static void CheckAnInterruptedHaulLeavesCokeAtTheWindow(GameData data) {
        var world = EmptyWorld(data);
        var oven = Oven(world);
        oven.Inventory.Add("coke", 3);
        var window = CokeOvenWindow.At(oven);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, window + Vector2.Right * 3));
        var worker = AddWorker(world, window);
        world.SetDuty(worker, oven, JobKind.Haul, true);
        SafeTick(world, 2, until: () => oven.CokeOvenRaking is { Progress: > .3f });
        Require(oven.CokeOvenRaking is { Worker: true }, "The hauler should have the door open.");
        world.SetDuty(worker, oven, JobKind.Haul, false);
        SafeTick(world, 3);
        Require(oven.CokeOvenRaking == null && oven.Inventory["coke"] == 3 && worker.Bag["coke"] == 0 && chest.Inventory["coke"] == 0,
            "Removing Haul before the door closes should release the window and leave all the Coke in the oven.");
    }

    private static void CheckOnlyOnePlayerCanRakeAndResumeAtTheBottomWindow(GameData data) {
        var world = EmptyWorld(data);
        world.Vacate();
        world.Claim("owner");
        var owner = world.Arrive("owner", 21);
        var oven = Oven(world);
        oven.Inventory.Add("coke", 3);
        var window = CokeOvenWindow.At(oven);
        world.Player = window + Vector2.Right;
        world.MoveTo(window);
        world.Run(owner, new Command(Verb.Collect, oven.Id, 0, "", 2, default));
        SafeTick(world, .3f);
        Require(oven.CokeOvenRaking is { OperatorId: 21, Progress: > 0 }, "A guest can start raking on arrival.");
        world.MoveTo(window + Vector2.Right * .1f);
        SafeTick(world, .2f);
        Require(oven.CokeOvenRaking == null && oven.Inventory["coke"] == 3, "Moving again cancels the stroke without taking Coke.");
        world.Player = window;
        world.Collect(oven, 2);
        SafeTick(world, 1.5f);
        world.Deserialize(world.Serialize());
        world.Vacate();
        world.Claim("owner");
        oven = world.Find(oven.Id)!;
        var neighbor = world.Arrive("neighbor", 21);
        world.Player = window;
        SafeTick(world, 2);
        Require(oven.CokeOvenRaking is { OperatorId: 0 } && oven.Inventory["coke"] == 3, "A reused peer ID cannot finish the owner's stroke.");
        owner = world.Arrive("owner", 42);
        world.As(neighbor, () => {
            world.Collect(oven);
            int at = oven.Inventory.Layout.FindIndex(slot => slot.Item == "coke");
            world.Hold(oven.Inventory, at, 3);
            world.Transfer(oven.Inventory, world.Backpack, "coke", 3);
            world.TransferSlot(oven.Inventory, neighbor.Backpack, at, 0, "coke", 3);
        });
        Require(oven.CokeOvenRaking is { OperatorId: 42 } && oven.Inventory.Free("coke") == 3,
            "A second player cannot interrupt the operator or bypass the window with a stack move.");
        SafeTick(world, 1.7f);
        Require(owner.Backpack["coke"] == 2 && neighbor.Backpack["coke"] == 0 && oven.Inventory["coke"] == 1,
            "Only the original operator gets the requested amount after the remaining stroke.");
    }

    private static void CheckASavedLoadResumesForTheSamePlayerOnANewPeer(GameData data) {
        var world = EmptyWorld(data);
        world.Vacate();
        world.Claim("owner");
        world.Arrive("owner", 21);
        var oven = Oven(world);
        var stand = BeehiveCokeOven.Stand(oven);
        world.Player = stand;
        LoadCoal(world, oven);
        world.CokeOven.Load(oven);
        WaitForLoading(world, oven);
        float progress = oven.CokeOvenLoading!.Value.Progress;
        Require(progress < BeehiveCokeOven.PourAt, "Save the loader before the Coal is tipped.");

        world.Deserialize(world.Serialize());
        world.Vacate();
        world.Claim("owner");
        oven = world.Find(oven.Id)!;
        var neighbor = world.Arrive("neighbor", 21);
        world.Player = stand;
        SafeTick(world, .5f);
        Require(oven.CokeOvenLoading?.Progress == progress && oven.Inventory["coal"] == 4,
            "A neighbor using the old peer ID at the stand must not advance the owner's saved load.");
        world.Depart(neighbor.Id);
        var owner = world.Arrive("owner", 42);
        Require(owner.Pos == stand, "The saved loader should return to the loading steps.");
        SafeTick(world, .25f);
        Require(oven.CokeOvenLoading is { OperatorId: 42 } load && load.Progress > progress,
            "The loader on a new peer ID should continue their saved progress.");
        WaitForCoke(world, oven);
        Require(oven.BatchNumber == 1 && oven.Inventory["coal"] == 0, "A resumed load should spend Coal once.");
    }

    private static void CheckAResumedPourSpendsCoalOnlyOnce(GameData data) {
        var world = EmptyWorld(data);
        world.Vacate();
        world.Claim("owner");
        world.Arrive("owner", 21);
        var oven = Oven(world);
        world.Player = BeehiveCokeOven.Stand(oven);
        LoadCoal(world, oven, 8);
        world.CokeOven.Load(oven);
        SafeTick(world, 4, until: () => oven.Processing);
        Require(oven.CokeOvenLoading is { Progress: >= BeehiveCokeOven.PourAt } && oven.Inventory["coal"] == 4,
            "Save after one load has tipped through the hatch.");

        world.Deserialize(world.Serialize());
        world.Vacate();
        world.Claim("owner");
        world.Arrive("owner", 42);
        oven = world.Find(oven.Id)!;
        SafeTick(world, .25f);
        Require(oven.CokeOvenLoading is { OperatorId: 42 }, "The same loader should finish stepping back from the hatch.");
        WaitForCoke(world, oven);
        Require(oven.BatchNumber == 1 && oven.Inventory["coal"] == 4, "Resuming after the pour must leave the second load untouched.");
    }

    private static void CheckAWorkerBesideTheSmallerOvenCanStillReachTheSteps(GameData data) {
        var world = EmptyWorld(data);
        var oven = Oven(world);
        LoadCoal(world, oven);
        var worker = Loader(world, oven, WorkerTier.Skilled, fall: false);
        // A worker beside the original 1.37 m footprint could stand here on the way to the steps.
        worker.Pos = oven.Pos + Vector2.Right * 1.41f;
        world.Deserialize(world.Serialize());
        oven = world.Find(oven.Id)!;
        SafeTick(world, 12, until: () => oven.Processing);
        Require(oven.Processing, $"The saved worker should reach the new steps. {world.Workers.Single().Status}.");
    }

    private static void CheckTheFirstOvenSavesStillResumeAnIdentifiableLoader(GameData data) {
        var world = EmptyWorld(data);
        world.Vacate();
        world.Arrive("owner", 21);
        var oven = Oven(world);
        world.Player = BeehiveCokeOven.Stand(oven);
        LoadCoal(world, oven);
        world.CokeOven.Load(oven);
        WaitForLoading(world, oven);
        // The smaller oven put its loading stand 1.57 m from the center.
        world.Player = oven.ToWorld(new Vector2(0, 1.57f));
        world.Deserialize(SaveWithoutPlayerLoadLink(world, "owner"));
        world.Vacate();
        world.Arrive("owner", 42);
        oven = world.Find(oven.Id)!;
        SafeTick(world, .25f);
        Require(world.Player == BeehiveCokeOven.Stand(oven) && oven.CokeOvenLoading is { OperatorId: 42 },
            "A legacy save should resume its uniquely identifiable loader at the new steps.");
    }

    private static void CheckStartingANewLoadDiscardsAnAbsentPlayersProgress(GameData data) {
        var world = EmptyWorld(data);
        world.Vacate();
        world.Arrive("owner", 21);
        var oven = Oven(world);
        var stand = BeehiveCokeOven.Stand(oven);
        world.Player = stand;
        LoadCoal(world, oven);
        world.CokeOven.Load(oven);
        WaitForLoading(world, oven);
        world.Depart(21);

        var neighbor = world.Arrive("neighbor", 21);
        world.Player = stand;
        world.CokeOven.Load(oven);
        Require(oven.CokeOvenLoading is { OperatorId: 21, Progress: 0 } && oven.Inventory["coal"] == 4,
            "An explicit new load should start over, without spending Coal or using the absent player's progress.");
        world.Arrive("owner", 42);
        WaitForCoke(world, oven);
        Require(world.PlayerById(neighbor.Id)?.LoadingCokeOvenId == 0 && oven.BatchNumber == 1, "The fresh load should finish once.");
    }

    private static void CheckOrdinaryWorkersCanLoadTheHatchOrFall(GameData data) {
        var world = EmptyWorld(data);
        var oven = Oven(world);
        world.Player = BeehiveCokeOven.Stand(oven);
        LoadCoal(world, oven);
        var surviving = Loader(world, oven, WorkerTier.Base, fall: false);
        WaitForLoading(world, oven);
        WaitForCoke(world, oven);
        Require(world.Workers.Contains(surviving), "An ordinary worker should survive a safe loading attempt.");

        world.SetDuty(surviving, oven, JobKind.LoadCokeOven, false);
        LoadCoal(world, oven);
        var falling = Loader(world, oven, WorkerTier.Motivated, fall: true);
        WorkerSafetyIncident? shown = null;
        world.WorkerSafety.Incident += incident => shown = incident;
        SafeTick(world, 9, until: () => shown != null);
        Require(shown is { } report && report.OperatorId == falling.Id && report.Cue == BeehiveCokeOven.FallCue
            && report.Sound.Length > 0 && report.Message.Contains("died.") && !world.Workers.Contains(falling),
            "A slip must send the fall, sound and death through worker safety and remove the worker.");
        Require(!oven.Processing && oven.Inventory["coke"] == 3 && oven.Inventory["coal"] == 0
            && world.ThingsOf(ThingKind.HumanCorpse).Count == 0, "The failed load must not make Coke or leave a recoverable body.");
        world.Deserialize(world.Serialize());
        Require(world.Workers.Count == 1, "The fatal outcome must persist across a save and reload.");
    }

    private static void CheckASkilledWorkerLoadsSafelyEvenOnTheFatalDraw(GameData data) {
        var world = EmptyWorld(data);
        var oven = Oven(world);
        world.Player = BeehiveCokeOven.Stand(oven);
        LoadCoal(world, oven);
        var worker = Loader(world, oven, WorkerTier.Skilled, fall: true);
        int incidents = 0;
        world.WorkerSafety.Incident += _ => incidents++;
        WaitForLoading(world, oven);
        WaitForCoke(world, oven);
        Require(incidents == 0 && world.Workers.Contains(worker) && worker.Health == 100,
            "A Skilled operator must finish a load that would have killed an ordinary worker.");
    }
}
