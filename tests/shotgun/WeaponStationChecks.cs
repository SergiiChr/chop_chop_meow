using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static PlayerSteps;
using static SetupSteps;
using static ShotgunSteps;
using static WolfSteps;
using static WorkerSteps;
using static WorldSteps;

/// <summary>What the weapon station makes, with which tools, and who has to work it.</summary>
internal static class WeaponStationChecks {
    public static void Run(GameData data) {
        Test(CheckASteelChiselCutsTenCasingsFromOnePipe, data);
        Test(CheckAShellTakesTwoSecondsAtTheLeverAndWaitsWhileNobodyHoldsIt, data);
        Test(CheckASteelHammerBuildsAShotgunWithEmptyBarrels, data);
        Test(CheckAWorkerPressesShellsAtTheWeaponStation, data);
    }

    private static void CheckASteelChiselCutsTenCasingsFromOnePipe(GameData data) {
        var world = EmptyWorld(data);
        var station = WeaponStation(world);
        Give(world, "steel_pipe"); Give(world, "stone_chisel");
        Require(!world.SlotTool(station, "stone_chisel"), "the weapon station's chisel slot should refuse a stone chisel");
        world.QueueBatch(station, Shotguns.Casing);
        Work(world, 12);
        Require(station.Inventory[Shotguns.Casing] == 0, "casings should not be cut with a stone chisel alone");

        Give(world, "steel_chisel");
        Require(world.SlotTool(station, "steel_chisel"), "the chisel slot should take a steel chisel");
        Work(world, 12, () => station.Inventory[Shotguns.Casing] > 0);

        Require(station.Inventory[Shotguns.Casing] == 10 && world.Backpack["steel_pipe"] == 0, "one steel pipe should make ten casings");
    }

    private static void CheckAShellTakesTwoSecondsAtTheLeverAndWaitsWhileNobodyHoldsIt(GameData data) {
        var world = EmptyWorld(data);
        var station = WeaponStation(world);
        Give(world, Shotguns.Casing); Give(world, Explosives.Powder); Give(world, "steel_parts");
        world.QueueBatch(station, Shotguns.Shell);

        SnapTick(world, 1.8f);
        Require(station.Processing && station.Inventory[Shotguns.Shell] == 0, "a shell should still be in the press 1.8 seconds in");
        world.Player = station.Pos + new Vector2(8, 0);
        SnapTick(world, 3);
        Require(station.Inventory[Shotguns.Shell] == 0, "the press should wait while nobody holds its lever");
        world.Player = station.Pos + new Vector2(1.1f, 0);
        SnapTick(world, .4f);

        Require(station.Inventory[Shotguns.Shell] == 1 && station.Inventory.Count == 1, "two seconds at the lever should turn a casing, powder and steel parts into one shell");
    }

    private static void CheckASteelHammerBuildsAShotgunWithEmptyBarrels(GameData data) {
        var world = EmptyWorld(data);
        var station = WeaponStation(world);
        Give(world, "steel_pipe", 2); Give(world, "wood_parts", 2); Give(world, "steel_parts", 2); Give(world, "steel_hammer");
        Require(world.SlotTool(station, "steel_hammer"), "the hammer slot should take a steel hammer");
        world.QueueBatch(station, Shotguns.Item);
        Work(world, 12, () => station.Rounds == 1);
        world.Collect(station);

        string? gun = world.Backpack.Items.Keys.FirstOrDefault(Shotguns.Is);
        Require(gun != null && Loaded(world, gun) == 0, "the weapon station should make one shotgun with nothing in its barrels");
        Require(world.Backpack["steel_pipe"] == 0 && world.Backpack["wood_parts"] == 0 && world.Backpack["steel_parts"] == 0, "a shotgun should take two pipes, two wood parts and two steel parts");
    }

    private static void CheckAWorkerPressesShellsAtTheWeaponStation(GameData data) {
        var world = WorkDay(data);
        var station = WeaponStation(world);
        station.Inventory.Add(Shotguns.Casing, 2); station.Inventory.Add(Explosives.Powder, 2); station.Inventory.Add("steel_parts", 2);
        world.SetRecipe(station, Shotguns.Shell);
        Staff(world, station, JobKind.Produce);
        world.Player = station.Pos + new Vector2(12, 0);

        Work(world, 30, () => station.Inventory[Shotguns.Shell] == 2);

        Require(station.Inventory[Shotguns.Shell] == 2, "a worker with the Produce job should press both shells with no player at the station");
    }

    /// <summary>A weapon station with the player standing at it, its tool slots empty.</summary>
    private static Thing WeaponStation(World world) {
        var station = world.Add(ThingKind.WeaponStation, Site(0, 4));
        world.Player = station.Pos + new Vector2(1.1f, 0);
        return station;
    }
}
