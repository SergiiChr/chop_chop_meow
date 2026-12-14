using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class IndustrialCokeFurnaceSteps {
    internal static Thing Furnace(World world, CastingOutcome outcome, bool burn = false, bool cleanNext = false, Vector2? at = null) {
        var furnace = world.Add(ThingKind.IndustrialCokeFurnace, at ?? CokeOvenSteps.OvenSite);
        // Choose the saved draw so each outcome can be exercised without waiting for random batches.
        furnace.BatchNumber = Enumerable.Range(0, 4000).First(n => IndustrialCokeFurnace.PourOutcome(furnace.Id, n) == outcome
            && IndustrialCokeFurnace.RefillBurn(furnace.Id, n) == burn
            && (!cleanNext || IndustrialCokeFurnace.PourOutcome(furnace.Id, n + 1) == CastingOutcome.Sound
                && !IndustrialCokeFurnace.RefillBurn(furnace.Id, n + 1)));
        return furnace;
    }

    internal static void StockFurnace(World world, Thing furnace, int bars = 6, int coke = 1) {
        world.Player = IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill);
        Give(world, "steel_bar", bars);
        Give(world, "coke", coke);
        Require(world.LoadInput(furnace, "steel_bar", bars) == bars && world.LoadInput(furnace, "coke", coke) == coke,
            "The slots should take Steel bars and Coke.");
    }

    internal static void Start(World world, Thing furnace, CastingAction action) {
        world.Player = IndustrialCokeFurnace.Stand(furnace, action);
        world.CokeFurnace.Operate(furnace, action);
        var expected = action == CastingAction.Pour ? CastingPhase.Pouring
            : action == CastingAction.Remelt ? CastingPhase.Remelting : CastingPhase.Refilling;
        Require(furnace.Casting?.Phase == expected, $"The player should start {action} at the work spot.");
    }

    internal static Worker AssignOperator(World world, Thing furnace, WorkerTier tier) {
        var worker = AddWorker(world, IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill), tier);
        world.SetDuty(worker, furnace, JobKind.OperateCokeFurnace, true);
        Require(World.HasDuty(worker, furnace.Id, JobKind.OperateCokeFurnace), "An operator of this tier should accept the furnace job.");
        return worker;
    }

    internal static void ReachPour(World world, Thing furnace) {
        SafeTick(world, 30, until: () => furnace.Casting is { Phase: CastingPhase.Molten });
        Require(furnace.Casting is { Phase: CastingPhase.Molten }, "The charge should become ready to pour.");
    }

    internal static void FinishPour(World world, Thing furnace) {
        SafeTick(world, 6, until: () => furnace.Casting is not { Phase: CastingPhase.Pouring });
        Require(furnace.Casting is not { Phase: CastingPhase.Pouring }, "The pour should finish.");
    }
}
