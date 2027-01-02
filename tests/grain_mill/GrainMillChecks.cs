using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static GrainMillSteps;
using static SetupSteps;
using static WorldSteps;

internal static class GrainMillChecks {
    internal static void Run(GameData data) {
        Test(CheckTheGrainMillMakesExistingFlour, data);
        Test(CheckTheGrainMillStopsForCoalAndWaterAndFinishesAfterReload, data);
        Test(CheckTheGrainMillCanRunAnotherLoadWhenFlourMakesRoom, data);
        Test(() => CheckTheGrainMillLeavesTheNextLoadWaitingAfterSuppliesRunOut(data, .004f));
        Test(() => CheckTheGrainMillLeavesTheNextLoadWaitingAfterSuppliesRunOut(data, .017f));
        Test(CheckTheGrainMillTicksWithoutAllocating, data);
        Test(CheckTheGrainMillFitsItsTriangleCeiling);
    }

    private static void CheckTheGrainMillMakesExistingFlour(GameData data) {
        Require(data.RecipeOf("flour") is { Hand: true, Station: ThingKind.Cooktable, Seconds: 10 },
            "The manual Flour recipe should stay on the recipe map.");
        Require(data.AlternateRecipes("flour").Single().Value is { Station: ThingKind.GrainMill, Seconds: 32, Amount: 16 } batch
            && batch.Inputs.SequenceEqual(new[] { new System.Collections.Generic.KeyValuePair<string, int>("wheat", 16) }),
            "The Grain mill should use the existing wheat and Flour.");
        var world = EmptyWorld(data);
        var at = Terrain.Spawn + new Vector2(4, 2);
        foreach (var (id, amount) in data.Buildings[ThingKind.GrainMill].Cost) Give(world, id, amount);
        Require(!world.Construction.PlanKnown(ThingKind.GrainMill) && world.Construction.Build(ThingKind.GrainMill, at) == null,
            "The Grain mill should need its Steam technology plan.");
        SteamEngineSteps.LearnSteamTechnology(world);
        Require(world.Construction.Build(ThingKind.GrainMill, at) is { GrainMillEngine.Installed: false },
            "The Steam technology read milestone should unlock building the Grain mill with an empty engine slot.");
        Give(world, "mortar"); Give(world, "wheat");
        Require(world.Craft("flour"), "The player should still be able to grind one wheat with the mortar.");
        SafeTick(world, 9);
        Require(world.Backpack["flour"] == 0, "The manual recipe should still take ten seconds of grinding.");
        SafeTick(world, 2);
        Require(world.Backpack["flour"] == 1, "The manual recipe should make the same Flour.");
    }

    /// <summary>One load survives both supply stops and a save, then finishes for the player who left it.</summary>
    private static void CheckTheGrainMillStopsForCoalAndWaterAndFinishesAfterReload(GameData data) {
        var world = EmptyWorld(data);
        var mill = world.Add(ThingKind.GrainMill, world.Player + 2 * Vector2.Right);
        LoadMill(world, mill, "wheat", 16);
        LoadMill(world, mill, "coal", 1);
        PourMillWater(world, mill, 4);
        SafeTick(world, 2);
        Require(mill.Inventory["wheat"] == 16 && mill.Inventory["coal"] == 1 && mill.Inventory[Water.Liquid] == 4,
            "An unfitted mill should leave the whole load and supplies where they were.");
        FitMillEngine(world, mill);
        SafeTick(world, 3, step: 1f / 60);
        float beforeSwap = mill.Progress;
        world.UnslotTool(mill, SteamEngines.Item);
        var chest = world.Add(ThingKind.Chest, world.Player + Vector2.Down);
        Require(world.Transfer(world.Backpack, chest.Inventory, SteamEngines.Item, 1) == 1, "The withdrawn engine should fit in storage.");
        SafeTick(world, 1);
        Require(mill.Progress == beforeSwap && mill.GrainMillEngine is { Installed: false, CoalLeft: > .62 and < .63, WaterLeft: > .24 and < .26 },
            "Taking out the engine should hold the batch and its partial charges in place.");
        FitMillEngine(world, mill);

        world.Player = mill.Pos + 30 * Vector2.Right;
        SafeTick(world, 10, step: 1f / 60);
        Require(mill.Processing && Math.Abs(mill.Progress - 8) < .002f && mill.Inventory["wheat"] == 0
            && mill.Inventory["flour"] == 0 && mill.Inventory["coal"] == 0 && mill.Inventory[Water.Liquid] == 2 && !GrainMill.Running(mill),
            "The unattended batch should stop at one quarter when its Coal runs out, with water left.");
        float stopped = mill.Progress;
        SafeTick(world, 2);
        Require(mill.Progress == stopped && mill.Inventory[Water.Liquid] == 2, "A stopped mill must not grind wheat or spend water.");

        world.Player = mill.Pos + Vector2.Right;
        LoadMill(world, mill, "coal", 3);
        SafeTick(world, 10, step: 1f / 60);
        Require(Math.Abs(mill.Progress - 16) < .002f && mill.Inventory[Water.Liquid] == 0 && mill.Inventory["coal"] == 2 && !GrainMill.Running(mill),
            "Adding Coal should restart the same batch, which stops halfway when its water runs out.");
        int id = mill.Id;
        string dry = world.Serialize();
        PourMillWater(world, mill, 4);
        SafeTick(world, 2);
        Require(mill.Progress > 16, "Pouring water should restart the mill before reloading the dry save.");
        world.Deserialize(dry);
        mill = world.Find(id)!;
        Require(Math.Abs(mill.Progress - 16) < .002f && mill.Inventory[Water.Liquid] == 0 && mill.GrainMillEngine is { Installed: true },
            "Reloading the dry save should restore its engine, spent water and incomplete batch.");
        PourMillWater(world, mill, 4);
        world.Player = mill.Pos + 30 * Vector2.Right;
        SafeTick(world, 20, step: 1f / 60, until: () => mill.Inventory["flour"] == 16);
        Require(mill.Inventory["flour"] == 16 && mill.Inventory["coal"] == 0 && mill.Inventory[Water.Liquid] == 0 && !mill.Processing,
            "The restarted mill should use all the supplies and finish exactly one load without an operator.");
        world.Player = mill.Pos + Vector2.Right;
        Require(world.Transfer(mill.Inventory, world.Backpack, "flour", 16) == 16, "The player should be able to take the finished Flour.");
    }

    private static void CheckTheGrainMillCanRunAnotherLoadWhenFlourMakesRoom(GameData data) {
        var world = EmptyWorld(data);
        var mill = world.Add(ThingKind.GrainMill, world.Player + 2 * Vector2.Right);
        mill.Inventory.Add("flour", 64);
        FitMillEngine(world, mill);
        LoadMill(world, mill, "wheat", 32);
        LoadMill(world, mill, "coal", 8);
        PourMillWater(world, mill, 8);
        PourMillWater(world, mill, 8);
        SafeTick(world, 2);
        Require(mill.Inventory["wheat"] == 32 && mill.Inventory["coal"] == 8 && !mill.Processing,
            "A full Flour slot should leave the wheat and fuel intact.");
        Require(world.Transfer(mill.Inventory, world.Backpack, "flour", 64) == 64, "The player should clear the full Flour slot.");
        SafeTick(world, 66, until: () => mill.Inventory["flour"] == 32);
        Require(mill.Inventory["flour"] == 32 && mill.Inventory["wheat"] == 0 && world.Reached("flour") && !mill.Processing,
            "Two loaded batches should finish in sequence and credit Flour to the settlement.");
        Require(!world.Construction.Dismantle(mill), "Dismantling should leave a fitted Steam engine safe in its mill.");
        world.UnslotTool(mill, SteamEngines.Item);
        Require(mill.GrainMillEngine is { Installed: false } && world.Backpack[SteamEngines.Item] == 1,
            "Removing the fitted Steam engine should return it to the player.");
    }

    private static void CheckTheGrainMillLeavesTheNextLoadWaitingAfterSuppliesRunOut(GameData data, float step) {
        var world = EmptyWorld(data);
        var mill = world.Add(ThingKind.GrainMill, world.Player + 2 * Vector2.Right);
        FitMillEngine(world, mill);
        LoadMill(world, mill, "wheat", 32);
        LoadMill(world, mill, "coal", 4);
        PourMillWater(world, mill, 8);
        SafeTick(world, 33, step: step);
        Require(mill.Inventory["flour"] == 16 && mill.Inventory["wheat"] == 16 && !mill.Processing
            && mill.GrainMillEngine is { CoalLeft: < .000001, WaterLeft: < .000001 },
            $"Exactly one batch's supplies should leave the next load waiting whole in the hopper at {step} seconds per tick.");
    }

    private static void CheckTheGrainMillTicksWithoutAllocating(GameData data) {
        var world = EmptyWorld(data);
        var mill = world.Add(ThingKind.GrainMill, world.Player + 2 * Vector2.Right);
        FitMillEngine(world, mill);
        LoadMill(world, mill, "wheat", 16);
        LoadMill(world, mill, "coal", 4);
        PourMillWater(world, mill, 8);
        SafeTick(world, .5f);
        AllocationChecks.Check("tick: grinding wheat", () => { world.Tick(1 / 60f); Fed(world); }, runs: 100);
        Require(mill.Processing && mill.Progress > 1, "The measured ticks should grind the load.");
    }

    private static void CheckTheGrainMillFitsItsTriangleCeiling() {
        var mill = new GrainMillProp();
        try {
            mill.Warm();
            Require(ModelSteps.Triangles(mill.Root) <= 2500, "The Grain mill, fitted engine, wheat and Flour must fit the station triangle ceiling.");
        } finally { mill.Root.Free(); }
    }
}
