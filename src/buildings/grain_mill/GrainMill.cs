using System;

namespace ChopChopMeow;

/// <summary>A loaded batch grinds unattended for as long as the fitted engine has both supplies.</summary>
internal sealed class GrainMill(World world) {
    internal const string Recipe = "grain_mill_flour", Wheat = "wheat", Flour = "flour";
    internal const int BatchSize = 16, Slots = 4;
    internal const float BatchSeconds = 32, Footprint = 1.32f;
    internal const float CoalPerSecond = .125f, WaterPerSecond = .25f;
    // A trace of power from double arithmetic cannot start another load or keep a finished batch waiting.
    private const double PowerTolerance = .000001;

    private RecipeDef Batch => world.Data.Recipes[Recipe];

    internal void SetEngine(Thing mill, bool fit) {
        if (mill.Kind != ThingKind.GrainMill || mill.GrainMillEngine is not { } engine) return;
        if (!world.Reaches(mill)) { world.Say("Walk closer first."); return; }
        if (world.Busy() || world.Forwarded(Verb.SetGrainMillEngine, mill.Id, count: fit ? 1 : 0) || engine.Installed == fit) return;
        if (fit && !engine.Install(world.S.Backpack)) world.Say("Bring a Steam engine in your backpack.");
        if (!fit && !engine.Remove(world.S.Backpack)) world.Say("Make room in your backpack for the Steam engine.");
    }

    internal static bool Takes(string item) => item is Wheat or SteamEngineSlot.Coal or Water.Liquid;

    private static bool HasCoal(Thing mill) => mill.GrainMillEngine!.CoalLeft > PowerTolerance * CoalPerSecond || mill.Inventory.Free(SteamEngineSlot.Coal) > 0;
    private static bool HasWater(Thing mill) => mill.GrainMillEngine!.WaterLeft > PowerTolerance * WaterPerSecond || mill.Inventory.Free(Water.Liquid) > 0;

    internal static bool Running(Thing mill) => mill.Processing && mill.GrainMillPoweredSeconds < BatchSeconds
        && mill.GrainMillEngine is { Installed: true } && HasCoal(mill) && HasWater(mill);

    internal string Status(Thing mill) {
        if (mill.GrainMillPoweredSeconds >= Batch.Seconds || !mill.Processing && !Batch.OutputFits(mill.Inventory)) return "Take Flour to clear the output.";
        if (mill.GrainMillEngine is not { Installed: true }) return "Fit a Steam engine.";
        if (!mill.Processing && mill.Inventory.Free(Wheat) < BatchSize) return "Waiting for a load of wheat.";
        bool coal = HasCoal(mill), water = HasWater(mill);
        if (!coal && !water) return "Waiting for Coal and water.";
        if (!coal) return "Waiting for Coal.";
        if (!water) return "Waiting for water.";
        return mill.Processing ? "Grinding wheat" : "Ready to grind";
    }

    internal void Tick(Thing mill, float seconds) {
        var batch = Batch;
        var engine = mill.GrainMillEngine!;
        if (mill.GrainMillPoweredSeconds < batch.Seconds) {
            if (!engine.Installed || !HasCoal(mill) || !HasWater(mill)) return;
            if (!mill.Processing) {
                if (mill.Inventory.Free(Wheat) < BatchSize || !batch.OutputFits(mill.Inventory)) return;
                world.StartStationBatch(mill, batch, wasBurning: false);
            }
            double powered = engine.Run(mill.Inventory, Math.Min(seconds, batch.Seconds - mill.GrainMillPoweredSeconds), CoalPerSecond, WaterPerSecond);
            double elapsed = mill.GrainMillPoweredSeconds + powered;
            mill.GrainMillPoweredSeconds = elapsed >= batch.Seconds - PowerTolerance ? batch.Seconds : elapsed;
            mill.Progress = (float)mill.GrainMillPoweredSeconds;
        }
        if (mill.GrainMillPoweredSeconds < batch.Seconds) return;
        world.FinishStationBatch(mill, batch);
        if (!mill.Processing) mill.GrainMillPoweredSeconds = 0;
    }

    internal static string? DismantleBlock(Thing mill) => mill.Processing ? "Finish the batch before taking down the Grain mill."
        : mill.GrainMillEngine is { Installed: true } ? "Take out the Steam engine first." : null;

    internal static bool Valid(Thing mill) {
        if (mill.Kind != ThingKind.GrainMill) return mill.GrainMillEngine == null && mill.GrainMillPoweredSeconds == 0;
        if (mill.GrainMillEngine?.Valid() != true || mill.Inventory.Slots != Slots || mill.Keep != Recipe
            || mill.Asked != "" || mill.Batches != 0 || mill.PickedRecipe != null) return false;
        foreach (var (item, count) in mill.Inventory.Items)
            if ((!Takes(item) && item != Flour) || count > mill.Inventory.StackOf(item)) return false;
        double elapsed = mill.GrainMillPoweredSeconds;
        if (mill.Progress != (float)elapsed) return false;
        return mill.Processing ? mill.Batch == BatchFor.Mark && mill.Making == Recipe && elapsed is >= 0 and <= BatchSeconds
            : mill.Making == "" && elapsed == 0;
    }
}
