using System;
using ChopChopMeow;
using Godot;
using static AutomatonSteps;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class AutomatonServiceChecks {
    internal static void Run(GameData data) {
        Test(CheckTheMaintainerBringsCoalAndWaterOnlyAtTheRestingPoint, data);
        Test(CheckActiveWorkUsesBothSuppliesAndMakesServiceDue, data);
        Test(CheckPlayerServicePausesAndResumesAfterLoading, data);
        Test(CheckOnlySkilledWorkersCanServiceTheParkedAutomaton, data);
        Test(CheckWorkingAtTheWorkshopServiceAllocatesNothing, data);
    }

    private static void CheckTheMaintainerBringsCoalAndWaterOnlyAtTheRestingPoint(GameData data) {
        var world = EmptyWorld(data);
        RunUntilMorning(world);
        var rest = new Vector2(26, 35);
        var actor = world.Add(ThingKind.Automaton, new Vector2(26, 32));
        world.Player = actor.Pos + Vector2.Left * 2;
        var chest = world.Add(ThingKind.Chest, new Vector2(30, 34));
        chest.Inventory.Add(SteamEngineSlot.Coal, 3);
        StockVessel(world, chest.Inventory, Water.Empty, Water.Liquid, 2);
        var first = AddWorker(world, new Vector2(29, 35));
        var maintainer = AddWorker(world, new Vector2(30, 35));
        world.Automatons.SetRestingPoint(actor, rest);
        world.SetDuty(first, actor, JobKind.MaintainAutomaton, true);
        world.SetDuty(maintainer, actor, JobKind.MaintainAutomaton, true);
        Require(!World.HasDuty(first, actor.Id, JobKind.MaintainAutomaton) && World.HasDuty(maintainer, actor.Id, JobKind.MaintainAutomaton),
            "Assigning a new maintainer should hand over the job.");
        SafeTick(world, 8);
        var stay = actor.Pos;
        Require(actor.Pos.DistanceTo(rest) > 2 && actor.Automaton!.Supplies.Count == 0,
            "An empty Automaton should wait where it stands until the player directs it to the resting point.");
        world.Automatons.OrderMove(actor, rest);
        SafeTick(world, 20, until: () => actor.Automaton!.Supplies.Count == 5);
        Require(actor.Pos != stay && Automatons.AtRest(actor) && actor.Automaton!.Supplies[SteamEngineSlot.Coal] == 3
            && actor.Automaton.Supplies[Water.Liquid] == 2 && chest.Inventory[SteamEngineSlot.Coal] == 0,
            $"The maintainer should refill Coal and water from storage after the Automaton arrives. {maintainer.Status}");
        string stocked = world.Serialize();
        Require(world.Automatons.RunActivity(actor, 60) > 59, "Both supplies should power the next job.");
        world.Deserialize(stocked);
        Require(world.Find(actor.Id) is { Automaton: { RestingPoint: { } point } state } restored && point.Position == rest
            && state.Supplies.Count == 5 && world.Automatons.Condition(restored) == 1
            && World.HasDuty(world.Workers[1], restored.Id, JobKind.MaintainAutomaton),
            "A load should restore the resting point, stock, condition and assigned maintainer.");
    }

    private static void CheckActiveWorkUsesBothSuppliesAndMakesServiceDue(GameData data) {
        var world = EmptyWorld(data);
        var actor = world.Add(ThingKind.Automaton, new Vector2(26, 26));
        var supplies = actor.Automaton!.Supplies;
        supplies.Add(SteamEngineSlot.Coal, 4);
        Require(world.Automatons.RunActivity(actor, 10) == 0 && supplies[SteamEngineSlot.Coal] == 4 && world.Automatons.Condition(actor) == 1,
            "Coal by itself must leave both condition and supply as they were.");
        supplies.Add(Water.Liquid, 1);
        Require(Math.Abs(world.Automatons.RunActivity(actor, 50) - 30) < .01 && supplies[Water.Liquid] == 0
            && supplies[SteamEngineSlot.Coal] == 3 && world.Automatons.RunActivity(actor, 1) == 0,
            "One liter should power thirty seconds and stop the job when water runs out.");
        double condition = world.Automatons.Condition(actor);
        SafeTick(world, 10);
        Require(world.Automatons.Condition(actor) == condition, "Idle time should leave condition as it was.");
        for (int day = 0; day < 3; day++) {
            for (int delivery = 0; delivery < 4; delivery++) {
                supplies.Add(SteamEngineSlot.Coal, supplies.SlotRoom(SteamEngineSlot.Coal));
                supplies.Add(Water.Liquid, supplies.SlotRoom(Water.Liquid));
                world.Automatons.RunActivity(actor, (data.WorkdaySeconds - 1) / 4);
            }
            Require(Math.Abs(world.Automatons.Condition(actor) - (1 - (day + 1) / 3.0)) < .04,
                "Each workday of powered activity should use about a third of the interval.");
        }
        Require(world.Automatons.Condition(actor) == 0, "After about three active workdays the Automaton should show service due.");
    }

    private static void CheckPlayerServicePausesAndResumesAfterLoading(GameData data) {
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        var actor = WornAutomaton(world, new Vector2(26, 35));
        var supplies = actor.Automaton!.Supplies;
        supplies.Add(SteamEngineSlot.Coal, 3);
        supplies.Add(Water.Liquid, 2);
        world.Automatons.RunActivity(actor, 15);
        ParkForService(world, actor, workshop);
        world.Player = Workshops.Stand(workshop, Automatons.Project);
        world.Workshops.OperateService(workshop, actor.Id);
        SafeTick(world, 1);
        float progress = actor.Automaton!.Service!.Progress;
        Require(progress is > .2f and < .3f && workshop.WorkshopOperator == world.Me.Id,
            "One second of player service should fill a quarter of the four-second bar.");
        world.Player = new Vector2(26, 31);
        SafeTick(world, 5);
        Require(actor.Automaton.Service!.Progress == progress && workshop.WorkshopOperator == 0,
            "Leaving the work spot should pause service and clear the active operator.");
        string interrupted = world.Serialize();
        world.Player = Workshops.Stand(workshop, Automatons.Project);
        world.Workshops.OperateService(workshop, actor.Id);
        SafeTick(world, 4);
        Require(actor.Automaton.Service == null && world.Automatons.Condition(actor) == 1,
            "Finishing service should restore full condition.");
        world.Deserialize(interrupted);
        actor = world.Find(actor.Id)!;
        workshop = world.Find(workshop.Id)!;
        SafeTick(world, 5);
        Require(actor.Automaton!.Service?.Progress == progress && workshop.WorkshopOperator == 0 && actor.Pos == workshop.Pos,
            "Loading should restore the parked Automaton and interrupted service without reviving the old operator.");
        world.Player = Workshops.Stand(workshop, Automatons.Project);
        world.Workshops.OperateService(workshop, actor.Id);
        SafeTick(world, 3.1f);
        Require(actor.Automaton.Service == null && world.Automatons.Condition(actor) == 1
            && actor.Automaton.Engine.CoalLeft is > .49 and < .51 && actor.Automaton.Engine.WaterLeft is > .49 and < .51
            && actor.Automaton.Supplies[SteamEngineSlot.Coal] == 2 && actor.Automaton.Supplies[Water.Liquid] == 1,
            "Resuming should restore condition while keeping the same engine, charges and stock.");
    }

    private static void CheckOnlySkilledWorkersCanServiceTheParkedAutomaton(GameData data) {
        var world = EmptyWorld(data);
        LearnAutomatonPlans(world);
        RunUntilMorning(world);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        var actor = WornAutomaton(world, new Vector2(26, 35));
        ParkForService(world, actor, workshop);
        world.Workshops.StartOrder(workshop, Automatons.Project);
        Require(workshop.WorkshopWork == null, "A service order should keep another assembly out of its bay.");
        Require(world.Automatons.Travel(actor, workshop.ToWorld(WorkshopSite.Checkout), 1) == AutomatonTravel.Blocked
            && world.Automatons.RunActivity(actor, 1) == 0, "A job cannot move or power the Automaton while it is parked for service.");
        var normal = AddWorker(world, new Vector2(26, 31), WorkerTier.Faster);
        world.SetDuty(normal, workshop, JobKind.ServiceAutomaton, true);
        Require(!World.HasDuty(normal, workshop.Id, JobKind.ServiceAutomaton), "A Faster worker should be refused service work.");
        var skilled = AddWorker(world, new Vector2(26, 33), WorkerTier.Skilled);
        world.SetDuty(skilled, workshop, JobKind.ServiceAutomaton, true);
        SafeTick(world, 18, until: () => workshop.WorkshopOperator == -skilled.Id);
        Require(workshop.WorkshopOperator == -skilled.Id, $"The Skilled worker should reach the bay and start service. {skilled.Status}");
        SafeTick(world, 6, until: () => actor.Automaton?.Service == null);
        Require(actor.Automaton?.Service == null && world.Automatons.Condition(actor) == 1 && world.Workshops.BayOccupied(workshop),
            "The Skilled worker should finish service with the restored Automaton still in the bay.");
        var apron = workshop.ToWorld(WorkshopSite.Checkout);
        world.Automatons.OrderMove(actor, apron);
        SafeTick(world, 8, until: () => actor.Automaton?.Move == null);
        Require(actor.Pos.DistanceTo(apron) < .01f && !world.Workshops.BayOccupied(workshop),
            "Moving the serviced Automaton out should free the bay for another assembly.");
    }

    private static void CheckWorkingAtTheWorkshopServiceAllocatesNothing(GameData data) {
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        var actor = WornAutomaton(world, new Vector2(26, 35));
        ParkForService(world, actor, workshop);
        world.Player = Workshops.Stand(workshop, Automatons.Project);
        world.Workshops.OperateService(workshop, actor.Id);
        // The measured two seconds fall inside the four-second service and exclude completion feedback.
        AllocationChecks.Check("tick: servicing an Automaton", () => { world.Tick(1 / 60f); Fed(world); }, warmup: 15, runs: 120);
        Require(actor.Automaton?.Service?.Progress is > .5f and < 1 && workshop.WorkshopOperator == world.Me.Id,
            "The measured ticks should advance the same player’s service.");
    }
}
