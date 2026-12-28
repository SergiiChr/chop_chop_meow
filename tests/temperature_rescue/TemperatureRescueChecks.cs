using ChopChopMeow;
using Godot;
using static BoatFishingSteps;
using static Checks;
using static PlayerTemperatureSteps;
using static SetupSteps;
using static WorldSteps;

public static class TemperatureRescueChecks {
    public static void Run(GameData data) {
        Test(CheckMedicalDutyCarriesTheSoloPlayerIntoMovingShade, data);
        Test(CheckMedicalDutyBringsAColdPlayerInside, data);
        Test(CheckMedicalDutyFindsWarmthBeyondTheGroundSearch, data);
        Test(CheckAnotherPlayerCanSetDownAndCarryTheSamePlayerToWarmth, data);
        Test(CheckTheCarrierLeavingSetsThePlayerDown, data);
        Test(CheckAWorkerFinishesTheirFishingTripBeforeARescue, data);
    }

    private static void CheckMedicalDutyCarriesTheSoloPlayerIntoMovingShade(GameData data) {
        var sunny = CabinShadow + Vector2.Right * 4;
        var world = BeforePeakSun(data, sunny);
        world.Add(ThingKind.Hut, CabinSite);
        SafeTick(world, data.HourSeconds * 3 - .5f, step: .25f);
        var worker = AddWorker(world, sunny + Vector2.Right * 3);
        world.Rescue.SetMedicalDuty(worker, true);
        SafeTick(world, .75f, step: .25f);
        Require(world.Temperature.Collapse == TemperatureCollapseCause.Heat, "the solo player should collapse in direct sun");
        SafeTick(world, 12, step: .1f, until: () => world.Me.RescueCarrier == -worker.Id);
        Require(world.Me.RescueCarrier == -worker.Id, $"a worker on Medical duty should pick up the solo player, got {worker.Status} at {worker.Pos}, patient at {world.Player} and {world.Temperature}");
        SafeTick(world, 12, step: .1f, until: () => world.Me.RescueCarrier == 0);
        world.Tick(.1f);
        Require(world.Player != sunny && world.Temperature is { SunExposure: SunExposure.Shade, Recovering: true },
            $"the worker should set the player down in the cabin's moving shadow, got {world.Player} and {world.Temperature}");
        SafeTick(world, data.HourSeconds * 3, step: .25f, until: () => !world.Downed);
        Require(!world.Downed && worker.MedicalDuty, "the same player should wake and the worker should keep Medical duty");
        string rescued = world.Serialize();
        world.Rescue.SetMedicalDuty(worker, false);
        world.Deserialize(rescued);
        Require(world.Workers[0].MedicalDuty, "reloading should restore the worker's Medical duty");
    }

    private static void CheckMedicalDutyBringsAColdPlayerInside(GameData data) {
        var world = WithDangerousCold(data);
        var cabin = world.Add(ThingKind.Hut, CabinSite);
        SafeTick(world, data.HourSeconds * .24f, step: .25f);
        var worker = AddWorker(world, world.Player + Vector2.Right * 2);
        world.Rescue.SetMedicalDuty(worker, true);
        SafeTick(world, 12, step: .1f, until: () => world.Sheltered == cabin.Id);
        world.Tick(.1f);
        Require(world.Me.RescueCarrier == 0 && world.Sheltered == cabin.Id &&
            world.Temperature is { Collapse: TemperatureCollapseCause.Cold, Recovering: true },
            $"the worker should bring the unconscious player inside to warm up, got {worker.Status} and {world.Temperature}");
    }

    private static void CheckMedicalDutyFindsWarmthBeyondTheGroundSearch(GameData data) {
        var world = WithDangerousCold(data);
        var from = world.Player;
        UseDryWeather(world);
        var fire = world.Add(ThingKind.Campfire, from + Vector2.Right * 23);
        fire.Burn = data.CampfireSeconds;
        SafeTick(world, data.HourSeconds * .24f, step: .25f);
        var worker = AddWorker(world, from);
        world.Rescue.SetMedicalDuty(worker, true);
        SafeTick(world, 2, step: .1f, until: () => world.Me.RescueCarrier == -worker.Id);
        Require(world.Me.RescueCarrier == -worker.Id, "a worker should lift the unconscious player for a reachable fire beyond the local ground search");
        SafeTick(world, 15, step: .1f, until: () => world.Me.RescueCarrier == 0);
        world.Tick(.1f);
        Require(world.Temperature is { Collapse: TemperatureCollapseCause.Cold, Recovering: true } &&
            world.Me.RescueCarrier == 0 && world.FireLighting(world.Player) == fire,
            "the worker should set the same unconscious player down within the actual fire warmth");
    }

    private static void CheckAnotherPlayerCanSetDownAndCarryTheSamePlayerToWarmth(GameData data) {
        var world = WithDangerousCold(data);
        var patient = world.Me;
        SafeTick(world, data.HourSeconds * .3f, step: .25f);
        var carrier = world.Arrive("temperature-rescuer", 7);
        var cabin = world.Add(ThingKind.Hut, CabinSite);
        var door = Doorways.DoorPoint(cabin);
        var at = door + Vector2.Down * .8f;
        world.TemperatureCollapse.TryMove(patient.Id, at);
        Warp(carrier, at + Vector2.Down * .3f);
        world.As(carrier, () => Require(world.Rescue.Lift(patient.Id), "the neighbor should lift the living unconscious player"));
        world.As(carrier, () => world.Rescue.SetDown());
        Require(patient.RescueCarrier == 0 && patient.TemperatureReading.Collapse == TemperatureCollapseCause.Cold,
            "setting down in the cold should leave the same player unconscious");
        world.As(carrier, () => Require(world.Rescue.Lift(patient.Id), "the neighbor should be able to pick the player up again"));
        string inArms = world.Serialize();
        world.As(carrier, () => {
            for (int step = 0; step < 5; step++) { world.Rescue.Steer(Vector2.Up); world.Tick(.1f); }
            world.Rescue.SetDown(cabin.Id);
        });
        world.Tick(.1f);
        Require(patient.Sheltered == cabin.Id && patient.TemperatureReading.Recovering, "bringing the player through the door should warm them");
        world.Deserialize(inArms);
        Require(world.Me.RescueCarrier == 0 && world.Me.Pos.DistanceTo(at) <= .5f && world.Temperature.Collapse == TemperatureCollapseCause.Cold,
            "a save in transit should restore the same player unconscious on the ground where the carry stopped");
    }

    private static void CheckTheCarrierLeavingSetsThePlayerDown(GameData data) {
        var world = WithDangerousCold(data);
        var patient = world.Me;
        SafeTick(world, data.HourSeconds * .3f, step: .25f);
        var carrier = world.Arrive("departing-carrier", 7);
        Warp(carrier, patient.Pos + Vector2.Right * .5f);
        world.As(carrier, () => Require(world.Rescue.Lift(patient.Id), "the neighbor should lift the unconscious player"));
        world.As(carrier, () => { world.Rescue.Steer(Vector2.Right); world.Tick(.1f); });
        var carriedTo = patient.Pos;
        world.Depart(carrier.Id);
        world.Tick(.1f);
        Require(patient.RescueCarrier == 0 && patient.Pos == carriedTo &&
            patient.TemperatureReading is { Collapse: TemperatureCollapseCause.Cold, Recovering: false },
            "a disconnected carrier should set the same unconscious player down where the carry ended");
    }

    private static void CheckAWorkerFinishesTheirFishingTripBeforeARescue(GameData data) {
        var (world, _, boat, _, _, worker) = FishingYard(data);
        world.Rescue.SetMedicalDuty(worker, true);
        world.SetDuty(worker, boat, JobKind.NetFishing, true);
        SafeTick(world, 30, .05f, until: () => worker.FishingTrip?.Phase == BoatFishingPhase.Outbound && boat.Boat!.Speed != 0);
        world.Me.TemperatureCollapse = TemperatureCollapseCause.Cold;
        var at = boat.Pos;
        SafeTick(world, 1, .05f);
        Require(world.Downed && !world.Rescue.IsRescuing(worker) && worker.FishingTrip != null && boat.Pos != at,
            $"a worker at sea should keep rowing while the player is unconscious ashore, got {worker.Status}");
    }
}
