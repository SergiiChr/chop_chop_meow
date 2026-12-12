using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static ShotgunSteps;
using static WolfSteps;
using static WorkerSteps;
using static WorldSteps;

/// <summary>The Weapon station returns the item put in for service, instead of making another one.</summary>
internal static class WeaponServiceChecks {
    internal static void Run(GameData data) {
        Test(CheckServiceTakesFourSecondsAndReturnsTheSameShotgun, data);
        Test(CheckTheServiceInputTakesAWeaponButNotCraftingMaterials, data);
        Test(CheckAWorkerCanServiceAWeapon, data);
        Test(CheckServiceWaitsForTheCurrentCraftingBatch, data);
        Test(CheckAWeaponWaitsInTheInputUntilTheOutputIsEmpty, data);
        Test(CheckServicePicksUpWhereItLeftOffAfterLoading, data);
        Test(CheckServiceProgressUpdatesTheStationInPlace, data);
    }

    private static void CheckServiceTakesFourSecondsAndReturnsTheSameShotgun(GameData data) {
        var (world, gun) = Armed(data, spare: 12);
        FireRounds(world, gun, 10);
        SnapTick(world, Shotguns.ReloadSeconds(2) + .1f);
        Require(Loaded(world, gun) == 2 && world.Describe(gun, world.Backpack.Inventory).Contains("Damaged"), "a loaded Damaged shotgun is needed for this check");
        var station = WeaponStation(world);
        var service = station.WeaponService!;
        Require(world.Transfer(world.Backpack, service.Input, gun, 1) == 1
            && world.Describe(gun, service.Input).Contains("Damaged"), "loading the shotgun should put it in the Service input without resetting its condition");
        var at = world.Player;
        world.Player = station.Pos + Vector2.Right * 4;
        SnapTick(world, 1);
        Require(station.Progress == 0, "a Weapon station should wait for someone to work it");
        world.Player = at;

        SnapTick(world, 3.9f);
        Require(service.Output[gun] == 0 && station.Progress is > 3.8f and < 4, "the gun should not be ready after 3.9 seconds of work");
        SnapTick(world, .12f);

        Require(world.Transfer(service.Output, world.Backpack, gun, 1) == 1, "the output should return the same shotgun");
        Require(!world.Describe(gun, world.Backpack.Inventory).Contains("Damaged") && Loaded(world, gun) == 2,
            "service should reset the condition without changing the shells");
        FireRounds(world, gun, 1);
        Require(!world.Describe(gun, world.Backpack.Inventory).Contains("Damaged"), "a serviced shotgun should begin with a fresh ten shots");
    }

    private static void CheckTheServiceInputTakesAWeaponButNotCraftingMaterials(GameData data) {
        var world = EmptyWorld(data);
        var station = WeaponStation(world);
        var service = station.WeaponService!;
        Give(world, "wood_parts"); Give(world, "steel_axe");
        Require(world.Transfer(world.Backpack, service.Input, "wood_parts", 1) == 0, "the Service input should refuse wood parts");
        Require(world.Transfer(world.Backpack, service.Output, "steel_axe", 1) == 0, "players should not load the output");
        Require(world.Transfer(world.Backpack, service.Input, "steel_axe", 1) == 1, "the Service input should accept a melee weapon too");
        SnapTick(world, 4.02f);
        Require(service.Output["steel_axe"] == 1 && station.Inventory.Count == 0, "service should return the axe and use no crafting ingredients");
    }

    private static void CheckAWorkerCanServiceAWeapon(GameData data) {
        var world = WorkDay(data);
        var station = WeaponStation(world);
        var service = station.WeaponService!;
        Give(world, "steel_axe");
        Require(world.Transfer(world.Backpack, service.Input, "steel_axe", 1) == 1, "the axe should go into the Service input");
        Staff(world, station, JobKind.Produce);
        world.Player = station.Pos + Vector2.Right * 12;

        Work(world, 25, () => service.Output["steel_axe"] == 1);

        Require(service.Output["steel_axe"] == 1, "a worker with the Produce job should service the weapon without a player nearby");
    }

    private static void CheckServiceWaitsForTheCurrentCraftingBatch(GameData data) {
        var world = EmptyWorld(data);
        var station = WeaponStation(world);
        var service = station.WeaponService!;
        Give(world, Shotguns.Casing); Give(world, Explosives.Powder); Give(world, "steel_parts"); Give(world, "steel_axe");
        world.QueueBatch(station, Shotguns.Shell);
        SnapTick(world, .4f);
        Require(station.Processing, "the Weapon station should already be working its shell press");
        float pressing = station.Progress;
        Require(world.Transfer(world.Backpack, service.Input, "steel_axe", 1) == 1, "the axe should go into the Service input while the press runs");

        SnapTick(world, .4f);
        Require(station.Processing && station.Progress > pressing && !service.Queued && service.Input["steel_axe"] == 1,
            "service should not interrupt the batch already in progress");
        SnapTick(world, 5.3f);

        Require(station.Inventory[Shotguns.Shell] == 1 && service.Output["steel_axe"] == 1,
            "the press should finish its shell and then service the axe automatically");
    }

    private static void CheckAWeaponWaitsInTheInputUntilTheOutputIsEmpty(GameData data) {
        var world = EmptyWorld(data);
        var station = WeaponStation(world);
        var service = station.WeaponService!;
        string first = GiveDamagedShotgun(world, loaded: 1);
        string second = GiveDamagedShotgun(world, spent: 1);
        Require(world.Transfer(world.Backpack, service.Input, first, 1) == 1, "the first shotgun should go into the Service input");
        SnapTick(world, 4.1f);
        Require(service.Output[first] == 1, "the first shotgun should come out before loading the second");
        Require(world.Transfer(world.Backpack, service.Input, second, 1) == 1, "the next shotgun should fit while the first waits to be taken");

        SnapTick(world, 4.1f);
        Require(service.Input[second] == 1 && station.Progress == 0 && service.Output[first] == 1,
            "the second shotgun should wait in the input rather than displacing the first");
        Require(world.Transfer(service.Output, world.Backpack, first, 1) == 1, "the first shotgun should come out of the Service output");
        SnapTick(world, 4.1f);

        Require(service.Output[second] == 1, "clearing the output should let the next shotgun be serviced automatically");
    }

    private static void CheckServicePicksUpWhereItLeftOffAfterLoading(GameData data) {
        var world = EmptyWorld(data);
        var station = WeaponStation(world);
        string gun = GiveDamagedShotgun(world, loaded: 1, spent: 1);
        Require(world.Transfer(world.Backpack, station.WeaponService!.Input, gun, 1) == 1, "the shotgun should go into the Service input");
        SnapTick(world, 1.75f);
        string save = world.Serialize();
        SnapTick(world, 2.3f);
        Require(station.WeaponService.Output[gun] == 1, "the shotgun should finish before the load");

        world.Deserialize(save);
        var savedStation = world.Find(station.Id)!;
        var loaded = savedStation.WeaponService!;
        Require(loaded.Queued && savedStation.Progress is > 1.7f and < 1.8f && loaded.Output[gun] == 0, "loading should put the service back where it was");
        SnapTick(world, 2.3f);

        Require(loaded.Output[gun] == 1 && Shotguns.Loaded(new InventoryView(loaded.Output), gun) == 1 && Shotguns.Spent(new InventoryView(loaded.Output), gun) == 1,
            "the saved workpiece should come out with the same shell and casing");
    }

    private static void CheckServiceProgressUpdatesTheStationInPlace(GameData data) {
        var world = EmptyWorld(data);
        var station = WeaponStation(world);
        string gun = GiveDamagedShotgun(world, loaded: 1);
        Require(world.Transfer(world.Backpack, station.WeaponService!.Input, gun, 1) == 1, "the shotgun should go into the Service input");
        var updates = new WorldUpdates();
        var key = new EntryKey(EntryKey.Thing, station.Id);

        SnapTick(world, .5f);
        byte[] before = updates.Capture(world)[key];
        var copy = WorldUpdates.Read<Thing>(before);
        SnapTick(world, .5f);
        byte[] after = updates.Capture(world)[key];

        Require(updates.SetNumbers(copy, before, after) && copy.Progress is > .95f and < 1.05f,
            "advancing service should only update the station's timer, without decoding its inventory slots again");
    }
}
