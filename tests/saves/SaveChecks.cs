using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;
using System.Linq;
using System.Text.Json.Nodes;

/// <summary>Checks of saves: what a load brings back, and what a save the game cannot take is refused with.</summary>
public static class SaveChecks {
    public static void Run(GameData data) {
        Test(CheckLoadKeepsBatchesOrdersMarketAndWorkerCargo, data);
        Test(CheckSaveWithUnknownItemRefused, data);
        Test(CheckSaveFromAnotherVersionIsRefused, data);
        Test(CheckSaveWithInvalidCombatMovementRefused, data);
    }

    /// <summary>A load brings back a running furnace batch, a cart order on its way, market prices and demand, and a worker's cargo and destination.</summary>
    private static void CheckLoadKeepsBatchesOrdersMarketAndWorkerCargo(GameData data) {
        var saved = EmptyWorld(data);
        var furnace = saved.Add(ThingKind.Furnace, new Vector2(14, 17));
        furnace.Inventory.Add("wood", 2);
        furnace.Processing = true;
        furnace.Progress = 2.5f;
        PlaceOrder(saved, new TradeOrder { Goods = new() { ["wood"] = 4 }, Buying = true, Value = 7.5f, Elapsed = 17, Signpost = 31 });
        SetMarket(saved, "wood", 1.1f, 1.4f);
        var worker = AddWorker(saved, new Vector2(15, 18));
        worker.Bag.Add("stone", 2);
        worker.Destination = furnace.Id;
        var loaded = EmptyWorld(data);
        loaded.Deserialize(saved.Serialize());
        var loadedFurnace = loaded.Find(furnace.Id);
        Require(loadedFurnace != null, "save/load should keep the furnace");
        Require(loadedFurnace.Processing, "save/load should keep the batch running");
        Require(Math.Abs(loadedFurnace.Progress - 2.5f) < .01f, "save/load should keep the batch's progress");
        Require(loaded.Orders.Count == 1, "save/load should preserve the order");
        Require(Math.Abs(loaded.Orders[0].Elapsed - 17) < .01f, "save/load should preserve the order's elapsed cart time");
        Require(loaded.Orders[0].Goods["wood"] == 4, "save/load should preserve the order's goods");
        Require(Math.Abs(loaded.KnownPrice("wood") - 1.1f) < .01f, "save/load should preserve market prices");
        Require(loaded.Workers.Count == 1, "save/load should keep the worker");
        Require(loaded.Workers[0].Bag["stone"] == 2, "save/load should preserve worker cargo");
        Require(loaded.Workers[0].Destination == furnace.Id, "save/load should preserve the worker's destination");
        Require(Math.Abs(loaded.Demand("wood") - 1.4f) < .01f,
                "save/load should preserve market demand");
    }

    /// <summary>A save naming an item the game does not know, in the backpack or as a worker's tool, is refused with a clear reason instead of failing mid-game.</summary>
    private static void CheckSaveWithUnknownItemRefused(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "tin_can", 2);
        var worker = AddWorker(world, new Vector2(12, 12));
        worker.Tool = "steel_hammer"; worker.Bag.Add("wood", 2);
        // An anvil does not make pickaxes, which are made at the bench.
        world.SetRecipe(world.Add(ThingKind.Anvil, new Vector2(10, 10)), "steel_parts");
        string json = world.Serialize();
        EmptyWorld(data).Deserialize(json);
        foreach (var edit in new[] { ("\"tin_can\"", "\"unobtainium\""), ("\"steel_hammer\": 1", "\"unobtainium\": 1"), ("\"wood\": 2", "\"unobtainium\": 2"), ("\"Keep\": \"steel_parts\"", "\"Keep\": \"steel_pick\"") }) {
            bool refused = false;
            try { EmptyWorld(data).Deserialize(Patch(json, edit)); } catch (InvalidOperationException error) { refused = error.Message.Contains("unknown items"); }
            Require(refused, $"a save with {edit.Item2} in place of {edit.Item1} should be refused with a clear reason");
        }
    }

    /// <summary>A save from another version of the game is refused with a clear reason, never converted.</summary>
    private static void CheckSaveFromAnotherVersionIsRefused(GameData data) {
        var save = JsonNode.Parse(EmptyWorld(data).Serialize())!;
        Require(save["Version"]!.GetValue<int>() >= 78, "writes must carry a version that protects the fitted Water pump engine");
        int future = save["Version"]!.GetValue<int>() + 1;
        foreach (int version in new[] { 5, 74, 75, 76, 77, future }) {
            save["Version"] = version;
            bool refused = false;
            try { EmptyWorld(data).Deserialize(save.ToJsonString()); } catch (InvalidOperationException error) { refused = error.Message.Contains("another version"); }
            Require(refused, $"version {version} should be refused with a clear reason");
        }
    }

    private static void CheckSaveWithInvalidCombatMovementRefused(GameData data) {
        var world = EmptyWorld(data);
        PlaceWolf(world, new Wolf { Pos = world.Player + Vector2.Right * 2 });
        string json = world.Serialize();
        EmptyWorld(data).Deserialize(json);

        foreach (var (field, invalid) in new[] {
            ("Recover", "1"), ("Threaten", "-1"), ("Circle", "1e50"),
            ("DoorTime", "-1"), ("DoorFromY", "1e50"), ("DoorBodyX", "1e50")
        }) {
            bool refused = false;
            try {
                EmptyWorld(data).Deserialize(Patch(json, ($"\"{field}\": 0", $"\"{field}\": {invalid}")));
            } catch (InvalidOperationException error) {
                refused = error.Message.Contains("invalid wolf movement") || error.Message.Contains("out of range");
            }
            Require(refused, $"a save should reject invalid {field} before play");
        }
    }
}
