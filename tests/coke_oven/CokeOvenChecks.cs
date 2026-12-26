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
        Test(CheckTheTimberLimitRevealsARealTownOrderAndOneReadUnlocksThePlan, data);
        Test(CheckOvenPlanNeedsItsSchematicAndLeavesRoomAtAllFourRotations, data);
        Test(CheckLargeStructuresLeaveTheOvenLoadingStandClear);
        Test(CheckAnExistingSettlementLoadsWithoutOvenState, data);
        Test(CheckAPlayerCanLoadTheHatchAndTheBatchFinishesDuringAbsence, data);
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

    private static void CheckTheTimberLimitRevealsARealTownOrderAndOneReadUnlocksThePlan(GameData data) {
        const string book = Schematics.MetalworkingBook;
        var world = FundedWorld(data);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = post.Pos;
        Require(world.Goals.Status(GoalId.Metalworking) == GoalStatus.Hidden && !world.Buy(post, book, 1),
            "Town must refuse orders before the steel-support goal opens at the timber limit.");

        world.Schematics.ReachTimberLimit();
        Require(world.Goals.Status(GoalId.Metalworking) == GoalStatus.Active && !world.Schematics.MetalworkingOrdered,
            "Reaching the timber limit should reveal Buy the book.");
        Require(world.Buy(post, book, 1) && world.Schematics.MetalworkingOrdered && !world.Schematics.MetalworkingDelivered,
            "Buying the book should place a Town order without delivering it or granting the plan.");
        world.Deserialize(world.Serialize());
        post = world.Find(post.Id)!;
        UntilCartsReturn(world);
        Require(world.Schematics.MetalworkingDelivered && post.Output![book] == 1 && !world.Schematics.CanRead(book)
            && !world.Construction.PlanKnown(ThingKind.BeehiveCokeOven), "The delivered book must wait in the mailbox until carried and read.");
        Require(world.Transfer(post.Output!, world.Backpack, book, 1) == 1 && world.Schematics.CanRead(book),
            "The delivered book should become readable when carried.");
        world.Schematics.Read(book);
        Require(world.Schematics.HasRead(book) && !world.Schematics.CanRead(book) && world.Construction.PlanKnown(ThingKind.BeehiveCokeOven),
            "A single read must unlock the plan permanently.");
        world.Deserialize(world.Serialize());
        Require(world.Construction.PlanKnown(ThingKind.BeehiveCokeOven), "The learned plan must survive a reload.");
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
            Require(!world.CanStand(oven.Pos) && world.CanStandDry(exit), "The dome should block walking and leave the loading stand clear.");
            Give(world, data.Buildings[ThingKind.Chest].Cost);
            Vector2 blocking = exit + (exit - oven.Pos).Normalized() * .76f;
            world.Player = blocking + Vector2.Right * 2;
            Require(world.Construction.PlacementBlock(ThingKind.Chest, blocking) != null,
                "A new solid building should not block the oven’s loading approach.");
        }
    }

    private static void CheckLargeStructuresLeaveTheOvenLoadingStandClear() {
        const ThingKind kind = ThingKind.BeehiveCokeOven;
        var workshop = new Vector2(0, -WorkshopSite.HalfLength - 1.6f);
        var pier = new Vector2(0, -3.7f);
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
        Require(world.Backpack["coke"] == 3 && oven.Inventory["coke"] == 0, "The player should be able to collect the finished Coke.");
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
