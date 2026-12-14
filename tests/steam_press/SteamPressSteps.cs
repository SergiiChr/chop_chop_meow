using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class SteamPressSteps {
    internal static Thing BuildSteamPress(World world, Vector2? site = null) {
        var at = site ?? new Vector2(26, 26);
        world.Player = at + Vector2.Down * 3;
        Give(world, world.Data.Buildings[ThingKind.SteamPress].Cost);
        var press = world.Construction.Build(ThingKind.SteamPress, at);
        Require(press != null, "The Steam press plan should go up on clear ground after building the first engine.");
        world.Player = SteamPresses.Stand(press!);
        return press!;
    }

    internal static void FitSteamEngine(World world, Thing press) {
        int count = world.Backpack[SteamEngines.Item];
        world.SteamPresses.SetEngine(press, install: true);
        Require(press.SteamPress!.Engine.Installed && world.Backpack[SteamEngines.Item] == count - 1,
            "Fitting the engine should spend exactly one engine from the backpack.");
    }

    internal static void SupplySteamPress(World world, Thing press, int coal, int water) {
        var supplies = press.SteamPress!.Supplies;
        if (coal > 0) {
            Give(world, SteamEngineSlot.Coal, coal);
            Require(world.Transfer(world.Backpack, supplies, SteamEngineSlot.Coal, coal) == coal, "The Coal should move to its supply slot.");
        }
        if (water > 0) {
            string bottle = GiveWater(world, water);
            Require(world.Transfer(world.Backpack, supplies, bottle, 1) == 1 && supplies[Water.Liquid] >= water,
                "A bottle should pour fresh water into its supply slot.");
        }
    }

    internal static float TimeAnOccupiedBatch(World world, Thing station, string recipe, string input, int amount) {
        Give(world, input);
        world.QueueBatch(station, recipe);
        float started = world.Time;
        SafeTick(world, 8, .005f, until: () => station.Inventory[recipe] == amount);
        Require(station.Inventory[recipe] == amount, $"One batch at the {station.Kind} should produce {amount} {recipe}.");
        world.Collect(station);
        return world.Time - started;
    }
}
