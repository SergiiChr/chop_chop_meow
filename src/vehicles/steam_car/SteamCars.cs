using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The host moves a single-seat ground car and its driver together, using the fitted Steam engine.</summary>
internal sealed class SteamCars(World world) {
    internal const int CargoSlots = 5, CoalCapacity = 8, WaterCapacity = 16;
    internal const float HalfWidth = .97f, HalfLength = 1.55f, DriverZ = -.16f;
    internal const float FootprintRadius = 1.83f;
    private const float ForwardSpeed = 5.5f, ReverseSpeed = 2.2f, TurnRate = 1.15f;
    private const float CoalRate = 1f / 12, WaterRate = 1f / 6, MaxStep = .035f, MaxSlope = .25f;
    private static readonly Vector2 HalfSize = new(HalfWidth, HalfLength);
    private static readonly Vector2[] Tyres = [new(-.75f, -1.08f), new(.75f, -1.08f), new(-.75f, 1.08f), new(.75f, 1.08f)];

    internal PlayerState? Driver(Thing car) {
        foreach (var player in world.Players)
            if (player.SteamCarId == car.Id) return player;
        return null;
    }

    internal static Vector2 Seat(Thing car) => car.ToWorld(new(0, DriverZ));

    internal bool InReach(Thing car) => world.Near(car, 2.15f);

    internal void Board(Thing car) {
        if (car.SteamCar == null || world.Occupied || world.Sheltered != 0 || world.Busy()) return;
        if (!InReach(car)) { world.Say("Walk closer to the Steam car."); return; }
        if (world.Forwarded(Verb.BoardSteamCar, car.Id)) return;
        if (Driver(car) != null) { world.Say("The Steam car already has a driver."); return; }
        foreach (var absent in world.S.Absent.Values) if (absent.SteamCarId == car.Id) Release(absent);
        var player = world.S.Actor;
        world.Release();
        player.SteamCarId = car.Id;
        player.Pos = Seat(car);
        player.GatherTarget = 0;
        player.Sprinting = false;
        player.Step = MoveStep.None;
        player.Warp++;
    }

    internal void Leave() {
        var player = world.S.Actor;
        if (world.Find(player.SteamCarId) is not Thing car || world.Forwarded(Verb.LeaveSteamCar, car.Id)) return;
        if (StepBeside(car, player.Pos) is not Vector2 at) { world.Say("There is no room to get out here."); return; }
        Release(player, at);
    }

    internal void Release(PlayerState player) {
        if (player.SteamCarId == 0) return;
        Release(player, world.Find(player.SteamCarId) is Thing car ? StepBeside(car, player.Pos) ?? player.Pos : player.Pos);
    }

    private static void Release(PlayerState player, Vector2 at) {
        player.SteamCarId = player.CarThrottle = player.CarSteering = 0;
        player.Pos = at;
        player.Warp++;
    }

    internal Vector2? StepBeside(Thing car, Vector2 from) {
        var left = car.ToWorld(new(-HalfWidth - .36f, DriverZ));
        var right = car.ToWorld(new(HalfWidth + .36f, DriverZ));
        if (left.DistanceSquaredTo(from) > right.DistanceSquaredTo(from)) (left, right) = (right, left);
        if (world.CanStand(left) && Dry(left)) return left;
        return world.CanStand(right) && Dry(right) ? right : null;
    }

    internal void SetEngine(Thing car, bool install) {
        if (car.SteamCar is not { } state || state.Engine.Installed == install || world.Busy()) return;
        if (!world.Reaches(car)) { world.Say("Walk closer to the Steam car."); return; }
        if (world.Forwarded(Verb.FitSteamCarEngine, car.Id, count: install ? 1 : 0)) return;
        if (Driver(car) != null) { world.Say("Get out of the Steam car before changing the engine."); return; }
        if (install) {
            if (!state.Engine.Install(world.S.Backpack)) world.Say("Bring a Steam engine in your backpack.");
        } else if (!state.Engine.Remove(world.S.Backpack)) world.Say("Make room in your backpack for the Steam engine.");
    }

    internal void Drive(int carId, int throttle, int steering) {
        var player = world.S.Actor;
        if (carId == 0 || player.SteamCarId != carId || throttle is < -1 or > 1 || steering is < -1 or > 1 ||
            world.Forwarded(Verb.DriveSteamCar, carId, other: steering, count: throttle)) return;
        player.CarThrottle = throttle;
        player.CarSteering = steering;
    }

    internal void Tick(float dt) {
        foreach (var player in world.Players) {
            if (player.SteamCarId == 0) continue;
            if (world.Find(player.SteamCarId) is not { SteamCar: { } state } car || player.Health <= 0 || player.Mauled) {
                Release(player);
                continue;
            }
            if (player.CarThrottle == 0) continue;
            float left = dt;
            while (left > 0) {
                float step = Math.Min(left, MaxStep);
                float powered = Advance(car, state, player, step);
                if (powered < step) break;
                left -= step;
            }
            player.Pos = Seat(car);
        }
    }

    private float Advance(Thing car, SteamCarState state, PlayerState driver, float dt) {
        if (!state.Engine.Installed) return 0;
        float speed = driver.CarThrottle > 0 ? ForwardSpeed : -ReverseSpeed;
        float turn = driver.CarSteering * driver.CarThrottle * TurnRate;
        float powered = state.Engine.PoweredTime(state.CoalBunker, state.WaterTank, dt, CoalRate, WaterRate);
        if (powered <= 0) return 0;
        float heading = Mathf.AngleDifference(0, car.Rotation + turn * powered);
        var next = car.Pos + (Vector2.Down * (speed * powered)).Rotated(car.Rotation + turn * powered / 2);
        if (!Clear(car, driver, next, heading)) return 0;
        state.Engine.Run(state.CoalBunker, state.WaterTank, powered, CoalRate, WaterRate);
        car.Pos = next;
        car.Rotation = heading;
        return powered;
    }

    private bool Clear(Thing car, PlayerState driver, Vector2 at, float rotation) {
        var centerHeight = world.WalkingHeight(at);
        if (MathF.Abs(centerHeight - world.WalkingHeight(car.Pos)) > MaxSlope) return false;
        foreach (var tyre in Tyres) {
            var point = at + tyre.Rotated(rotation);
            if (!GroundFits(car, point) || MathF.Abs(world.WalkingHeight(point) - centerHeight) > MaxSlope) return false;
        }
        for (int side = -1; side <= 1; side++)
            for (int along = -2; along <= 2; along++)
                if (!GroundFits(car, at + (HalfSize * new Vector2(side, along * .5f)).Rotated(rotation))) return false;
        foreach (var tree in world.ThingsOf(ThingKind.Tree))
            if (at.DistanceSquaredTo(tree.Pos) < 9 && Touches(at, rotation, tree.Pos, TreePlanting.TrunkRadius(tree.Id, tree.TreeStage))) return false;
        foreach (var player in world.Players)
            if (player != driver && player.CaveFloor == null && Touches(at, rotation, player.Pos, CaveMap.BodyRadius)) return false;
        foreach (var worker in world.Workers)
            if (worker.WorkState != WorkerWorkState.Underground && !world.Ferries.Hides(worker) && Touches(at, rotation, worker.Pos, CaveMap.BodyRadius)) return false;
        return true;
    }

    private bool GroundFits(Thing car, Vector2 point) => world.CanStand(point, car) && Dry(point);

    private bool Dry(Vector2 point) => !Terrain.Sea(point) && world.Beach.Depth(point) <= 0
        && !Terrain.InLake(point) && !BadlandsTerrain.InWater(point);

    internal static bool Touches(Vector2 at, float rotation, Vector2 point, float radius = CaveMap.BodyRadius) =>
        WorkshopSite.Touches(new Rect2(-HalfSize, HalfSize * 2), (point - at).Rotated(-rotation), radius);

    internal static bool BlocksSegment(Thing car, Vector2 from, Vector2 to) {
        var a = (from - car.Pos).Rotated(-car.Rotation);
        var b = (to - car.Pos).Rotated(-car.Rotation);
        var min = a.Min(b);
        var max = a.Max(b);
        var half = HalfSize + Vector2.One * CaveMap.BodyRadius;
        var normal = (b - a).Orthogonal();
        return min.X <= half.X && max.X >= -half.X && min.Y <= half.Y && max.Y >= -half.Y
            && MathF.Abs(a.Dot(normal)) <= half.Dot(normal.Abs());
    }

    internal static bool Valid(Thing thing) {
        if (thing.Kind != ThingKind.SteamCar) return thing.SteamCar == null;
        return thing is { CaveFloor: null, SteamCar: { } state }
            && float.IsFinite(thing.Rotation) && MathF.Abs(thing.Rotation) <= MathF.PI
            && state.Frame == SteamCarFrame.Workshop && state.Engine is not null && state.Engine.Valid()
            && thing.Inventory.Slots == CargoSlots && !thing.Inventory.UnlimitedSlots
            && Supply(state.CoalBunker, SteamEngineSlot.Coal, CoalCapacity) && Supply(state.WaterTank, Water.Liquid, WaterCapacity);
    }

    private static bool Supply(Inventory inventory, string item, int capacity) =>
        inventory is { Slots: 1, UnlimitedSlots: false } && inventory.StackSize == capacity
        && inventory.Count <= capacity && inventory.Count == inventory[item];

    internal static bool ValidDrivers(SaveState save) {
        var found = new System.Collections.Generic.HashSet<int>();
        foreach (var player in save.Absent.Values) {
            if (player.SteamCarId == 0) continue;
            if (player.CaveFloor != null || player.BoatId != 0 || player.HeavyCarryId != 0 || player.PierShed != 0
                || player.Sheltered != 0 || player.SleepingAt != 0 || player.Door != Doorway.None || player.Health <= 0
                || save.Things.Find(player.SteamCarId) is not { Kind: ThingKind.SteamCar } car
                || player.Pos.DistanceSquaredTo(Seat(car)) > .01f || !found.Add(car.Id)) return false;
        }
        return true;
    }
}
