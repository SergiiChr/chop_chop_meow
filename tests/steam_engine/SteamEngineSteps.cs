using ChopChopMeow;
using Godot;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static PlayerSteps;
using static SetupSteps;
using static WorldSteps;

internal static class SteamEngineSteps {
    internal static void LearnSteamTechnology(World world) {
        // The Steam technology milestone is owned by progression. Start the Workshop checks with its book delivered.
        world.Schematics.RevealSteamTechnology();
        Give(world, Schematics.SteamTechnologyBook);
        TemporarilyDiscover(world, Schematics.SteamTechnologyBook);
        world.Schematics.Read(Schematics.SteamTechnologyBook);
        Require(world.Workshops.Known(SteamEngines.Item), "Reading the delivered Steam technology book should unlock engine assembly.");
    }

    internal static void MakeSteelFromGatheredOre(World world) {
        Give(world, "steel_pick");
        GatherUntil(world, world.Add(ThingKind.Iron, new Vector2(11, 12), 16), "iron_ore", 16);
        GatherUntil(world, world.Add(ThingKind.Coal, new Vector2(13, 12), 24), "coal", 24);

        var furnace = world.Add(ThingKind.Furnace, new Vector2(15, 14));
        world.Player = furnace.Pos + Vector2.Down;
        world.SetRecipe(furnace, "iron_bar");
        world.LoadBatch(furnace, 8);
        CompleteBatches(world, furnace, "iron_bar", 8);
        world.Collect(furnace);

        var reinforced = world.Add(ThingKind.Reinforced, new Vector2(19, 14));
        world.Player = reinforced.ToWorld(World.BellowsStand);
        world.SetRecipe(reinforced, "steel_bar");
        world.LoadBatch(reinforced, 4);
        CompleteBatches(world, reinforced, "steel_bar", 8, pump: true);
        world.Collect(reinforced);
        Require(world.Backpack["steel_bar"] == 8 && world.Backpack["coal"] == 4,
            "The manual steel line should leave eight Steel bars and four Coal from the gathered ore and Coal.");
    }

    internal static void MakePartsAtAnvil(World world) {
        var anvil = world.Add(ThingKind.Anvil, new Vector2(17, 16));
        world.Player = anvil.Pos + Vector2.Down;
        Give(world, "steel_hammer");
        Require(world.SlotTool(anvil, "steel_hammer"), "The manual Anvil should accept its steel hammer.");
        world.QueueBatch(anvil, "steel_parts", 2);
        CompleteBatches(world, anvil, "steel_parts", 2);
        world.Collect(anvil);
        world.QueueBatch(anvil, "steel_sheet");
        CompleteBatches(world, anvil, "steel_sheet", 2);
        world.Collect(anvil);
        Require(world.Backpack["steel_parts"] == 2 && world.Backpack["steel_sheet"] == 2,
            "The manual Anvil should supply both Workshop materials.");
    }

    internal static void MakeCokeFromGatheredCoal(World world) {
        var oven = CokeOvenSteps.Oven(world);
        world.Player = BeehiveCokeOven.Stand(oven);
        Require(world.LoadInput(oven, "coal", 4) == 4, "The oven should accept the remaining gathered Coal.");
        world.CokeOven.Load(oven);
        CokeOvenSteps.WaitForCoke(world, oven);
        world.Collect(oven);
        Require(world.Backpack["coke"] == 3, "The player should collect the Coke made by the oven.");
    }

    internal static void CastEnginePart(World world, Thing furnace, string part) {
        world.Player = IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill);
        world.CokeFurnace.SelectMold(furnace, part);
        Require(IndustrialCokeFurnace.PatternId(furnace) == part, "The furnace should switch to the selected mold.");
        Require(world.LoadInput(furnace, "steel_bar", 2) == 2 && world.LoadInput(furnace, "coke", 1) == 1,
            "The mold should accept two of the Steel bars and one Coke made by the player.");
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        world.Collect(furnace);
        Require(world.Backpack[part] == 1, $"The sound pour should yield one {part} for the Workshop.");
    }

    internal static void StartAssembly(World world, Thing workshop) {
        world.Player = Workshops.Stand(workshop, SteamEngines.Item);
        world.Workshops.StartOrder(workshop, SteamEngines.Item);
        Require(workshop.WorkshopWork is { Project: SteamEngines.Item, Step: 0, Progress: 0 },
            "The Workshop should start an engine at the base step.");
    }

    internal static void DeliverEngineParts(World world, Thing workshop) {
        foreach (var (item, count) in (System.ReadOnlySpan<(string, int)>)[("steel_sheet", 2), (SteamEngines.Cylinder, 1), (SteamEngines.Flywheel, 1), ("steel_parts", 2)])
            Require(world.Transfer(world.Backpack, workshop.Inventory, item, count) == count, $"The receiving shelf should take {count} {item}.");
    }

    internal static void FinishStep(World world, Thing workshop, int step) {
        world.Player = Workshops.Stand(workshop, SteamEngines.Item);
        world.Workshops.Operate(workshop, SteamEngines.Item, step);
        SafeTick(world, 7, until: () => workshop.WorkshopWork?.Step != step);
        Require(workshop.WorkshopWork?.Step != step, $"The player should finish Steam engine step {step}.");
    }
}
