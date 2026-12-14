using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static CabinSteps;
using static SetupSteps;
using static WorldSteps;
using static PlayerSteps;
using static WorkerSteps;

/// <summary>Checks of building: where a building goes, what it costs, and dismantling it.</summary>
public static class BuildingChecks {
    public static void Run(GameData data) {
        Test(CheckDismantlingABuildingReturnsItsCostAndContents, data);
        Test(CheckBuildingsKnockIntoPlaceAndClatterDown, data);
        Test(CheckDismantlingWhatDoesNotFitLeavesItInABox, data);
        Test(CheckBuildingPlacementTakesANearbyClearTileAndSpendsItsCost, data);
        Test(CheckTurnedFurnaceBlocksItsBellowsAndLeavesBothWorkSpotsOpen, data);
        Test(CheckPlayerCanWalkOutOfBellowsAfterLoading, data);
        Test(CheckBuildingsLeaveRoomForTheFurnaceBellowsAndWorkSpots, data);
        Test(CheckFurnaceBellowsLeaveAnExistingPumpHandleClear, data);
    }

    private static void CheckDismantlingABuildingReturnsItsCostAndContents(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 20);
        Give(world, "wood", 8); Give(world, "stone", 30);
        var chest = world.Construction.Build(ThingKind.Chest, world.Player + new Vector2(2, 0))!;
        world.Transfer(world.Backpack, chest.Inventory, "stone", 30);
        Require(world.Backpack["wood"] == 0 && world.Backpack["stone"] == 0, "building the chest and filling it should empty the backpack");
        Require(world.Construction.Dismantle(chest), "the player should dismantle a chest in reach");
        Require(world.Find(chest.Id) == null, "a dismantled chest should be gone");
        Require(world.Backpack["wood"] == 8 && world.Backpack["stone"] == 30, "dismantling a chest should return its 8 wood and the 30 stone in it");
        Require(!world.Things.Any(t => t.Kind == ThingKind.Grave), "with room in the backpack nothing should go into a box");

        Give(world, "wood", 12); Give(world, "stone", 8);
        var cabin = world.Construction.Build(ThingKind.Hut, world.Player + new Vector2(-4, 0))!;
        StepInside(world, cabin);
        Require(!world.Construction.Dismantle(cabin) && world.Find(cabin.Id) != null, "a cabin someone shelters in should not come down");
    }

    private static void CheckBuildingsKnockIntoPlaceAndClatterDown(GameData data) {
        var world = EmptyWorld(data);
        var heard = Listen(world);
        Give(world, data.Buildings[ThingKind.Chest].Cost);
        var chest = BuildAt(world, ThingKind.Chest, new Vector2(22, 20));
        Require(heard.SequenceEqual(new[] { "place_building" }), "a building should knock into place as it goes up");
        Give(world, data.Buildings[ThingKind.Campfire].Cost);
        heard.Clear(); BuildAt(world, ThingKind.Campfire, new Vector2(17, 23));
        Require(heard.SequenceEqual(new[] { "place_building", "start_fire" }), "a campfire should knock into place and catch fire");
        world.Player = new Vector2(20, 20);
        heard.Clear(); world.Construction.Dismantle(chest);
        Require(heard.SequenceEqual(new[] { "take_down_building" }), "a building taken down should clatter apart");
    }

    private static void CheckDismantlingWhatDoesNotFitLeavesItInABox(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 20);
        Give(world, "planks", 10);
        var bench = world.Construction.Build(ThingKind.Bench, world.Player + new Vector2(2, 0))!;
        Give(world, "stone", 24 * 64);
        Require(world.Backpack.Room("planks") == 0, "the fixture should fill the backpack");
        Require(world.Construction.Dismantle(bench), "the player should dismantle a bench in reach");
        var box = world.Things.Single(t => t.Kind == ThingKind.Grave);
        Require(box.Inventory["planks"] == 10 && box.Pos == bench.Pos, "the planks that do not fit should wait in a recovery box where the bench stood");
    }

    private static void CheckBuildingPlacementTakesANearbyClearTileAndSpendsItsCost(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "wood", 8);
        Require(world.Construction.Build(ThingKind.Chest, Terrain.Spawn) == null,
                "building placement must reject the player arrival tile");
        var chest = world.Construction.Build(ThingKind.Chest, Terrain.Spawn + new Vector2(2, 0));
        Require(chest != null, "building placement should accept a nearby clear tile");
        Require(chest.Kind == ThingKind.Chest, "building placement should build the chosen kind");
        Require(world.Backpack["wood"] == 0, "building placement should spend its cost");
    }

    private static void CheckTurnedFurnaceBlocksItsBellowsAndLeavesBothWorkSpotsOpen(GameData data) {
        var world = EmptyWorld(data);
        var center = new Vector2(22, 20);
        world.Player = new Vector2(20, 18);
        Give(world, data.Buildings[ThingKind.Reinforced].Cost);
        Require(world.Construction.Build(ThingKind.Reinforced, center, Mathf.Pi / 2) != null, "the turned furnace should fit in the clearing");
        var atBellows = center + new Vector2(2.1f, 0);
        Require(world.CanStand(atBellows) && world.CanStand(center - new Vector2(1.7f, 0)), "the bellows and glass blower work spots must stay open");
        Require(world.CanStand(center + new Vector2(0, -1.6f)), "a quarter-turn must leave the old bellows side open");
        world.Player = center + new Vector2(1.8f, 0);
        var walkIntoBellows = world.Player;
        world.MovePlayer(new Vector2(-.15f, 0));
        Require(world.Player == walkIntoBellows, "walking toward the turned furnace must stop just outside its visible bellows");
    }

    private static void CheckPlayerCanWalkOutOfBellowsAfterLoading(GameData data) {
        var before = EmptyWorld(data);
        var center = new Vector2(22, 20);
        before.Add(ThingKind.Reinforced, center);
        before.Player = center + new Vector2(0, -1.5f);
        var world = EmptyWorld(data);
        world.Deserialize(before.Serialize());
        Require(!world.CanStand(world.Player), "the saved player should load standing inside the new blocker");
        world.MovePlayer(new Vector2(0, -.1f));
        Require(world.Player.Y < center.Y - 1.55f, "a saved player inside the bellows must be able to start walking out");
        world.MovePlayer(new Vector2(0, -.2f));
        Require(world.CanStand(world.Player) && world.Player.Y < center.Y - 1.75f, "the saved player must reach open ground beyond the bellows");
    }

    private static void CheckBuildingsLeaveRoomForTheFurnaceBellowsAndWorkSpots(GameData data) {
        var world = EmptyWorld(data);
        var center = new Vector2(22, 20);
        world.Player = new Vector2(20, 18);
        Give(world, data.Buildings[ThingKind.Reinforced].Cost);
        Give(world, data.Buildings[ThingKind.Anvil].Cost);
        var bellowsSide = center + new Vector2(1.45f, 1.04f);
        var bellowsApproach = center + new Vector2(2.79f, 0);
        var glassApproach = center - new Vector2(2.3f, 0);
        var anvil = BuildAt(world, ThingKind.Anvil, bellowsApproach);
        var nearAnvil = world.Player;
        world.Player = new Vector2(20, 18);
        Require(world.Construction.PlacementBlock(ThingKind.Reinforced, center, rotation: Mathf.Pi / 2) != null,
            "the furnace must leave room at its bellows when built beside an existing anvil");
        world.Player = nearAnvil;
        Require(world.Construction.Dismantle(anvil), "the player should clear the anvil from the approach");
        world.Player = new Vector2(20, 18);
        Require(world.Construction.Build(ThingKind.Reinforced, center, Mathf.Pi / 2) != null, "the furnace must fit with the bellows approach clear");
        Require(world.Construction.PlacementBlock(ThingKind.Anvil, bellowsSide) != null, "a new anvil must leave room along the bellows");
        Require(world.Construction.PlacementBlock(ThingKind.Anvil, bellowsApproach) != null, "a new anvil must leave room at the bellows work spot");
        Require(world.Construction.PlacementBlock(ThingKind.Anvil, glassApproach) != null, "a new anvil must leave room at the glass blower's work spot");
        Require(world.Construction.PlacementBlock(ThingKind.Anvil, center + new Vector2(0, 2)) == null, "a new anvil should still fit next to the furnace's side");
    }

    private static void CheckFurnaceBellowsLeaveAnExistingPumpHandleClear(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 18);
        Give(world, data.Buildings[ThingKind.Reinforced].Cost);
        var center = new Vector2(22, 20);
        world.Add(ThingKind.Pump, center - new Vector2(0, 3.4f), rotation: Mathf.Pi);
        Require(world.Construction.PlacementBlock(ThingKind.Reinforced, center) == "Leave the pump handle clear.",
            "the furnace must keep its bellows off the existing pump's work spot");
        Require(world.Construction.PlacementBlock(ThingKind.Reinforced, center, rotation: Mathf.Pi) == null,
            "the furnace should fit when its bellows face away from the pump handle");
    }
}
