using System.Text.Json;
using ChopChopMeow;
using Godot;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static PlayerSteps;
using static ProgressionSteps;
using static SetupSteps;
using static SteamEngineSteps;
using static SteamPressSteps;
using static WorldSteps;

internal static class SteamEngineChecks {
    internal static void Run(GameData data) {
        Test(CheckTheSteamTechnologyBookUnlocksEngineAssemblyAfterDelivery, data);
        Test(CheckTheFirstEngineUsesGatheredMaterialsAndManualTools, data);
        Test(CheckOnlyASkilledWorkerCanFinishAPausedEngine, data);
        Test(CheckTheInstalledEngineRunsForOnlyAsLongAsBothSuppliesLast);
        Test(CheckTheEngineModelsFitTheirTriangleCeiling);
        Test(CheckFittingTheBaseAllocatesNothingPerTick, data);
    }

    private static void CheckTheSteamTechnologyBookUnlocksEngineAssemblyAfterDelivery(GameData data) {
        const string book = Schematics.SteamTechnologyBook;
        var world = FundedWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = post.Pos;
        Require(!world.Buy(post, book, 1) && world.Goals.Status(GoalId.SteamTechnology) == GoalStatus.Hidden,
            "The book should wait for its progression milestone.");
        world.Schematics.RevealSteamTechnology();
        Require(world.Goals.Status(GoalId.SteamTechnology) == GoalStatus.Active, "Revealing the book should reveal its goal.");
        BuyOne(world, post, book);
        world.Player = Workshops.Stand(workshop, SteamEngines.Item);
        world.Workshops.StartOrder(workshop, SteamEngines.Item);
        Require(workshop.WorkshopWork == null, "Buying and carrying the book should leave the Workshop locked until it is read.");
        world.Schematics.Read(book);
        StartAssembly(world, workshop);
    }

    private static void CheckTheFirstEngineUsesGatheredMaterialsAndManualTools(GameData data) {
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        LearnSteamTechnology(world);
        MakeSteelFromGatheredOre(world);
        MakePartsAtAnvil(world);
        MakeCokeFromGatheredCoal(world);
        var furnace = Furnace(world, CastingOutcome.Sound, cleanNext: true, at: new Vector2(22, 17));
        CastEnginePart(world, furnace, SteamEngines.Cylinder);
        CastEnginePart(world, furnace, SteamEngines.Flywheel);
        StartAssembly(world, workshop);
        DeliverEngineParts(world, workshop);
        for (int step = 0; step <= 4; step++) FinishStep(world, workshop, step);
        var engines = world.ThingsOf(ThingKind.SteamEngine);
        Require(engines.Count == 1 && engines[0].Pos == workshop.ToWorld(WorkshopSite.Checkout) && workshop.Inventory.Count == 0
            && world.Goals.Status(GoalId.SteamTechnology) == GoalStatus.Completed,
            "The four steps and checkout should spend the real components and leave one finished engine outside.");
        world.Deserialize(world.Serialize());
        PickUp(world, world.ThingsOf(ThingKind.SteamEngine)[0]);
        world.ResetGather();
        var stock = world.Add(ThingKind.Chest, world.Player + Vector2.Right);
        Require(world.Transfer(world.Backpack, stock.Inventory, SteamEngines.Item, 1) == 1,
            "The finished engine should move from the backpack like other components.");
        Require(world.Transfer(stock.Inventory, world.Backpack, SteamEngines.Item, 1) == 1,
            "The player should be able to retrieve the engine they built.");
        var press = BuildSteamPress(world, new Vector2(33, 26));
        FitSteamEngine(world, press);
        SupplySteamPress(world, press, coal: 1, water: 1);
        TimeAnOccupiedBatch(world, press, "steel_parts", "steel_bar", 1);
    }

    private static void CheckOnlyASkilledWorkerCanFinishAPausedEngine(GameData data) {
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        LearnSteamTechnology(world);
        StartAssembly(world, workshop);
        WorkshopSteps.Deliver(world, workshop, "steel_sheet", 2);
        var ordinary = AddWorker(world, workshop.Pos + Vector2.Right, WorkerTier.Base);
        var faster = AddWorker(world, workshop.Pos + Vector2.Right * 2, WorkerTier.Faster);
        world.SetDuty(ordinary, workshop, JobKind.AssembleSteamEngine, true);
        world.Assign(faster, workshop);
        Require(!World.HasDuty(ordinary, workshop.Id, JobKind.AssembleSteamEngine)
            && !World.HasDuty(faster, workshop.Id, JobKind.AssembleSteamEngine)
            && World.HasDuty(faster, workshop.Id, JobKind.Haul), "Only hauling is appropriate for ordinary Workshop workers.");
        world.Workshops.Operate(workshop, SteamEngines.Item, 0);
        SafeTick(world, 1);
        world.Player = workshop.Pos + Vector2.Right;
        float progress = workshop.WorkshopWork!.Progress;
        SafeTick(world, .4f);
        Require(progress > 0 && workshop.WorkshopWork.Progress == progress && workshop.Inventory["steel_sheet"] == 0,
            "Leaving the work spot should pause the base after spending the sheets once.");
        world.Deserialize(world.Serialize());
        workshop = world.Find(workshop.Id)!;
        Require(workshop.WorkshopWork?.Progress == progress, "Reloading should restore the fitted progress.");
        var skilled = AddWorker(world, Workshops.Stand(workshop, SteamEngines.Item), WorkerTier.Skilled);
        world.SetDuty(skilled, workshop, JobKind.AssembleSteamEngine, true);
        SafeTick(world, 12, until: () => workshop.WorkshopWork?.Step == 1);
        Require(World.HasDuty(skilled, workshop.Id, JobKind.AssembleSteamEngine) && workshop.WorkshopWork is { Step: 1, Progress: 0 }
            && world.ThingsOf(ThingKind.SteamEngine).Count == 0, "The Skilled worker should finish the saved base and wait for the cast cylinder.");
        WorkshopSteps.Deliver(world, workshop, SteamEngines.Cylinder, 1);
        WorkshopSteps.Deliver(world, workshop, SteamEngines.Flywheel, 1);
        WorkshopSteps.Deliver(world, workshop, "steel_parts", 2);
        SafeTick(world, 26, until: () => world.ThingsOf(ThingKind.SteamEngine).Count > 0);
        Require(workshop.WorkshopWork == null && world.ThingsOf(ThingKind.SteamEngine).Count == 1,
            "The Skilled worker should finish the order and release one engine once the remaining parts come in.");
    }

    private static void CheckTheInstalledEngineRunsForOnlyAsLongAsBothSuppliesLast() {
        var items = new Inventory();
        var slot = new SteamEngineSlot();
        items.Add(SteamEngines.Item, 2);
        items.Add("coal", 1);
        items.Add(BeehiveCokeOven.Coke, 1);
        Require(slot.Install(items) && !slot.Install(items) && items[SteamEngines.Item] == 1, "One engine fills one slot.");
        Require(slot.Run(items, 5, .25f, .5f) == 0 && items["coal"] == 1, "Dry operation should spend no Coal.");
        items.Add(Water.Liquid, 1);
        Require(slot.Run(items, 1, .25f, .5f) == 1 && slot.CoalLeft == .75 && slot.WaterLeft == .5,
            "A second of powered work should leave the unused portions of both charges.");
        slot = JsonSerializer.Deserialize<SteamEngineSlot>(JsonSerializer.Serialize(slot, GameData.Json), GameData.Json)!;
        Require(slot.Valid() && slot.Run(items, 5, .25f, .5f) == 1 && slot.CoalLeft == .5 && slot.Run(items, 1, .25f, .5f) == 0,
            "The reloaded engine should run for its last second of water and then stop with Coal left.");
        items.Add(Water.Liquid, 2);
        Require(slot.Run(items, 5, .25f, .5f) == 2 && slot.Run(items, 1, .25f, .5f) == 0
            && slot.WaterLeft == 0 && items[Water.Liquid] == 1 && items[BeehiveCokeOven.Coke] == 1,
            "Adding water should restart the engine until it runs out of Coal. Coke cannot keep it going.");
        var full = new Inventory { Slots = 1 };
        full.Add("stone", 1);
        Require(!slot.Remove(full) && slot.Installed, "A full backpack should leave the engine fitted.");
        Require(slot.Remove(items) && !slot.Installed && items[SteamEngines.Item] == 2 && slot.Run(items, 1, .25f, .5f) == 0,
            "Removing the engine should return the item and stop power.");
    }

    private static void CheckFittingTheBaseAllocatesNothingPerTick(GameData data) {
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        LearnSteamTechnology(world);
        StartAssembly(world, workshop);
        WorkshopSteps.Deliver(world, workshop, "steel_sheet", 2);
        world.Workshops.Operate(workshop, SteamEngines.Item, 0);
        AllocationChecks.Check("tick: fitting the Steam engine base", () => { world.Tick(1 / 60f); Fed(world); }, runs: 100);
        Require(workshop.WorkshopWork is { Step: 0, Progress: > .6f }, "The player should spend the measured ticks fitting the base.");
    }

    private static void CheckTheEngineModelsFitTheirTriangleCeiling() {
        var prop = new SteamEngineShape();
        try {
            Require(ModelSteps.Triangles(prop.Root) <= 1000, "The Steam engine should fit the carried item triangle ceiling.");
        } finally { prop.Root.Free(); }
    }
}
