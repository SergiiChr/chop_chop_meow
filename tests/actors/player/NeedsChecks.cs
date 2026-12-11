using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>Checks of the player's hunger and thirst: what food and water give, sprinting, and the stomach's growl.</summary>
public static class NeedsChecks {
    public static void Run(GameData data) {
        Test(CheckStomachGrowlsAsFoodRunsLow, data);
        Test(CheckSprintBurnsFood, data);
        Test(CheckStewQuenchesThirstAndRawWheatCannotBeEaten, data);
        Test(CheckBerriesFeedMoreWhenPrepared, data);
        Test(CheckFoodInStorageIsEatenWhereItLies, data);
        Test(CheckJamInACookingTableIsEatenALiterAtATime, data);
        Test(CheckStorageOutOfReachIsNotEatenFrom, data);
    }

    private static void CheckFoodInStorageIsEatenWhereItLies(GameData data) {
        var world = EmptyWorld(data);
        var chest = world.Add(ThingKind.Chest, world.Player + Vector2.Right);
        chest.Inventory.Add("bread", 2);
        StockVessel(world, chest.Inventory, Water.Empty, Water.Liquid, 3);
        SetNeeds(world, hunger: 20, thirst: 20);
        Require(world.Edible(chest.Inventory, "bread") && !world.Edible(chest.Inventory, "wood"), "bread in a chest should be edible and wood should not");
        world.Consume(chest.Inventory, "bread");
        Require(world.Hunger == 20 + data.Items["bread"].Hunger && chest.Inventory["bread"] == 1 && world.Backpack["bread"] == 0,
            "eating bread from a chest should take one from the chest, not the backpack");
        world.Consume(chest.Inventory, Vessels.First(chest.Inventory, Water.Empty, Water.Liquid, 3)!);
        Require(Vessels.Count(chest.Inventory, Water.Empty, Water.Liquid, 2) == 1 && world.Thirst > 53, "drinking from a bottle in a chest should leave it there, a liter emptier");
    }

    private static void CheckJamInACookingTableIsEatenALiterAtATime(GameData data) {
        var world = EmptyWorld(data);
        var table = world.Add(ThingKind.Cooktable, world.Player + Vector2.Right * 1.5f);
        table.Inventory.Add(BerryJam.Liquid, 3);
        SetNeeds(world, hunger: 1);
        Require(world.Edible(table.Inventory, BerryJam.Liquid), "jam the table made should be edible where it lies");
        world.Consume(table.Inventory, BerryJam.Liquid);
        Require(world.Hunger == 100 && table.Inventory[BerryJam.Liquid] == 2, "eating from the table should take one liter of its jam");
    }

    private static void CheckStorageOutOfReachIsNotEatenFrom(GameData data) {
        var world = EmptyWorld(data);
        var chest = world.Add(ThingKind.Chest, world.Player + Vector2.Right * (World.ItemReach + 5));
        chest.Inventory.Add("bread", 1);
        SetNeeds(world, hunger: 20);
        world.Consume(chest.Inventory, "bread");
        Require(world.Hunger == 20 && chest.Inventory["bread"] == 1, "food in storage out of reach should stay there");
    }

    private static void CheckStomachGrowlsAsFoodRunsLow(GameData data) {
        var world = EmptyWorld(data);
        var heard = Listen(world);
        // Seconds that burn a hundredth of a full stomach.
        float hundredth = 1 / data.HungerPerSecond;
        SetNeeds(world, hunger: 21.5f); world.Tick(hundredth);
        Require(heard.Count == 0, "a stomach with over a fifth of its food left should stay quiet");
        world.Tick(hundredth);
        Require(heard.SequenceEqual(new[] { "stomach_growl" }), "the stomach should growl as food falls under a fifth");
        world.Tick(hundredth);
        Require(heard.Count == 1, "the stomach should stay quiet until another twentieth of its food is gone");
        SetNeeds(world, hunger: 15.5f); world.Tick(hundredth);
        Require(heard.Count == 2, "the stomach should growl again as food falls under 15%");
    }

    private static void CheckSprintBurnsFood(GameData data) {
        (float Hunger, float Thirst) Burned(bool sprinting) {
            var world = new World(data);
            world.Me.Sprinting = sprinting;
            for (int i = 0; i < 10; i++) world.Tick(1);
            return (100 - world.Hunger, 100 - world.Thirst);
        }
        var (walking, sprinting) = (Burned(false), Burned(true));
        Require(Math.Abs(sprinting.Hunger / walking.Hunger - data.SprintDrain) < .001f && Math.Abs(sprinting.Thirst / walking.Thirst - data.SprintDrain) < .001f,
                "sprinting must drain food and drink sprintDrain times as fast");
    }

    private static void CheckBerriesFeedMoreWhenPrepared(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "berries", 1); Give(world, "crushed_berries", 1); Give(world, "canned_jam", 1);
        string jam = GiveVessel(world, Water.Empty, BerryJam.Liquid, 3);
        SetNeeds(world, hunger: 20);
        world.Consume("berries");
        Require(world.Hunger == 25, "a berry should restore five hunger");
        world.Consume("crushed_berries");
        Require(world.Hunger == 80, "crushed berries should restore their ten berries plus five");
        world.Consume("canned_jam");
        Require(world.Hunger == 100 && world.Backpack["canned_jam"] == 0, "a can of jam should fill but not overfill the hunger bar");
        SetNeeds(world, hunger: 1);
        world.Consume(jam);
        Require(world.Hunger == 100 && Vessels.Count(world.Backpack, Water.Empty, BerryJam.Liquid, 2) == 1, "drinking jam should use one liter and leave the bottle");
    }

    /// <summary>Stew still restores thirst, and raw wheat only says it needs cooking.</summary>
    private static void CheckStewQuenchesThirstAndRawWheatCannotBeEaten(GameData data) {
        var world = EmptyWorld(data);
        SetNeeds(world, 20, 20, 50);
        Give(world, "meat_stew", 1); Give(world, "wheat", 1);
        world.Consume("meat_stew");
        var stew = data.Items["meat_stew"];
        Require(world.Thirst == 20 + stew.Thirst, "meat stew should water by its data");
        Require(world.Backpack["meat_stew"] == 0, "meat stew should be used up");
        world.Consume("wheat");
        Require(world.Backpack["wheat"] == 1, "raw wheat should not be eaten as it is");
        Require(data.IsFood("wheat"), "raw wheat should count as food for compost and wolves");
        Require(data.IsConsumable("wheat"), "raw wheat should count as consumable");
        Require(!data.IsFood(Water.Liquid) && !data.IsFood(Water.Empty), "water should not be food");
        Require(data.VesselOf(Water.Empty, Water.Liquid)?.Thirst > 0, "water should be drinkable from its bottle");
        Require(!data.IsFood("tin_can"), "cans should not be food");
    }
}
