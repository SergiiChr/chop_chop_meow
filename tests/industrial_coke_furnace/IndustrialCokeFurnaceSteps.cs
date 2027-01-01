using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class IndustrialCokeFurnaceSteps {
    internal static Thing PlaceBuilding(World world, ThingKind kind, Vector2 at, float rotation = 0) {
        world.Player = at + Vector2.Down * 2.6f;
        Give(world, world.Data.Buildings[kind].Cost);
        var place = world.Construction.Build(kind, at, rotation);
        Require(place != null, $"The fixture should let the player build a {world.Data.Name(kind)} at {at}.");
        return place!;
    }

    internal static Thing Furnace(World world, CastingOutcome outcome, bool burn = false, bool cleanNext = false, Vector2? site = null) {
        var furnace = world.Add(ThingKind.IndustrialCokeFurnace, site ?? CokeOvenSteps.OvenSite);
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
        world.Player = world.CokeFurnace.WorkSpot(furnace, action);
        world.CokeFurnace.Operate(furnace, action);
        var expected = action == CastingAction.Pour ? CastingPhase.Pouring
            : action == CastingAction.Tip ? CastingPhase.Tipping : action == CastingAction.Remelt ? CastingPhase.Remelting : CastingPhase.Refilling;
        Require(furnace.Casting?.Phase == expected, $"The player should start {action} at the work spot.");
    }

    internal static Worker AssignOperator(World world, Thing furnace, WorkerTier tier) {
        var worker = AddWorker(world, IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill), tier);
        world.SetDuty(worker, furnace, JobKind.OperateCokeFurnace, true);
        Require(World.HasDuty(worker, furnace.Id, JobKind.OperateCokeFurnace), "An operator of this tier should accept the furnace job.");
        return worker;
    }

    internal static void ReachPour(World world, Thing furnace) {
        // These simulation checks put the player at each stand. The game window exercises the walks.
        SafeTick(world, 30, until: () => {
            if (furnace.Casting is { Phase: CastingPhase.Remelting, Worker: false } && CastingReturn.Walking(furnace.Progress))
                world.Player = world.CokeFurnace.WorkSpot(furnace, CastingAction.Remelt);
            return furnace.Casting is { Phase: CastingPhase.Molten };
        });
        Require(furnace.Casting is { Phase: CastingPhase.Molten }, "The charge should become ready to pour.");
    }

    internal static void FinishPour(World world, Thing furnace, float hold = 2.45f) {
        if (furnace.Casting is { Phase: CastingPhase.Pouring, StopAt: 0 }) {
            SafeTick(world, hold, 1f / 60);
            world.CokeFurnace.Operate(furnace, CastingAction.Stop);
        }
        SafeTick(world, 7, until: () => furnace.Casting is not { Phase: CastingPhase.Pouring or CastingPhase.Tipping });
        Require(furnace.Casting is not { Phase: CastingPhase.Pouring or CastingPhase.Tipping }, "The pour should finish.");
    }
}
