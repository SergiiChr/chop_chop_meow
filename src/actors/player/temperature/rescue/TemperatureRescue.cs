using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>One worker on Medical duty or one player can move a living temperature-collapsed player.</summary>
public sealed class TemperatureRescue(World world) {
    internal const string MedicalDuty = "Medical duty";
    private const float LiftReach = 1.25f, Pace = 1.6f, IntentTimeout = .25f;
    private const int SearchRings = 16, RingDirections = 16;
    private readonly List<WorkerRescue> workers = new(4);
    private readonly List<(float Distance, Thing Source)> warmth = [];
    private readonly WalkSearch routes = new(world);

    private sealed class WorkerRescue(Worker carrier, PlayerState patient) {
        internal readonly Worker Carrier = carrier;
        internal readonly PlayerState Patient = patient;
        internal readonly List<Vector2> Route = [];
        internal Vector2 Destination;
        internal int CabinId, Waypoint;
    }

    internal static bool CanBeLifted(PlayerState p) =>
        p is { TemperatureCollapsed: true, Health: > 0, RespawnIn: 0, Mauled: false, Shove: null, Sheltered: 0, Door: Doorway.None, BoatId: 0, CaveFloor: null };

    internal PlayerState? PatientOf(PlayerState carrier) {
        foreach (var p in world.Players) if (p.RescueCarrier == carrier.Id && carrier.Id > 0) return p;
        return null;
    }

    internal bool IsRescuing(Worker worker) {
        foreach (var rescue in workers) if (rescue.Carrier == worker) return true;
        return false;
    }

    /// <summary>Sets the worker's standing assignment to respond to temperature collapse in the settlement.</summary>
    public void SetMedicalDuty(Worker worker, bool enabled) {
        if (world.Busy() || world.Forwarded(Verb.MedicalDuty, other: worker.Id, count: enabled ? 1 : 0)) return;
        if (!world.Workers.Contains(worker)) return;
        worker.MedicalDuty = enabled;
        if (!enabled) Release(worker);
    }

    /// <summary>Lifts a neighbor within reach, leaving their health, needs and belongings on the same player.</summary>
    public bool Lift(int patientId) {
        var carrier = world.S.Actor;
        var patient = world.PlayerById(patientId);
        if (patient == null || patient == carrier || !CanBeLifted(patient) || patient.RescueCarrier != 0 || world.Busy()) return false;
        if (world.Forwarded(Verb.LiftPatient, patientId)) return false;
        if (!PlayerAvailable(carrier) || !CanReach(carrier.Pos, patient.Pos)) {
            world.Say("Move within reach with both hands free to carry them.");
            return false;
        }
        for (int i = workers.Count - 1; i >= 0; i--) if (workers[i].Patient == patient) Finish(i);
        if (!world.TemperatureCollapse.TryMove(patientId, carrier.Pos)) return false;
        world.ResetGather();
        world.Release();
        GroundHoles.Clear(carrier);
        BucketPouring.Clear(carrier);
        carrier.Swing = null;
        carrier.TorchKindling = carrier.FuseKindling = 0;
        carrier.Sprinting = false;
        carrier.Step = MoveStep.None;
        carrier.Warp++;
        patient.RescueCarrier = carrier.Id;
        return true;
    }

    /// <summary>Sets the player down here, or inside the cabin whose door the carrier has reached.</summary>
    public void SetDown(int cabinId = 0) {
        var carrier = world.S.Actor;
        if (PatientOf(carrier) is not PlayerState patient || world.Forwarded(Verb.SetDownPatient, cabinId)) return;
        if (cabinId != 0) {
            if (world.Find(cabinId) is not { Kind: ThingKind.Hut } cabin || !AtCabin(carrier.Pos, cabin) ||
                !world.TemperatureCollapse.TryMove(patient.Id, carrier.Pos, cabinId)) {
                world.Say("Bring them to the door of an unlocked cabin with room.");
                return;
            }
        }
        End(patient);
    }

    /// <summary>Passes the carrying player's movement input to the simulation.</summary>
    public void Steer(Vector2 direction) {
        var carrier = world.S.Actor;
        carrier.CarryDirection = direction;
        if (!world.Remote) Steer(carrier, direction);
    }

    internal static void Steer(PlayerState carrier, Vector2 direction) {
        if (!direction.IsFinite()) return;
        carrier.RescueDirection = direction.LimitLength();
        carrier.RescueIntentFor = IntentTimeout;
    }

    internal void Release(PlayerState player) {
        if (player.RescueCarrier != 0) End(player);
        if (PatientOf(player) is PlayerState patient) End(patient);
        for (int i = workers.Count - 1; i >= 0; i--) if (workers[i].Patient == player) Finish(i);
    }

    internal void Release(Worker worker) {
        for (int i = workers.Count - 1; i >= 0; i--) if (workers[i].Carrier == worker) Finish(i);
    }

    internal void Reset() => workers.Clear();

    internal void Tick(float dt) {
        foreach (var patient in world.Players) {
            if (patient.RescueCarrier <= 0) continue;
            var carrier = world.PlayerById(patient.RescueCarrier);
            if (!CanBeLifted(patient) || carrier == null || !PlayerAvailable(carrier)) { End(patient); continue; }
            if ((carrier.RescueIntentFor -= dt) <= 0 || carrier.RescueDirection == Vector2.Zero) continue;
            var next = carrier.Pos + carrier.RescueDirection * (Pace * dt);
            if (CarryStep(carrier.Pos, next) && world.TemperatureCollapse.TryMove(patient.Id, next, carried: true)) carrier.Pos = next;
        }
        for (int i = workers.Count - 1; i >= 0; i--) {
            var rescue = workers[i];
            if (!WorkerAvailable(rescue.Carrier) || !CanBeLifted(rescue.Patient) || !Work(rescue, dt)) Finish(i);
        }
        foreach (var patient in world.Players) {
            if (!CanBeLifted(patient) || patient.RescueCarrier != 0 || patient.TemperatureReading.Recovering ||
                patient.RescueRetry > world.Time || Assigned(patient)) continue;
            if (NearestWorker(patient.Pos) is not Worker carrier) continue;
            carrier.Route.Clear();
            carrier.RouteRetry = 0;
            workers.Add(new WorkerRescue(carrier, patient));
        }
    }

    private static bool PlayerAvailable(PlayerState carrier) => carrier is {
        Health: > 0, RespawnIn: 0, Mauled: false, Shove: null, TemperatureCollapsed: false, HeavyCarryId: 0, Sheltered: 0,
        Door: Doorway.None, BoatId: 0, CaveFloor: null, PierShed: 0, SleepingAt: 0
    } && carrier.SurfaceCrossing.Crossing == null && Barrel.In(carrier.Backpack) == null;

    private bool WorkerAvailable(Worker w) => w.Shove == null && !world.TreeFalls.Escape.Threatens(w) && w.MedicalDuty && w.Health > 0 && world.OnDuty(w) && w.Passage == Passage.None &&
        w.Errand == PriceErrand.None && w.WageDebt <= 0 && w.FishingTrip == null && w.HeavyCarryId == 0 && w.Bag.Count == 0 &&
        w.WaterAction == WorkerWaterAction.None && w.WorkState != WorkerWorkState.Boatbuilding && world.Mines.PassageAt(w.Pos) == null;

    private Worker? NearestWorker(Vector2 at) {
        float distance = float.PositiveInfinity;
        Worker? nearest = null;
        foreach (var worker in world.Workers) {
            if (!WorkerAvailable(worker) || worker.SurfaceCrossing.Crossing != null || IsRescuing(worker) || worker.RescueRetry > world.Time) continue;
            float apart = worker.Pos.DistanceSquaredTo(at);
            if (apart >= distance) continue;
            (nearest, distance) = (worker, apart);
        }
        return nearest;
    }

    private bool Assigned(PlayerState patient) {
        foreach (var rescue in workers) if (rescue.Patient == patient) return true;
        return false;
    }

    private bool Work(WorkerRescue rescue, float dt) {
        var (worker, patient) = (rescue.Carrier, rescue.Patient);
        worker.WorkState = WorkerWorkState.Idle;
        worker.LunchHeading = 0;
        if (patient.RescueCarrier == 0) {
            if (patient.TemperatureReading.Recovering) return false;
            worker.Status = "Going to the collapsed player";
            if (worker.SurfaceCrossing.Crossing != null) {
                worker.Pos = worker.SurfaceCrossing.Advance(world, worker.Pos, worker.Pos, dt, LedgeRule.Person,
                    movingOn: worker.SurfaceCrossing.MovingOn);
                return true;
            }
            if (!CanReach(worker.Pos, patient.Pos)) {
                bool atPatient = world.Walk(worker, patient.Pos, dt, reach: .4f, exact: true);
                return !atPatient && worker.WorkState != WorkerWorkState.Blocked;
            }
            if (!FindSafety(rescue) || !world.TemperatureCollapse.TryMove(patient.Id, worker.Pos)) return false;
            worker.Route.Clear();
            patient.RescueCarrier = -worker.Id;
        }

        worker.Status = "Carrying the collapsed player";
        if (!StillSafe(rescue) && !FindSafety(rescue)) return false;
        if (rescue.Waypoint < rescue.Route.Count) {
            var waypoint = rescue.Route[rescue.Waypoint];
            var next = worker.Pos.MoveToward(waypoint, dt * Pace);
            if (!CarryStep(worker.Pos, next) || !world.TemperatureCollapse.TryMove(patient.Id, next, carried: true)) return false;
            worker.Pos = next;
            if (next != waypoint) return true;
            rescue.Waypoint++;
            if (rescue.Waypoint < rescue.Route.Count) return true;
        }
        if (rescue.CabinId != 0) world.TemperatureCollapse.TryMove(patient.Id, worker.Pos, rescue.CabinId);
        return false;
    }

    private bool StillSafe(WorkerRescue rescue) => rescue.CabinId == 0
        ? world.CanStand(rescue.Destination) && world.TemperatureCollapse.SafeOnGround(rescue.Patient, rescue.Destination)
        : world.Find(rescue.CabinId) is Thing cabin && CanUseCabin(cabin, rescue.Patient);

    private bool FindSafety(WorkerRescue rescue) {
        var at = rescue.Carrier.Pos;
        var patient = rescue.Patient;
        bool cold = patient.TemperatureCollapse == TemperatureCollapseCause.Cold;
        warmth.Clear();
        if (cold) {
            foreach (var cabin in world.ThingsOf(ThingKind.Hut))
                if (CanUseCabin(cabin, patient)) warmth.Add((at.DistanceTo(Doorways.DoorPoint(cabin)), cabin));
            warmth.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));
        }
        rescue.Waypoint = 0;
        int nextSource = 0;
        for (int radius = 1; radius <= SearchRings; radius++) {
            while (nextSource < warmth.Count && warmth[nextSource].Distance <= radius) {
                var cabin = warmth[nextSource++].Source;
                if (Plan(rescue, Doorways.DoorPoint(cabin), cabin.Id)) return true;
            }
            for (int direction = 0; direction < RingDirections; direction++) {
                var point = at + Vector2.FromAngle(direction * Mathf.Tau / RingDirections) * radius;
                if (!world.CanStand(point) || !world.TemperatureCollapse.SafeOnGround(patient, point)) continue;
                if (Plan(rescue, point, 0)) return true;
            }
        }
        if (!cold) return false;
        warmth.RemoveRange(0, nextSource);
        double carryReach = world.TemperatureCollapse.ExposureSecondsLeft(patient) * Pace;
        foreach (var fire in world.ThingsOf(ThingKind.Campfire)) {
            if (fire.Burn <= 0 || fire.CaveFloor != null) continue;
            float distance = Math.Max(0, at.DistanceTo(fire.Pos) - World.FireReach);
            if (distance <= carryReach) warmth.Add((distance, fire));
        }
        warmth.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));
        foreach (var (_, source) in warmth)
            if (PlanWarmth(rescue, source, carryReach)) return true;
        return false;
    }

    private bool PlanWarmth(WorkerRescue rescue, Thing source, double carryReach) {
        if (source.Kind == ThingKind.Hut) return Plan(rescue, Doorways.DoorPoint(source), source.Id);
        var at = rescue.Carrier.Pos;
        if (source.Pos.DistanceSquaredTo(at) < World.FireReach * World.FireReach && Plan(rescue, at, 0)) return true;
        var towardCarrier = source.Pos.DirectionTo(at);
        // Check the close edge first, then the rest of the fire's reach if the near side has blocked footing.
        for (float radius = World.FireReach - WalkSearch.WaypointReach; radius > 0; radius -= World.FireReach * .5f)
            for (int step = 0; step < RingDirections; step++) {
                int turn = (step + 1) / 2 * (step % 2 == 0 ? -1 : 1);
                var spot = source.Pos + towardCarrier.Rotated(turn * Mathf.Tau / RingDirections) * radius;
                if (at.DistanceSquaredTo(spot) <= carryReach * carryReach && world.CanStand(spot) && Plan(rescue, spot, 0)) return true;
            }
        return false;
    }

    private bool CanUseCabin(Thing cabin, PlayerState patient) =>
        cabin.CaveFloor == null && !cabin.Locked && world.CanStand(Doorways.DoorPoint(cabin)) && world.Doorways.HasPlace(cabin.Id, patient);

    private bool Plan(WorkerRescue rescue, Vector2 destination, int cabinId) {
        rescue.Route.Clear();
        var result = routes.Begin(rescue.Carrier.Pos, destination, rescue.Route, exact: true, LedgeRule.HandsFull, wholeWalk: true);
        if (result == WalkSearch.Result.Searching) result = routes.Continue(rescue.Route, 512);
        if (result != WalkSearch.Result.Found) return false;
        rescue.Destination = destination;
        rescue.CabinId = cabinId;
        return true;
    }

    private bool AtCabin(Vector2 at, Thing cabin) =>
        cabin.CaveFloor == null && at.DistanceSquaredTo(Doorways.DoorPoint(cabin)) <= Doorways.DoorReach * Doorways.DoorReach &&
        CarryStep(at, Doorways.DoorPoint(cabin));

    private bool CanReach(Vector2 from, Vector2 to) =>
        from.DistanceSquaredTo(to) <= LiftReach * LiftReach && world.CanStand(from) && CarryStep(from, to);

    private bool CarryStep(Vector2 from, Vector2 to) {
        if (!world.CanStand(to)) return false;
        float distance = from.DistanceTo(to);
        int steps = Math.Max(1, Mathf.CeilToInt(distance / .15f));
        var last = from;
        for (int step = 1; step <= steps; step++) {
            var next = from.Lerp(to, step / (float)steps);
            if ((step < steps && !world.CanStand(next)) || !SurfaceCrossing.RouteOpen(world, last, next, LedgeRule.HandsFull)) return false;
            last = next;
        }
        return true;
    }

    private void Finish(int index) {
        var rescue = workers[index];
        workers.RemoveAt(index);
        if (rescue.Patient.RescueCarrier == -rescue.Carrier.Id) End(rescue.Patient);
        rescue.Patient.RescueRetry = world.Time + 1;
        rescue.Carrier.RescueRetry = world.Time + 3;
        rescue.Carrier.Route.Clear();
        rescue.Carrier.RouteRetry = 0;
        rescue.Carrier.ReadAgain = 0;
        rescue.Carrier.Status = "Available";
    }

    private void End(PlayerState patient) {
        if (patient.RescueCarrier > 0 && world.PlayerById(patient.RescueCarrier) is PlayerState carrier) {
            carrier.RescueIntentFor = 0;
            carrier.Warp++;
        }
        patient.RescueCarrier = 0;
        patient.Warp++;
    }
}
