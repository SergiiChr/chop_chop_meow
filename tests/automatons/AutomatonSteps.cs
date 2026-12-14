using ChopChopMeow;
using Godot;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static SetupSteps;
using static WorldSteps;

internal static class AutomatonSteps {
    // The service checks start after checkout and supply a worn engine when they only exercise Workshop work.
    internal static Thing WornAutomaton(World world, Vector2 at) {
        var actor = world.Add(ThingKind.Automaton, at);
        actor.Automaton!.ActiveSeconds = world.Data.WorkdaySeconds * 2;
        return actor;
    }

    internal static void ParkForService(World world, Thing actor, Thing workshop) {
        world.AutomatonService.Order(actor, workshop);
        SafeTick(world, 12, until: () => actor.Automaton?.Service?.Parking == AutomatonParking.Parked);
        Require(actor.Automaton?.Service?.Parking == AutomatonParking.Parked && actor.Pos == workshop.Pos,
            "The same Automaton should reach the center of the Workshop bay for service.");
    }

    internal static void LearnAutomatonPlans(World world) {
        // The live trigger belongs to progression. Exercise the real reveal, Town order and settlement reading after that decision point.
        world.Schematics.RevealForbiddenSteamDiscoveries();
        var market = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = market.Pos;
        Give(world, Inventory.Coins, world.LotPrice(Schematics.ForbiddenSteamDiscoveries));
        ProgressionSteps.BuyOne(world, market, Schematics.ForbiddenSteamDiscoveries);
        Require(!world.Automatons.Known, "Delivery should leave the Automaton plans locked until someone reads the book.");
        world.Schematics.Read(Schematics.ForbiddenSteamDiscoveries);
        Require(world.Automatons.Known, "Reading the delivered book should teach the whole settlement.");
    }

    internal static void CastFramePart(World world, Thing furnace) {
        world.Player = IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill);
        world.CokeFurnace.SelectMold(furnace, Automatons.FrameCasting);
        Require(IndustrialCokeFurnace.PatternId(furnace) == Automatons.FrameCasting, "The furnace should take the Automaton frame mold.");
        StockFurnace(world, furnace, bars: 3);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        int held = world.Backpack[Automatons.FrameCasting];
        world.Collect(furnace);
        Require(world.Backpack[Automatons.FrameCasting] == held + 1, "A sound furnace pour should yield a solid Automaton frame casting.");
    }

    internal static void PressFittings(World world, Thing press) {
        world.Player = SteamPresses.Stand(press);
        Give(world, "steel_sheet", 2);
        world.QueueBatch(press, Automatons.Fittings, 2);
        SafeTick(world, 7, until: () => press.Inventory[Automatons.Fittings] == 2);
        world.Collect(press);
        Require(world.Backpack[Automatons.Fittings] == 2, "The powered press should shape two Automaton fittings from Steel sheets.");
    }

    internal static void FinishWorkshopStage(World world, Thing workshop, int step) {
        world.Player = Workshops.Stand(workshop, Automatons.Project);
        world.Workshops.Operate(workshop, Automatons.Project, step);
        SafeTick(world, 17, until: () => workshop.WorkshopWork?.Step != step);
        Require(workshop.WorkshopWork?.Step != step, $"The player should finish Automaton assembly step {step + 1}.");
    }

    internal static void StockBuiltAutomatonParts(World world, Thing workshop) {
        world.Player = Workshops.Stand(workshop, Automatons.Project);
        Require(world.Transfer(world.Backpack, workshop.Inventory, Automatons.FrameCasting, 2) == 2
            && world.Transfer(world.Backpack, workshop.Inventory, Automatons.Fittings, 2) == 2
            && world.Transfer(world.Backpack, workshop.Inventory, SteamEngines.Item, 1) == 1,
            "The receiving shelf should accept the actual frame castings, pressed fittings and Steam engine.");
    }
}
