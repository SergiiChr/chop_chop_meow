using System.Text.Json;
using ChopChopMeow;
using Godot;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static PlayerSteps;
using static PlayerTemperatureSteps;
using static SetupSteps;
using static SteamEngineSteps;
using static SteamPressSteps;
using static WorldSteps;

internal static class SteamEngineChecks {
    internal static void Run(GameData data) {
        Test(CheckTheWorkshopRequiresTheSteamTechnologyReadMilestone, data);
        Test(CheckHeatCollapsePausesCheckoutUntilThePlayerResumes, data);
        Test(CheckTheFirstEngineUsesGatheredMaterialsAndManualTools, data);
        Test(CheckOnlyASkilledWorkerCanFinishAPausedEngine, data);
        Test(CheckTheInstalledEngineRunsForOnlyAsLongAsBothSuppliesLast);
        Test(CheckTheEngineModelsFitTheirTriangleCeiling);
        Test(CheckFittingTheBaseAllocatesNothingPerTick, data);
        Test(CheckTheSelectedMoldHasItsOwnCavity, data);
    }

    private static void CheckTheSelectedMoldHasItsOwnCavity(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        world.Player = IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill);
        var prop = new IndustrialCokeFurnaceProp();
        try {
            foreach (string part in new[] { SteamEngines.Cylinder, SteamEngines.Flywheel, IndustrialCokeFurnace.Beam }) {
                world.CokeFurnace.SelectMold(furnace, part);
                int bars = world.CokeFurnace.Pattern(furnace).SteelBars;
                prop.Motion.Show(prop, furnace, bars, 0, false);
                var profile = MoldProfile(prop);
                Require(profile.Center < .18f, $"The empty {part} mold needs a clear opening under the tap.");
                if (part == IndustrialCokeFurnace.Beam) {
                    Require(profile.Wing < .13f && profile.Edge > .26f, "Switching back should restore the long beam channel.");
                } else {
                    Require(profile.Wing < .13f && profile.Edge < .13f, $"The long beam walls should come off for {part}.");
                    Require(profile.Rim > .26f, $"The {part} mold should have its own short rim, got {profile.Rim}.");
                    Require(part == SteamEngines.Flywheel ? profile.Island > .26f : profile.Island < .14f,
                        $"Only the wheel needs a core between its spokes, got {profile.Island}.");
                }
                furnace.PotBars = bars;
                furnace.Casting = new(CastingPhase.Pouring, StopAt: .52f);
                furnace.Progress = .82f;
                prop.Motion.Show(prop, furnace, bars, 0, false);
                int count = ModelSteps.Triangles(prop.Root, visibleOnly: true);
                Require(count <= 2500, $"The furnace casting {part} should fit in 2500 triangles, got {count}.");
                if (part != IndustrialCokeFurnace.Beam) {
                    furnace.Casting = new(CastingPhase.Tipping);
                    for (int frame = 0; frame <= 114; frame++) {
                        furnace.Progress = frame / 114f;
                        prop.Motion.Show(prop, furnace, bars, 0, false);
                        CheckEnginePartClearsTheMold(prop, part, frame);
                    }
                }
                furnace.Casting = null;
                furnace.PotBars = 0;
                furnace.Progress = 0;
            }
        } finally { prop.Root.Free(); }
    }

    private static void CheckHeatCollapsePausesCheckoutUntilThePlayerResumes(GameData data) {
        var world = EmptyWorld(data);
        var workshop = world.Add(ThingKind.Workshop, CabinShadow - Vector2.Down * 5.5f);
        SummerSunArc(world, .46f);
        LearnSteamTechnology(world);
        StartAssembly(world, workshop);
        WorkshopSteps.Deliver(world, workshop, "steel_sheet", 2);
        WorkshopSteps.Deliver(world, workshop, SteamEngines.Cylinder, 1);
        WorkshopSteps.Deliver(world, workshop, SteamEngines.Flywheel, 1);
        WorkshopSteps.Deliver(world, workshop, "steel_parts", 2);
        world.SteamEngines.Toggle(workshop);
        int checkout = SteamEngines.Project.Steps.Length;
        SafeTick(world, 24, step: .1f, until: () => workshop.WorkshopWork is { Progress: > .9f } work && work.Step == checkout);
        var pushing = workshop.WorkshopWork;
        Require(pushing is { Builder: > 0, Progress: > .9f } && pushing.Step == checkout && workshop.Inventory.Count == 0,
            $"the player should reach the apron during checkout with all parts fitted, got step {pushing?.Step} at {pushing?.Progress} with {workshop.Inventory.Count} parts left");

        SetHeatExposureBeforeCollapse(world);
        var at = world.Player;
        float progress = pushing!.Progress;
        world.Tick(.25f);
        Require(world.Downed && !world.Dead && world.Temperature.Collapse == TemperatureCollapseCause.Heat,
            "the player should collapse from heat while pushing the finished engine");
        Require(workshop.WorkshopWork is { Builder: 0 } paused && paused.Progress == progress && world.Player == at,
            "collapse should free the builder immediately and stop the engine and player where they are");
        Require(!world.Workshops.Work(workshop, world.Me, .25f), "an unconscious player cannot work directly at the bay");
        SafeTick(world, 1);
        Require(world.Player == at && workshop.WorkshopWork?.Progress == progress && workshop.Inventory.Count == 0,
            "the unconscious player should stay in place and the fitted parts should stay in the assembly");

        SkipClock(world, 30 * data.DaySeconds);
        SafeTick(world, 3 * data.HourSeconds, until: () => !world.Downed);
        Require(!world.Downed && workshop.WorkshopWork is { Builder: 0 } waiting && waiting.Progress == progress,
            "recovery should leave the order paused until someone resumes it");
        FinishAssembly(world, workshop);
        Require(world.ThingsOf(ThingKind.SteamEngine).Count == 1 && workshop.Inventory.Count == 0,
            "the recovered player should finish checkout without supplying more parts");
    }

    private static void CheckTheWorkshopRequiresTheSteamTechnologyReadMilestone(GameData data) {
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        world.Player = world.SteamEngines.Stand(workshop);
        world.SteamEngines.Toggle(workshop);
        Require(workshop.WorkshopWork == null, "The Workshop should wait for the settlement to read the Steam technology book.");
        LearnSteamTechnology(world);
        StartAssembly(world, workshop);
    }

    private static void CheckTheFirstEngineUsesGatheredMaterialsAndManualTools(GameData data) {
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        LearnSteamTechnology(world);
        MakeSteelFromGatheredOre(world);
        MakePartsAtAnvil(world);
        MakeCokeFromGatheredCoal(world);
        var furnace = Furnace(world, CastingOutcome.Sound, cleanNext: true, site: new Vector2(22, 17));
        CastEnginePart(world, furnace, SteamEngines.Cylinder);
        CastEnginePart(world, furnace, SteamEngines.Flywheel);
        StartAssembly(world, workshop);
        DeliverEngineParts(world, workshop);
        Require(!world.Reached(SteamEngines.Item), "An engine order should not complete the schematic’s first-build step.");
        FinishAssembly(world, workshop);
        var engines = world.ThingsOf(ThingKind.SteamEngine);
        Require(engines.Count == 1 && engines[0].Pos == workshop.ToWorld(WorkshopSite.Checkout) && workshop.Inventory.Count == 0,
            "The four steps and checkout should spend the real components and leave one finished engine outside.");
        world.Deserialize(world.Serialize());
        Require(world.Reached(SteamEngines.Item), "The completed first engine should reach the schematic’s first-build step across a save.");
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
        var faster = AddWorker(world, workshop.Pos + Vector2.Right * 2, WorkerTier.Motivated);
        world.SetDuty(ordinary, workshop, JobKind.AssembleSteamEngine, true);
        world.Assign(faster, workshop);
        Require(!World.HasDuty(ordinary, workshop.Id, JobKind.AssembleSteamEngine)
            && !World.HasDuty(faster, workshop.Id, JobKind.AssembleSteamEngine)
            && World.HasDuty(faster, workshop.Id, JobKind.Haul), "Only hauling is appropriate for ordinary Workshop workers.");
        world.SteamEngines.Toggle(workshop);
        world.Tick(0);
        Require(workshop.Inventory["steel_sheet"] == 2, "Refreshing the scene before time advances should leave the sheets on the shelf.");
        SafeTick(world, 1);
        world.SteamEngines.Toggle(workshop);
        float progress = workshop.WorkshopWork!.Progress;
        SafeTick(world, .4f);
        Require(progress > 0 && workshop.WorkshopWork.Progress == progress && workshop.Inventory["steel_sheet"] == 0,
            "Pausing work should stop the base after spending the sheets once.");
        world.Deserialize(world.Serialize());
        workshop = world.Find(workshop.Id)!;
        Require(workshop.WorkshopWork?.Progress == progress, "Reloading should restore the fitted progress.");
        var skilled = AddWorker(world, world.SteamEngines.Stand(workshop), WorkerTier.Skilled);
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
        world.SteamEngines.Toggle(workshop);
        AllocationChecks.Check("tick: fitting the Steam engine base", () => { world.Tick(1 / 60f); Fed(world); }, runs: 100);
        Require(workshop.WorkshopWork is { Step: 0, Progress: > .6f }, "The player should spend the measured ticks fitting the base.");
    }

    private static void CheckTheEngineModelsFitTheirTriangleCeiling() {
        var placed = WorldModels.Build(new Thing { Id = 178, Kind = ThingKind.SteamEngine, Rotation = Mathf.Pi / 2 });
        try {
            Require(placed.Body.Basis.IsEqualApprox(Basis.Identity) && Mathf.IsEqualApprox(placed.Root.Rotation.Y, -Mathf.Pi / 2),
                "The engine should keep the bay's heading when it reaches the apron.");
        } finally { placed.Root.Free(); }
        var prop = new SteamEngineShape();
        try {
            int count = ModelSteps.Triangles(prop.Root);
            Require(count <= 1000, $"The Steam engine should fit the carried item triangle ceiling, got {count}.");
            foreach (var item in new[] { SteamEngines.Cylinder, SteamEngines.Flywheel }) {
                using var mesh = ItemShape.Piece(item);
                Require(mesh.GetFaces().Length / 3 <= 162, $"The {item} must fit on the Workshop shelf without being boxed.");
            }
        } finally { prop.Root.Free(); }
    }
}
