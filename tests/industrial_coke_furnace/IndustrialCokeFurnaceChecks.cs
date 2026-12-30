using ChopChopMeow;
using Godot;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static SetupSteps;
using static WorldSteps;

internal static class IndustrialCokeFurnaceChecks {
    internal static void Run(GameData data) {
        Test(CheckFurnacePlacementLeavesRoomForTheMoldAndTwoCarriers, data);
        Test(CheckFurnaceFitsTheBuildingTriangleCeiling);
        Test(CheckThePlayerRefillsAndPoursAHeavySteelBeamAfterReloading, data);
        Test(CheckAPlayerCanRemeltTheDefectiveCastingWithoutMoreSteelBars, data);
        Test(CheckASpillBurnsTheOperatorAndAnyoneNearbyAndLeavesSteelWaste, data);
        Test(CheckASkilledWorkerPreventsBothBurnsAndSpills, data);
        Test(CheckAHaulerMovesFinishedCokeIntoTheFurnaceAndCarriesOutSteelWaste, data);
        Test(CheckRefillingCanBurnAPlayerAndKeepsTheCharge, data);
        Test(CheckFurnaceRefillTicksAllocateNothing, data);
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

    private static void CheckFurnaceFitsTheBuildingTriangleCeiling() {
        var prop = new IndustrialCokeFurnaceProp();
        try {
            int triangles = ModelSteps.Triangles(prop.Root);
            Require(triangles <= 2500, $"The furnace and its work props should fit in 2500 triangles, got {triangles}.");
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
        var oven = world.Add(ThingKind.BeehiveCokeOven, furnace.Pos + Vector2.Right * 4.5f);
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
