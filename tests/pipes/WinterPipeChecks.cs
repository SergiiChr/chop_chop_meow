using System.Linq;
using System.Text.Json.Nodes;
using ChopChopMeow;
using Godot;
using static Checks;
using static PlumbingSteps;
using static SetupSteps;
using static SteelPipeSteps;
using static WorldSteps;

internal static class WinterPipeChecks {
    public static void Run(GameData data) {
        Test(CheckWinterBurstsOnlyWaterFilledSections, data);
        Test(CheckClosingTheFarmValveDoesNotProtectItsSupplyPipe, data);
        Test(CheckAnActiveWinterSupplyBurstsTheSameRepairedPipeAgain, data);
        Test(CheckWorkerReachesAPipeBelowAPlumbedCabin, data);
        Test(CheckWorkerRepairsAPumpIntakeAtTheFrozenLake, data);
        Test(CheckWorkerRepairsTwoBurstsAndRestoresFlowAfterLoading, data);
        Test(CheckVersion58PipesLoadAfterUpdatingADisposableCopy, data);
    }

    private static void CheckAnActiveWinterSupplyBurstsTheSameRepairedPipeAgain(GameData data) {
        var world = EmptyWorld(data);
        var source = world.Add(ThingKind.Barrel, PumpTile);
        InstallPlumbing(world, source);
        LayPipe(world, PumpTile);
        LayPipe(world, JunctionTile);
        world.SteelPipes.Insulate(PumpTile);
        source.Inventory.Add(Water.Liquid, 20);
        SkipClock(world, 90 * data.DaySeconds - world.Time);
        Work(world, 3, () => world.SteelPipes.Broken(JunctionTile));
        Require(world.SteelPipes.Broken(JunctionTile), "the barrel should fill its insulated pipe and burst the bare neighbor in winter");

        world.Player = JunctionTile + Vector2.Down;
        world.Look();
        var worker = AddWorker(world, world.Player);
        worker.Tool = "steel_hammer";
        world.SetPipeRepairDuty(worker, JunctionTile, true);
        for (int cycle = 0; cycle < 2; cycle++) {
            Work(world, 10, () => !world.SteelPipes.Broken(JunctionTile));
            Require(!world.SteelPipes.Broken(JunctionTile) && world.SteelPipes.ConnectionMask(JunctionTile) != 0,
                "Repair duty should reopen the same tile without a new assignment");
            Work(world, 2, () => world.SteelPipes.Broken(JunctionTile));
            Require(world.SteelPipes.Broken(JunctionTile) && world.PipeReading(JunctionTile) == (0, 0)
                && World.HasPipeRepairDuty(worker, JunctionTile), "the active barrel should refill and burst the repaired tile without another stroke or assignment");
        }

        Give(world, "pipe_insulation");
        world.Construction.Build(ThingKind.InsulatedPipe, JunctionTile);
        Require(world.SteelPipes.Insulated(JunctionTile) && world.SteelPipes.Broken(JunctionTile) && World.HasPipeRepairDuty(worker, JunctionTile),
            "insulation should preserve the burst and worker duty");
        Work(world, 8, () => worker.Status == "Repairing insulated pipe");
        Require(worker.Status == "Repairing insulated pipe", "the repair status should name the upgraded pipe");
        Work(world, 15);
        Require(!world.SteelPipes.Broken(JunctionTile) && world.PipeReading(JunctionTile).Liters == 1,
            "the repaired insulated section should stay full through winter");
    }

    private static void CheckClosingTheFarmValveDoesNotProtectItsSupplyPipe(GameData data) {
        var world = EmptyWorld(data);
        var bank = Terrain.WaterPoint(Terrain.Lake + Vector2.Up);
        var intake = Terrain.TileAt(bank + Vector2.Down * 1.1f);
        var fork = intake + Vector2I.Up * 2;
        var farmTile = fork + Vector2I.Left * 2;
        var barrelTile = fork + Vector2I.Right * 2;
        world.Player = (Vector2)intake + World.BellowsStand;
        Give(world, world.Data.Buildings[ThingKind.Pump].Cost);
        var pump = world.Construction.Build(ThingKind.Pump, intake);
        Require(pump != null, "build the hand pump with its intake in the lake and its handle on the bank");
        var farm = world.Add(ThingKind.Farm, farmTile);
        var barrel = world.Add(ThingKind.Barrel, barrelTile);
        InstallPlumbing(world, farm);
        world.Farms.SetValve(farm, closed: true);
        InstallPlumbing(world, barrel);
        LayPipe(world, intake, Mathf.Pi / 2);
        LayPipe(world, intake + Vector2I.Up, Mathf.Pi / 2);
        LayPipe(world, fork, shape: PipeShape.Tee);
        LayPipe(world, farmTile + Vector2I.Right);
        LayPipe(world, farmTile);
        LayPipe(world, barrelTile + Vector2I.Left);
        LayPipe(world, barrelTile);
        foreach (var tile in new[] { intake, intake + Vector2I.Up, fork, barrelTile + Vector2I.Left, barrelTile })
            world.SteelPipes.Insulate(tile);

        SkipClock(world, 90 * data.DaySeconds - world.Time - 10);
        PumpFully(world, pump!, pump!.ToWorld(World.BellowsStand));
        SafeTick(world, 8);
        Require(farm.FarmValveClosed && !farm.ReceivingWater && world.PipeReading(farmTile).Liters == 1,
            "the closed valve should stop sprinklers while its bare supply line fills");
        RunUntilDawn(world);
        Require(world.LakeIce.Frozen && !world.LakeIce.IsOpenHole(intake) && world.SteelPipes.Broken(farmTile),
            "the full bare tile at the closed valve should burst when the lake freezes");

        world.Player = farm.Pos + Vector2.Up;
        world.Farms.SetValve(farm, closed: false);
        int before = barrel.Inventory[Water.Liquid];
        PumpFully(world, pump!, pump!.ToWorld(World.BellowsStand));
        SafeTick(world, 3);
        Require(!farm.FarmValveClosed && !farm.ReceivingWater && world.PipeReading(farmTile) == (0, 0),
            "reopening the valve should not bypass the broken pipe");
        Require(barrel.Inventory[Water.Liquid] > before && world.PipeReading(intake).Liters == 1,
            "the hand pump should send more water from under solid ice through the insulated run");
    }

    private static void CheckWinterBurstsOnlyWaterFilledSections(GameData data) {
        var (world, pump, _) = PumpAndBarrel(data);
        var dry = JunctionTile + Vector2I.Down;
        var jam = PumpTile + Vector2I.Down * 3;
        LayPipe(world, dry);
        LayPipe(world, jam);
        var jamBarrel = world.Add(ThingKind.Barrel, jam);
        InstallPlumbing(world, jamBarrel);
        jamBarrel.Inventory.Add(BerryJam.Liquid, 4);
        SkipClock(world, 90 * data.DaySeconds - world.Time - 15);
        PumpFully(world, pump);
        world.Tick(12);
        var reading = world.PipeReading(PumpTile);
        Give(world, "pipe_insulation");
        world.Construction.Build(ThingKind.InsulatedPipe, PumpTile);
        Require(reading.Liters == 1 && world.PipeReading(PumpTile) == reading && world.SteelPipes.Insulated(PumpTile),
            "upgrading the wet inlet in place should preserve its water and flow");
        Require(world.PipeReading(JunctionTile).Liters == 1 && world.PipeReading(EastTankTile).Liters == 1,
            "the hand pump should have left standing water in several bare pipes before the first winter dawn");
        RunUntilDawn(world);
        Require(world.Season == Season.Winter && world.SteelPipes.Laid(JunctionTile) && world.PipeReading(JunctionTile).Liters == 0
            && world.PipeReading(EastTankTile).Liters == 0 && world.SteelPipes.ConnectionMask(JunctionTile) == 0,
            "the first winter dawn should burst and disconnect wet pipes while leaving them in the ground");
        Require(world.SteelPipes.Laid(dry) && !world.SteelPipes.Broken(dry) && !world.SteelPipes.Insulated(dry) && world.PipeReading(dry).Liters == 0,
            "an empty bare pipe should stay intact");
        Require(world.SteelPipes.Insulated(PumpTile) && !world.SteelPipes.Broken(PumpTile) && world.PipeReading(PumpTile).Liters == 1,
            "the insulated inlet should stay intact and full");
        Require(!world.SteelPipes.Broken(jam) && world.PipeLiquid(jam) == BerryJam.Liquid,
            "a pipe containing jam should stay intact and keep its jam");

        var extension = PumpTile + Vector2I.Left;
        LayPipe(world, extension);
        PumpFully(world, pump);
        world.Tick(.1f);
        Require(world.SteelPipes.Broken(extension) && world.PipeReading(extension) == (0, 0),
            "even the part of a liter from the first winter pump stroke should burst a bare pipe");
    }

    private static void CheckWorkerRepairsTwoBurstsAndRestoresFlowAfterLoading(GameData data) {
        var (world, pump, barrel) = PumpAndBarrel(data);
        var second = EastTankTile + Vector2I.Left;
        LayPipe(world, JunctionTile + Vector2I.Down);
        world.SteelPipes.Insulate(PumpTile);
        world.SteelPipes.Insulate(EastTankTile);
        var rack = world.Add(ThingKind.Toolstation, JunctionTile + Vector2I.Up * 2);
        var worker = AddWorker(world, JunctionTile + Vector2I.Up);
        world.Add(ThingKind.Signpost, JunctionTile + Vector2I.Down * 4);
        Give(world, Inventory.Coins, 1000);

        PumpFully(world, pump);
        Work(world, 3);
        int received = barrel.Inventory[Water.Liquid];
        Require(received > 0, "the pump should deliver actual water to the barrel before winter");
        SkipClock(world, 90 * data.DaySeconds - world.Time);
        world.Tick(.1f);
        Require(world.SteelPipes.Broken(JunctionTile) && world.SteelPipes.Broken(second),
            "both bare pipe sections should burst on entering winter");
        Require(world.SteelPipes.LaidConnectionMask(JunctionTile, SteelPipes.PortMask(0, PipeShape.Cross)) == 0x11
            && world.SteelPipes.ConnectionMask(JunctionTile) == 0,
            "the excavation should show both in-line neighbors, including the burst one, while the touching crosswise pipe stays separate and flow stays cut off");

        world.Player = JunctionTile + Vector2.Down;
        world.Look();
        world.SetPipeRepairDuty(worker, JunctionTile, true);
        world.SetPipeRepairDuty(worker, second, true);
        Require(World.HasPipeRepairDuty(worker, JunctionTile) && World.HasPipeRepairDuty(worker, second),
            "the same worker should keep two separate Repair duties for nearby pipe tiles");
        Work(world, 1);
        Require(world.SteelPipes.Broken(JunctionTile) && worker.Tool == "", "without a hammer the worker should wait");
        Work(world, 11, () => pump.FlowRate == 0);

        rack.Inventory.Add("steel_hammer", 1);
        Work(world, 15, () => !world.SteelPipes.Broken(JunctionTile));
        Require(!world.SteelPipes.Broken(JunctionTile) && world.SteelPipes.Broken(second),
            "repairing the first tile in winter should leave the next burst in the ground");
        PumpFully(world, pump);
        SafeTick(world, .25f);
        Require(world.SteelPipes.Broken(JunctionTile), "new winter water should burst the repaired bare tile again");

        SkipClock(world, 120 * data.DaySeconds - world.Time);
        int index = Terrain.TileIndex(JunctionTile);
        Work(world, 12, () => world.SteelPipes.Excavation(index) == 1);
        Require(worker.Tool == "steel_hammer" && worker.WorkState == WorkerWorkState.Repairing,
            "the worker should fetch a hammer and reach the first pipe");
        Require(world.SteelPipes.StageOf(index) == SteelPipes.RepairStage.Repairing && world.SteelPipes.Excavation(index) == 1,
            "the worker should open the ground before repairing the pipe");
        float remaining = world.SteelPipes.RepairSecondsLeft(JunctionTile);
        Require(remaining > 0 && remaining < world.SteelPipes.RepairSecondsLeft(second), "the worker should do some work on the first pipe before saving");
        var saved = world.Serialize();
        world.Deserialize(saved);
        var loadedWorker = world.Workers.Single(w => w.Id == worker.Id);
        Require(world.SteelPipes.Insulated(PumpTile) && world.SteelPipes.RepairSecondsLeft(JunctionTile) == remaining && world.SteelPipes.Excavation(index) == 1
            && World.HasPipeRepairDuty(loadedWorker, JunctionTile) && World.HasPipeRepairDuty(loadedWorker, second),
            "loading should restore the insulated pipe, open ground, unfinished repair and both Repair duties");
        Work(world, 8, () => world.SteelPipes.Excavation(index) < 1);
        Require(world.SteelPipes.StageOf(index) == SteelPipes.RepairStage.Backfilling && world.SteelPipes.Excavation(index) is > 0 and < 1
            && world.PipeReading(JunctionTile) == (0, 0), "the pipe should stay disconnected while the worker fills the hole");
        Work(world, 20, () => !world.SteelPipes.Broken(second));
        Require(!world.SteelPipes.Broken(JunctionTile) && !world.SteelPipes.Broken(second) && world.SteelPipes.Excavation(index) == 0,
            "a restored worker should finish repairs on both tiles in order");

        var loadedBarrel = world.Find(barrel.Id)!;
        received = loadedBarrel.Inventory[Water.Liquid];
        PumpFully(world, world.Find(pump.Id)!);
        Require(world.PipeReading(second).FlowRate == 5, "repairing both sections should bring the pump's pressure to the downstream pipe");
        Work(world, 4);
        Require(loadedBarrel.Inventory[Water.Liquid] > received, "the repaired pipe should deliver more water to the same barrel");
        world.Player = second + Vector2.Down;
        Require(world.Construction.TakeUpPipe(second) && !World.HasPipeRepairDuty(loadedWorker, second)
            && World.HasPipeRepairDuty(loadedWorker, JunctionTile), "taking up a pipe should remove only the duty on that tile");
    }

    private static void CheckWorkerReachesAPipeBelowAPlumbedCabin(GameData data) {
        var (world, pump, _) = PumpAndBarrel(data);
        var cabin = ExtendSouth(world, ThingKind.Hut);
        foreach (var tile in new[] { PumpTile, JunctionTile, JunctionTile + Vector2I.Down })
            world.SteelPipes.Insulate(tile);
        PumpFully(world, pump);
        Work(world, 3);
        Require(world.PipeReading(SouthTankTile).Liters == 1, "the pump should fill the inlet under the cabin");
        SkipClock(world, 90 * data.DaySeconds - world.Time);
        world.Tick(.1f);
        Require(world.SteelPipes.Broken(SouthTankTile), "the cabin's inlet should burst in winter");

        SkipClock(world, 120.12f * data.DaySeconds - world.Time);
        world.Player = cabin.Pos + Vector2.Left * 3;
        world.Look();
        var worker = AddWorker(world, world.Player);
        worker.Tool = "steel_hammer";
        Give(world, Inventory.Coins, worker.Wage);
        world.SetPipeRepairDuty(worker, SouthTankTile, true);
        Work(world, 14, () => !world.SteelPipes.Broken(SouthTankTile));
        Require(!world.SteelPipes.Broken(SouthTankTile) && world.CanStand(worker.Pos)
            && worker.Pos.DistanceTo(cabin.ToWorld(BarrelHaul.LadderApproach)) < .11f,
            $"the worker should repair the tile from outside the cabin. Worker status: {worker.Status}.");
        PumpFully(world, pump);
        Require(world.PipeReading(SouthTankTile).FlowRate == 5, "the repaired cabin inlet should regain the pump's pressure");
    }

    private static void CheckWorkerRepairsAPumpIntakeAtTheFrozenLake(GameData data) {
        var world = EmptyWorld(data);
        var bank = Terrain.WaterPoint(Terrain.Lake + Vector2.Up);
        var intake = Terrain.TileAt(bank + Vector2.Down * 1.1f);
        world.Player = (Vector2)intake + World.BellowsStand;
        Give(world, world.Data.Buildings[ThingKind.Pump].Cost);
        var pump = world.Construction.Build(ThingKind.Pump, intake);
        Require(pump != null, "the pump should have its intake in the lake and its handle on the bank");
        LayPipe(world, intake);

        SkipClock(world, 90.12f * data.DaySeconds - world.Time);
        world.Pump(pump!);
        Work(world, 3, () => world.SteelPipes.Broken(intake) && pump!.FlowRate == 0);
        Require(world.LakeIce.Frozen && world.SteelPipes.Broken(intake) && pump!.FlowRate == 0,
            "the bare intake should burst under the ice before the pump loses its pressure");
        world.Look();
        var worker = AddWorker(world, world.Player + Vector2.Up);
        worker.Tool = "steel_hammer";
        Give(world, Inventory.Coins, worker.Wage);
        world.SetPipeRepairDuty(worker, intake, true);
        Work(world, 14, () => !world.SteelPipes.Broken(intake));
        Require(!world.SteelPipes.Broken(intake) && world.CanStand(worker.Pos),
            $"the worker should be able to reach and repair the lake inlet. Worker status: {worker.Status}.");
    }

    private static void CheckVersion58PipesLoadAfterUpdatingADisposableCopy(GameData data) {
        var (world, pump, barrel) = PumpAndBarrel(data);
        var jam = PumpTile + Vector2I.Down * 3;
        LayPipe(world, jam);
        var jamBarrel = world.Add(ThingKind.Barrel, jam);
        InstallPlumbing(world, jamBarrel);
        jamBarrel.Inventory.Add(BerryJam.Liquid, 4);
        PumpFully(world, pump);
        Work(world, 3);
        SkipClock(world, 90.12f * data.DaySeconds - world.Time);
        var hole = Terrain.Lake.Round();
        world.LakeIce.Break(LakeIce.SiteAt(hole));
        var prior = JsonNode.Parse(world.Serialize())!.AsObject();
        Require(prior["Version"]?.GetValue<int>() == new SaveState().Version, "a save with winter pipe state should carry the current version");
        prior["Version"] = 58;
        Require(prior.Remove("PipeRepairs"), "the save fixture must contain the repair field it removes");
        var upgraded = prior.DeepClone();
        upgraded["Version"] = new SaveState().Version;
        var loaded = EmptyWorld(data);
        loaded.Deserialize(upgraded.ToJsonString());
        Require(prior["Version"]?.GetValue<int>() == 58, "preparing the upgraded copy should preserve the starting save");
        var pipe = loaded.PipeReading(EastTankTile);
        Require(loaded.SteelPipes.Laid(EastTankTile) && !loaded.SteelPipes.Broken(EastTankTile) && !loaded.SteelPipes.Insulated(EastTankTile)
            && pipe.Liters == 1 && pipe.FlowRate > 0 && loaded.Find(barrel.Id)?.Inventory[Water.Liquid] == barrel.Inventory[Water.Liquid]
            && loaded.PipeLiquid(jam) == BerryJam.Liquid && loaded.LakeIce.IsOpenHole(hole),
            "an existing save should keep its connected pipes, standing water, pressure, stored water, jam and open ice hole");
        loaded.Tick(.05f);
        Require(loaded.SteelPipes.Broken(EastTankTile) && !loaded.SteelPipes.Broken(jam),
            "after loading a winter settlement, ordinary simulation should burst the bare water pipe and spare the jam pipe");
    }
}
