using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static SetupSteps;
using static WorldSteps;

internal static class IndustrialCokeFurnaceChecks {
    internal static void Run(GameData data) {
        Test(CheckHaulerCanCollectCokeWhileTheOvenLoaderWaitsAtTheSteps, data);
        Test(CheckHaulerCannotCollectCokeThroughAnObstruction, data);
        Test(CheckFatalSpillNamesTheBurnAndLeavesARecoveryBox, data);
        Test(CheckFurnacePlacementLeavesRoomForTheMoldAndTwoCarriers, data);
        Test(CheckThePanHoldsOneWholeIngotPerSteelBar, data);
        Test(CheckTheChargeTravelsFromPanToMold, data);
        Test(CheckTheOperatorWalksAroundTheLadleAndMold, data);
        Test(CheckTheWorkerWalksClearOfTheMoldDuringMelting, data);
        Test(CheckWalkingAwayLeavesTheLadleFullWithoutPouringAgain, data);
        Test(CheckSpilledSteelFallsIntoTheMoldBeforeOverflowing, data);
        Test(CheckSpilledSteelReachesTheGroundBeforeHeatingOldWaste, data);
        Test(CheckFurnaceFitsTheBuildingTriangleCeiling);
        Test(CheckTheLadleHasAnAxleOutToTheCrank);
        Test(CheckTheSteelStaysLevelAndRunsOverTheLip);
        Test(CheckThePlayerRefillsAndPoursAHeavySteelBeamAfterReloading, data);
        Test(CheckAPlayerCanRemeltTheDefectiveCastingWithoutMoreSteelBars, data);
        Test(CheckASpillBurnsTheOperatorAndAnyoneNearbyAndLeavesSteelWaste, data);
        Test(CheckASkilledWorkerPreventsBothBurnsAndSpills, data);
        Test(CheckAHaulerMovesFinishedCokeIntoTheFurnaceAndCarriesOutSteelWaste, data);
        Test(CheckRefillingCanBurnAPlayerAndKeepsTheCharge, data);
        Test(CheckFurnaceRefillTicksAllocateNothing, data);
    }

    private static void CheckHaulerCanCollectCokeWhileTheOvenLoaderWaitsAtTheSteps(GameData data) {
        foreach (float rotation in new[] { 0f, Mathf.Pi }) {
            var world = EmptyWorld(data);
            CokeOvenSteps.LearnOvenPlan(world);
            var site = CokeOvenSteps.OvenSite;
            var rear = Vector2.Up.Rotated(rotation);
            var oven = PlaceBuilding(world, ThingKind.BeehiveCokeOven, site + rear * 6, rotation);
            var furnace = PlaceBuilding(world, ThingKind.IndustrialCokeFurnace, site, rotation);
            var stock = TakeEverything(world, PlaceBuilding(world, ThingKind.Chest, site + rear * 4 + Vector2.Right * 2.75f));
            stock.Inventory.Add(IndustrialCokeFurnace.SteelBar, 6);
            var stand = BeehiveCokeOven.Stand(oven);
            // At the half turn the usual waiting area is already by the steps.
            // For the unturned oven a nearby Trading post keeps the operator there.
            if (rotation == 0) PlaceBuilding(world, ThingKind.Signpost, stand + new Vector2(-1.8f, .09f));
            world.Player = stand;
            CokeOvenSteps.LoadCoal(world, oven);
            var loader = AddWorker(world, stand, WorkerTier.Skilled);
            world.SetDuty(loader, oven, JobKind.LoadCokeOven, true);
            var hauler = AddWorker(world, stock.Pos);
            world.SetDuty(hauler, furnace, JobKind.Haul, true);

            SafeTick(world, 55, until: () => furnace.Inventory[BeehiveCokeOven.Coke] == BeehiveCokeOven.CokePerBatch);
            Require(oven.Rounds == 1 && furnace.Inventory[IndustrialCokeFurnace.SteelBar] == 6
                && furnace.Inventory[BeehiveCokeOven.Coke] == BeehiveCokeOven.CokePerBatch && oven.Inventory[BeehiveCokeOven.Coke] == 0,
                $"The hauler should deliver all the oven's Coke at rotation {rotation}. {hauler.Status}, {hauler.Pos.DistanceTo(stand):0.000} m from the oven steps.");
            Require(World.HasDuty(loader, oven.Id, JobKind.LoadCokeOven) && loader.Pos.DistanceTo(stand) < 1,
                $"The operator should stay assigned by the steps at rotation {rotation}. {loader.Pos.DistanceTo(stand):0.000} m from the steps.");
        }
    }

    private static void CheckHaulerCannotCollectCokeThroughAnObstruction(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        var oven = world.Add(ThingKind.BeehiveCokeOven, furnace.Pos + Vector2.Right * 5);
        oven.Inventory.Add(BeehiveCokeOven.Coke, BeehiveCokeOven.CokePerBatch);
        var stand = BeehiveCokeOven.Stand(oven);
        var blockedSide = stand + Vector2.Right * .18f;
        // Put a chest across the short reach to the loading steps, leaving both ends open.
        var chest = world.Add(ThingKind.Chest, stand + new Vector2(.09f, .4475f));
        Require(world.CanStand(stand) && world.CanStand(blockedSide) && !world.CanStand(stand.Lerp(blockedSide, .5f)),
            "The short route to the steps should cross the chest's solid footprint.");
        var hauler = AddWorker(world, blockedSide);
        world.SetDuty(hauler, furnace, JobKind.Haul, true);
        world.Tick(1f / 60);
        Require(oven.Inventory[BeehiveCokeOven.Coke] == 3 && hauler.Bag[BeehiveCokeOven.Coke] == 0,
            "The hauler must walk around an obstruction before collecting Coke they can reach across it.");
        RemoveThings(world, t => t == chest);
        SafeTick(world, 15, until: () => furnace.Inventory[BeehiveCokeOven.Coke] == 3);
        Require(furnace.Inventory[BeehiveCokeOven.Coke] == 3, "Once the route is clear, the hauler should deliver the same Coke.");
    }

    private static void CheckFatalSpillNamesTheBurnAndLeavesARecoveryBox(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill);
        StockFurnace(world, furnace);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        var messages = new List<string>();
        world.Notify += messages.Add;
        SetNeeds(world, health: 20);
        Start(world, furnace, CastingAction.Pour);
        for (int i = 0; i < 180 && !world.Dead; i++) world.Tick(1f / 60);
        Require(world.Dead && furnace.Inventory[IndustrialCokeFurnace.Waste] == 1 && world.ThingsOf(ThingKind.Grave).Count == 1,
            "A fatal spill should leave one recovery box and one Steel waste.");
        Require(messages.Any(message => message.StartsWith("You died from burns. Your belongings are in a recovery box")),
            "The victim's respawn notice should say they died from burns.");
        world.Deserialize(world.Serialize());
        Require(world.Dead && world.ThingsOf(ThingKind.Grave).Count == 1, "Reloading should keep the respawn timer and recovery box.");
    }

    private static void CheckFurnacePlacementLeavesRoomForTheMoldAndTwoCarriers(GameData data) {
        var world = EmptyWorld(data);
        const ThingKind kind = ThingKind.IndustrialCokeFurnace;
        var at = CokeOvenSteps.OvenSite;
        Require(world.Construction.PlacementBlock(kind, at) == "This building needs its schematic.",
            "The Industrial coke furnace may not be placed before reading the Metalworking book.");
        world.Schematics.ReachTimberLimit();
        Give(world, Schematics.MetalworkingBook);
        TemporarilyDiscover(world, Schematics.MetalworkingBook);
        world.Schematics.Read(Schematics.MetalworkingBook);
        world.Player = at + Vector2.Down * 3;
        for (int turn = 0; turn < 4; turn++) {
            Give(world, data.Buildings[kind].Cost);
            var furnace = world.Construction.Build(kind, at, turn * Mathf.Pi / 2);
            Require(furnace != null, "A known furnace plan should fit on the clearing at every quarter turn.");
            var mold = IndustrialCokeFurnace.MoldAt(furnace);
            var load = HeavyLoad.Of(ThingKind.SteelBeam)!.Value;
            var clearance = new CarryClearance(world, load);
            Require(clearance.Fits(new(mold, furnace.Rotation)) &&
                clearance.Between(new(mold, furnace.Rotation), new(furnace.ToWorld(new Vector2(0, 2.0f)), furnace.Rotation)),
                "The mold must leave room to lift a full beam from both ends and carry it forward.");
            Require(world.CanStandDry(IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill))
                && world.CanStandDry(IndustrialCokeFurnace.Stand(furnace, CastingAction.Pour))
                && !world.CanStand(furnace.ToWorld(IndustrialCokeFurnace.BodyCenter)), "Both work spots should be open and the furnace itself solid.");
            Require(world.Construction.Dismantle(furnace), "The empty furnace can be taken down.");
        }
    }

    private static void CheckTheOperatorWalksAroundTheLadleAndMold(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        foreach (int turn in new[] { 0, 1, 2, 3 }) {
            furnace.Rotation = turn * Mathf.Pi / 2;
            var refill = IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill);
            var pour = IndustrialCokeFurnace.Stand(furnace, CastingAction.Pour);
            foreach (var (from, to) in new[] { (refill, pour), (pour, refill) }) {
                var route = new List<Vector2>();
                var search = new WalkSearch(world);
                var result = search.Begin(from, to, route, true, LedgeRule.Person, wholeWalk: true);
                while (result == WalkSearch.Result.Searching) result = search.Continue(route, 256);
                Require(result == WalkSearch.Result.Found && route[^1] == to, "Both work spots should remain reachable.");
                var previous = from;
                foreach (var next in route) {
                    for (int sample = 0; sample < 30; sample++) {
                        var at = (previous.Lerp(next, sample / 30f) - furnace.Pos).Rotated(-furnace.Rotation);
                        Require(Mathf.Abs(at.X) > .97f || at.Y < -1.24f || at.Y > .85f, $"The walk should clear the chamber and ladle at {at}.");
                        Require(Mathf.Abs(at.X) > 1.69f || at.Y < .72f || at.Y > 1.37f, $"The walk should clear the mold at {at}.");
                    }
                    previous = next;
                }
            }
        }
    }

    private static void CheckTheWorkerWalksClearOfTheMoldDuringMelting(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.IndustrialCokeFurnace, Terrain.Spawn + Vector2.Up * 3);
        StockFurnace(world, furnace);
        world.Player = furnace.Pos + Vector2.Left * 4;
        var worker = AssignOperator(world, furnace, WorkerTier.Skilled);
        bool waited = false;
        for (int frame = 0; frame < 28 * 30 && furnace.Casting?.Phase != CastingPhase.Pouring; frame++) {
            world.Tick(1f / 30);
            var at = worker.Pos - furnace.Pos;
            Require(Mathf.Abs(at.X) > 1.69f || at.Y < .72f || at.Y > 1.37f, $"The waiting worker walked through the mold at {at}.");
            waited |= furnace.Casting?.Phase == CastingPhase.Melting && worker.Pos.DistanceTo(Terrain.Spawn) <= World.WalkReach;
        }
        Require(waited && furnace.Casting?.Phase == CastingPhase.Pouring, "The worker should reach the waiting spot and come back to pour.");
    }

    private static void CheckThePanHoldsOneWholeIngotPerSteelBar(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        var prop = new IndustrialCokeFurnaceProp();
        try {
            int charge = world.CokeFurnace.Pattern(furnace).SteelBars;
            var bars = ModelSteps.AllMeshes(prop.PanBars);
            for (int count = 1; count <= charge; count++) {
                furnace.Inventory.Add(IndustrialCokeFurnace.SteelBar, 1);
                prop.Motion.Show(prop, furnace, CastingOutcome.Sound, 0, false);
                var loaded = bars.Where(bar => bar.Visible).ToArray();
                Require(prop.PanBars.Visible && loaded.Length == count, $"Steel bars on the pan should match the {count} in inventory. Found {loaded.Length}.");
                foreach (var bar in loaded) {
                    var size = (bar.Transform * bar.Mesh.GetAabb()).Size;
                    Require(bar.Mesh == IngotShape.Mesh && Mathf.IsEqualApprox(Mathf.Max(size.X, size.Z), .5f),
                        "The pan should hold the same full-length ingots as a stockpile.");
                }
            }
        } finally { prop.Root.Free(); }
    }

    private static void CheckTheChargeTravelsFromPanToMold(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace, coke: 2);
        var prop = new IndustrialCokeFurnaceProp();
        try {
            prop.Motion.Show(prop, furnace, CastingOutcome.Sound, 0, false);
            var dock = prop.Pan.Transform;
            Require(prop.Pan.Visible && prop.PanBars.Visible && prop.PanCoke.Visible, "The loaded pan should already rest on the chute.");
            Start(world, furnace, CastingAction.Refill);
            var previous = dock.Origin;
            float heat = 0;
            bool lifted = false, feeding = false;
            var bars = ModelSteps.AllMeshes(prop.PanBars);
            var last = bars.Select(bar => bar.Position).ToArray();
            for (int frame = 0; frame < 210; frame++) {
                world.Tick(1f / 60);
                prop.Motion.Show(prop, furnace, CastingOutcome.Sound, 1f / 60, true);
                float next = prop.Heat(furnace, true, 1f / 60);
                Require(next >= heat && next - heat < .06f, "The fire should brighten gradually as melting begins.");
                heat = next;
                Require(prop.Pan.Visible && previous.DistanceTo(prop.Pan.Position) < .025f, "The pan must stay in view as it lifts, tips and returns.");
                previous = prop.Pan.Position;
                lifted |= previous.Y > dock.Origin.Y + .12f;
                int visible = 0;
                for (int i = 0; i < bars.Count; i++) {
                    var bar = bars[i];
                    if (bar.Visible) {
                        visible++;
                        Require(bar.Position.DistanceTo(last[i]) < .04f, "A Steel bar should slide down the pan without jumping.");
                        last[i] = bar.Position;
                    } else {
                        var tail = prop.Pan.Transform * (last[i] + Vector3.Back * .25f);
                        Require(tail.Z <= IndustrialCokeFurnaceProp.PanHinge.Z, "A whole Steel bar should clear the opening before leaving view.");
                    }
                }
                feeding |= visible > 0 && visible < bars.Count;
            }
            Require(feeding && heat == 1 && lifted && prop.Pan.Transform.IsEqualApprox(dock) && !prop.PanBars.Visible && !prop.PanCoke.Visible,
                "The empty pan should be back on the same guides before the operator lets go.");
            Require(furnace.Inventory[BeehiveCokeOven.Coke] == 1, "Spare Coke should stay in storage during melting.");
            ReachPour(world, furnace);
            Start(world, furnace, CastingAction.Pour);
            bool falling = false, reached = false;
            for (int frame = 0; frame < 140; frame++) {
                world.Tick(1f / 60);
                if (furnace.Casting == null) break;
                prop.Motion.Show(prop, furnace, CastingOutcome.Sound, 1f / 60, true);
                falling |= prop.Stream.Visible && !prop.FilledMold.Visible;
                reached |= prop.Stream.Visible && prop.FilledMold.Visible;
            }
            Require(falling && reached && prop.FilledMold.Visible, "Steel should travel over the lip and down to the mold before the beam fills out.");
            var beam = world.ThingsOf(ThingKind.SteelBeam).Single();
            var cast = ModelSteps.AllMeshes(prop.FilledMold).Select(part => prop.FilledMold.Transform * part.Transform * part.Mesh.GetAabb()).ToArray();
            var carried = new HeavyCarryProp(beam.Kind);
            try {
                var released = ModelSteps.AllMeshes(carried.Body).Select(part => carried.Body.Transform * part.Transform * part.Mesh.GetAabb()).ToArray();
                Require(cast.Length == released.Length && cast.Zip(released).All(pair =>
                    pair.First.Size.IsEqualApprox(pair.Second.Size) && pair.First.Position.IsEqualApprox(pair.Second.Position + new Vector3(0, 0, 1.05f))),
                    "The physical beam should replace the cooled casting in exactly the same pose.");
            } finally { carried.Root.Free(); }
        } finally { prop.Root.Free(); }
    }

    private static void CheckWalkingAwayLeavesTheLadleFullWithoutPouringAgain(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        var prop = new IndustrialCokeFurnaceProp();
        try {
            SafeTick(world, 3, until: () => furnace.Progress >= .8f);
            prop.Motion.Show(prop, furnace, CastingOutcome.Sound, 0, false);
            Require(prop.FilledMold.Visible && !prop.Stream.Visible, "The last drop should land while the crank is returning.");
            world.Player += Vector2.Right;
            for (int frame = 0; frame < 32; frame++) {
                world.Tick(1f / 60);
                prop.Motion.Show(prop, furnace, CastingOutcome.Sound, 1f / 60, true);
                Require(!prop.Stream.Visible, "Releasing an already drained ladle should never replay the pour.");
            }
            Require(prop.Pool.Surface.Visible && prop.Ladle.Rotation.IsZeroApprox() && !prop.FilledMold.Visible
                && world.ThingsOf(ThingKind.SteelBeam).Count == 0, "An interrupted pour should settle back to one full ladle and an empty mold.");
        } finally { prop.Root.Free(); }
    }

    private static void CheckSpilledSteelFallsIntoTheMoldBeforeOverflowing(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill);
        StockFurnace(world, furnace);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        var prop = new IndustrialCokeFurnaceProp();
        try {
            bool inside = false, over = false, landed = false, accelerated = false;
            float previousDrop = 0, lastY = 0;
            for (int frame = 1; frame <= 130; frame++) {
                world.Tick(1f / 60);
                prop.Motion.Show(prop, furnace, CastingOutcome.Spill, 1f / 60, true);
                if (prop.Spill.Flow.Visible) {
                    var jet = prop.Spill.Jet;
                    foreach (var point in jet) Require(Mathf.Abs(point.X) < .05f, "The ladle tips forward, so the jet cannot fly sideways.");
                    float y = jet[^1].Y;
                    if (!inside && y > .1f && lastY > 0) {
                        float drop = lastY - y;
                        if (previousDrop > 0) {
                            Require(Mathf.Abs((drop - previousDrop) * 3600 - 9.8f) < .1f, "Falling steel should accelerate under gravity.");
                            accelerated = true;
                        }
                        previousDrop = drop;
                    }
                    lastY = y;
                    inside |= y <= .1f && jet[^1].Z is > .895f and < 1.205f;
                    bool pooled = false;
                    foreach (var point in prop.Spill.Overflow) {
                        pooled |= Mathf.Abs(point.X) < .1f && point.Y > .11f;
                        if (point.Z is < .89f and > .79f) {
                            Require(inside && point.Y >= .229f, "The surge must reach the mold and clear its rear rim.");
                            if (!over) Require(pooled, "The mold should hold steel beneath the ladle as the surge breaks over the rim.");
                            over = true;
                        }
                        if (point.Y < .05f && point.Z < .7f) {
                            Require(over && Mathf.Abs(point.X - .90f) <= .08f && Mathf.Abs(point.Z - .56f) <= .05f,
                                "The overflow should land at the burn site beside the crank.");
                            landed = true;
                        }
                    }
                }
                Require(!prop.WasteOnGround.Visible || landed, "Steel waste should appear only after the overflow hits the ground.");
            }
            Require(accelerated && inside && over && landed && prop.WasteOnGround.Visible && !prop.FilledMold.Visible, "A spill should leave Steel waste without a beam.");
            Require(prop.SpillSteel.EmissionEnergyMultiplier > 0, "The pool should still be hot when the burn is reported.");
            for (int frame = 0; frame < 90; frame++) prop.Motion.Show(prop, furnace, CastingOutcome.Spill, 1f / 60, true);
            Require(prop.WasteOnGround.Visible && prop.SpillSteel.EmissionEnergyMultiplier == 0, "The steel should cool where it landed.");
        } finally { prop.Root.Free(); }
    }

    private static void CheckSpilledSteelReachesTheGroundBeforeHeatingOldWaste(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill);
        StockFurnace(world, furnace);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        furnace.Inventory.Add(IndustrialCokeFurnace.Waste, 1);
        Start(world, furnace, CastingAction.Pour);
        var prop = new IndustrialCokeFurnaceProp();
        try {
            SafeTick(world, 2, 1f / 60, until: () => furnace.Progress >= .36f);
            prop.Motion.Show(prop, furnace, CastingOutcome.Spill, 0, false);
            Require(prop.Spill.Flow.Visible && prop.WasteOnGround.Visible && prop.SpillSteel.EmissionEnergyMultiplier == 0,
                "Old Steel waste should stay cold while the new spill is still falling.");
            SafeTick(world, 1, 1f / 60, until: () => furnace.Progress >= .78f);
            prop.Motion.Show(prop, furnace, CastingOutcome.Spill, 0, false);
            Require(prop.Spill.Flow.Visible && prop.SpillSteel.EmissionEnergyMultiplier == 0, "The overflow should clear the rim before heating old Steel waste.");
            SafeTick(world, 1, 1f / 60, until: () => furnace.Progress >= .91f);
            prop.Motion.Show(prop, furnace, CastingOutcome.Spill, 0, false);
            Require(prop.SpillSteel.EmissionEnergyMultiplier > 0, "Fresh steel should glow when it lands.");
            float near = float.MaxValue, far = float.MinValue;
            foreach (var point in prop.Spill.Overflow) {
                if (Mathf.Abs(point.X) > .1f) continue;
                near = Mathf.Min(near, point.Z);
                far = Mathf.Max(far, point.Z);
            }
            Require(far - near > .15f, "The cooling steel in the mold should settle across the bed as the overflow lands.");
            world.Player += Vector2.Right;
            world.Tick(1f / 60);
            prop.Motion.Show(prop, furnace, CastingOutcome.Spill, 1f / 60, true);
            Require(prop.Spill.Flow.Visible, "Steel in flight should finish falling when the operator releases the crank.");
            for (int frame = 0; frame < 30; frame++) prop.Motion.Show(prop, furnace, CastingOutcome.Spill, 1f / 60, true);
            Require(!prop.Spill.Flow.Visible && prop.SpillSteel.EmissionEnergyMultiplier == 0 && prop.WasteOnGround.Visible,
                "An interrupted pour should drain and leave the previous Steel waste in place.");
        } finally { prop.Root.Free(); }
    }

    private static void CheckFurnaceFitsTheBuildingTriangleCeiling() {
        var prop = new IndustrialCokeFurnaceProp();
        try {
            int triangles = ModelSteps.Triangles(prop.Root);
            Require(triangles <= 2500, $"The furnace and its work props should fit in 2500 triangles, got {triangles}.");
        } finally { prop.Root.Free(); }
    }

    private static void CheckTheLadleHasAnAxleOutToTheCrank() {
        var prop = new IndustrialCokeFurnaceProp();
        try {
            var parts = ModelSteps.AllMeshes(prop.Ladle).Where(part => part.Visible)
                .Select(part => part.Transform * part.Mesh.GetAabb()).ToArray();
            // The axle runs along the rotation axis, so these contacts stay put through the whole pour.
            for (int cm = 26; cm <= 92; cm++) {
                var point = Vector3.Right * (cm * .01f);
                Require(parts.Any(bounds => bounds.HasPoint(point)), $"The ladle should connect to the crank through its axle at {cm} cm.");
            }
        } finally { prop.Root.Free(); }
    }

    private static void CheckTheSteelStaysLevelAndRunsOverTheLip() {
        var prop = new IndustrialCokeFurnaceProp();
        try {
            for (int degree = 0; degree <= 50; degree++) {
                float tilt = Mathf.DegToRad(degree);
                prop.Ladle.Rotation = Vector3.Right * tilt;
                prop.Pool.Update(1, tilt);
                var edge = prop.Pool.Edge;
                float level = (prop.Ladle.Transform * edge[0]).Y;
                float reach = 0;
                foreach (var point in edge) {
                    Require(Mathf.Abs((prop.Ladle.Transform * point).Y - level) < .001f, $"The steel must stay level at {degree} degrees.");
                    reach = Mathf.Max(reach, point.Z);
                }
                if (degree == 0) Require(reach < .34f, "The full ladle should hold the steel below the lip at rest.");
                if (degree >= 10) Require(reach >= .353f, $"The steel should reach the inner edge of the pouring lip at {degree} degrees.");
            }
        } finally { prop.Root.Free(); }
    }

    private static void CheckThePlayerRefillsAndPoursAHeavySteelBeamAfterReloading(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        Require(!world.Had(IndustrialCokeFurnace.Beam), "The settlement should start without a Steel beam.");
        StockFurnace(world, furnace);
        Start(world, furnace, CastingAction.Refill);
        SafeTick(world, .4f);
        world.Player += Vector2.Left;
        SafeTick(world, .4f);
        Require(furnace.Casting == null && furnace.Inventory["steel_bar"] == 6 && furnace.Inventory["coke"] == 1,
            "Walking away before finishing the refill should leave the charge in the slots.");
        Start(world, furnace, CastingAction.Refill);
        SafeTick(world, 1);
        Require(furnace.Casting is { Phase: CastingPhase.Refilling } && furnace.Inventory["coke"] == 1,
            "The operator should visibly spend time refilling before the charge goes in.");
        world.Deserialize(world.Serialize());
        furnace = world.Find(furnace.Id)!;
        Require(furnace.Casting is { Phase: CastingPhase.Refilling } && furnace.Progress > 0,
            "Restoring the local player should read the saved refill progress.");
        world.Vacate();
        world.Claim("furnace-owner");
        world.Arrive("furnace-owner", 42);
        Require(furnace.Casting == null && furnace.Inventory["steel_bar"] == 6 && furnace.Inventory["coke"] == 1,
            "Hosting a loaded save should release the old peer's refill and keep the whole charge.");
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Require(furnace.Inventory["coke"] == 0 && furnace.Inventory["steel_bar"] == 0, "Refilling should spend just one charge.");
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        var beams = world.ThingsOf(ThingKind.SteelBeam);
        Require(beams.Count == 1 && beams[0].Pos == IndustrialCokeFurnace.MoldAt(furnace) && HeavyLoad.Of(beams[0].Kind) is { Weight: 2 },
            "The mold should release a physical Steel beam that needs two ordinary carriers.");
        var beam = beams[0];
        Require(world.Had(IndustrialCokeFurnace.Beam), "The settlement should remember that it has cast a Steel beam.");
        StockFurnace(world, furnace);
        Require(world.CokeFurnace.Blocked(furnace, CastingAction.Refill) != null,
            "A new casting must wait while the previous beam still lies in the mold.");
        AddWorker(world, beam.Pos + Vector2.Left * 2);
        AddWorker(world, beam.Pos + Vector2.Right * 2);
        var destination = beam.Pos + Vector2.Down * 2;
        Require(world.HeavyCarry.Start(beam, destination, false), "Two workers should be able to lift the resulting beam out of the mold.");
        SafeTick(world, 10, until: () => beam.HeavyOrderBy == 0);
        Require(beam.Pos.DistanceTo(destination) < .08f && world.CokeFurnace.Blocked(furnace, CastingAction.Refill) == null,
            "Moving that same beam clear should free the mold for the next cast.");
    }

    private static void CheckAPlayerCanRemeltTheDefectiveCastingWithoutMoreSteelBars(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Defective, cleanNext: true);
        StockFurnace(world, furnace, coke: 2);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        Require(furnace.Casting is { Phase: CastingPhase.Defective } && world.ThingsOf(ThingKind.SteelBeam).Count == 0,
            "A bad pour leaves a defective casting in the mold.");
        world.Deserialize(world.Serialize());
        furnace = world.Find(furnace.Id)!;
        Start(world, furnace, CastingAction.Remelt);
        ReachPour(world, furnace);
        Require(furnace.Inventory["coke"] == 0 && furnace.Inventory["steel_bar"] == 0, "Remelting the saved defect should reuse the steel and burn fresh Coke.");
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        Require(world.ThingsOf(ThingKind.SteelBeam).Count == 1 && furnace.Inventory["steel_waste"] == 0,
            "Remelting and pouring again should make one Steel beam from the original Steel bars.");
    }

    private static void CheckASpillBurnsTheOperatorAndAnyoneNearbyAndLeavesSteelWaste(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill);
        StockFurnace(world, furnace);
        var worker = AssignOperator(world, furnace, WorkerTier.Base);
        var nearAt = furnace.ToWorld(IndustrialCokeFurnace.SpillCenter) + new Vector2(.35f, .13f);
        var farAt = furnace.Pos + Vector2.Down * 4;
        world.Add(ThingKind.Signpost, nearAt - Vector2.One);
        world.Add(ThingKind.Signpost, farAt - Vector2.One);
        var near = AddWorker(world, nearAt);
        var far = AddWorker(world, farAt);
        world.Player = furnace.ToWorld(IndustrialCokeFurnace.SpillCenter) + Vector2.Down * .7f;
        WorkerSafetyIncident? seen = null;
        world.WorkerSafety.Incident += incident => seen = incident;
        SafeTick(world, 32, until: () => seen != null);
        Require(seen?.Cue == IndustrialCokeFurnace.SpillCue && furnace.Inventory["steel_waste"] == 1
            && world.ThingsOf(ThingKind.SteelBeam).Count == 0, "A spill should report its cause and yield Steel waste instead of a beam.");
        Require(worker.Health == 72 && near.Health == 72 && world.Health == 72 && far.Health == 100,
            $"Expected the operator, nearby worker and player at 72 health and the distant worker at 100. Got {worker.Health}, {near.Health}, {world.Health} and {far.Health}.");
        world.Collect(furnace);
        Require(world.Backpack["steel_waste"] == 1, "Cooled Steel waste can be removed from the furnace.");
    }

    private static void CheckAHaulerMovesFinishedCokeIntoTheFurnaceAndCarriesOutSteelWaste(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill);
        var stock = TakeEverything(world, world.Add(ThingKind.Chest, furnace.Pos + Vector2.Left * 3.5f));
        stock.Inventory.Add("steel_bar", 6);
        var oven = world.Add(ThingKind.BeehiveCokeOven, furnace.Pos + Vector2.Right * 5);
        oven.Inventory.Add(BeehiveCokeOven.Coal, BeehiveCokeOven.CoalPerBatch);
        var loader = AddWorker(world, BeehiveCokeOven.Stand(oven), WorkerTier.Skilled);
        world.SetDuty(loader, oven, JobKind.LoadCokeOven, true);
        var hauler = AddWorker(world, stock.Pos);
        world.SetDuty(hauler, furnace, JobKind.Haul, true);
        Require(World.HasDuty(hauler, furnace.Id, JobKind.Haul), "A worker should accept the furnace hauling job.");
        SafeTick(world, 55, until: () => furnace.Inventory["steel_bar"] == 6 && furnace.Inventory[BeehiveCokeOven.Coke] > 0);
        Require(furnace.Inventory["steel_bar"] == 6 && furnace.Inventory[BeehiveCokeOven.Coke] == BeehiveCokeOven.CokePerBatch
            && oven.Rounds == 1 && oven.Inventory[BeehiveCokeOven.Coal] == 0,
            "A furnace hauler should bring Steel bars from storage and Coke made in the oven.");
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        SafeTick(world, 16, until: () => stock.Inventory["steel_waste"] == 1);
        Require(stock.Inventory["steel_waste"] == 1 && furnace.Inventory["steel_waste"] == 0,
            "Once it cools, the hauler should take the Steel waste to storage.");
    }

    private static void CheckASkilledWorkerPreventsBothBurnsAndSpills(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill, burn: true);
        StockFurnace(world, furnace);
        var worker = AssignOperator(world, furnace, WorkerTier.Skilled);
        bool incident = false;
        world.WorkerSafety.Incident += _ => incident = true;
        SafeTick(world, 32, until: () => world.ThingsOf(ThingKind.SteelBeam).Count > 0);
        Require(!incident && worker.Health == 100 && furnace.Inventory["steel_waste"] == 0
            && world.ThingsOf(ThingKind.SteelBeam).Count == 1, "A Skilled operator should turn a burn and spill draw into a sound casting.");
    }

    private static void CheckFurnaceRefillTicksAllocateNothing(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace);
        Start(world, furnace, CastingAction.Refill);
        AllocationChecks.Check("tick: player refilling the Industrial coke furnace", () => { world.Tick(1 / 60f); Fed(world); }, runs: 80);
        Require(furnace.Casting is { Phase: CastingPhase.Refilling } && furnace.Progress > .8f,
            "The player should have spent the measured ticks refilling.");
    }

    private static void CheckRefillingCanBurnAPlayerAndKeepsTheCharge(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound, burn: true);
        StockFurnace(world, furnace);
        WorkerSafetyIncident? seen = null;
        world.WorkerSafety.Incident += incident => seen = incident;
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Require(seen?.Cue == IndustrialCokeFurnace.RefillBurnCue && world.Health == 82 && furnace.Inventory["steel_waste"] == 0,
            "The player's refill burn should report an injury while the charge still melts.");
    }
}
