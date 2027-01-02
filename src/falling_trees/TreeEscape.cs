using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Everyone in <paramref name="world"/> who hears the yell for a falling tree and is in its way runs out to the side.
/// People wait there for it to land, while animals are spooked and keep running.
/// Players run for themselves, and someone held down or holding another stays where they are.
/// </summary>
internal sealed class TreeEscape(World world) {
    /// <summary>How much faster than their usual pace those with no run of their own hurry.</summary>
    internal const float Hurry = 2;
    /// <summary>How far past the crown they stop.</summary>
    private const float RunRoom = .8f;
    /// <summary>How near the danger one who ran from it still waits for the tree to land.</summary>
    private const float WaitRoom = 1;
    /// <summary>The shortest and the longest time it takes to start running after the yell.</summary>
    private const float QuickStart = .35f, SlowStart = .95f;
    /// <summary>How far ahead an animal looks for what is in its way.</summary>
    private const float LooksAhead = 1.4f;
    /// <summary>How fast an animal of the Badlands turns as it walks back to its route, in radians a second.</summary>
    private const float WalkTurn = 2.6f;
    internal static readonly AnimalRun DeerRun = new(Runner.BadlandsAnimal, Top: 5.6f, Calm: 1.1f, Turn: 4.5f), ValleyDeerRun = DeerRun with { Runner = Runner.Deer },
        BoarRun = new(Runner.BadlandsAnimal, Top: 3.8f, Calm: 1.25f, Turn: 4), RatRun = new(Runner.Rat, Top: 3.6f, Calm: 2.5f, Turn: 8),
        OwlRun = new(Runner.Flier, Top: 5, Calm: 4, Turn: 3.2f), FirebugRun = new(Runner.Flier, Top: 3.2f, Calm: .8f, Turn: 6);
    private static readonly AnimalRun WolfRun = new(Runner.Wolf, Top: 5.2f, Calm: 3, Turn: 5);
    /// <summary>The ways tried when the straight one is shut, the last back under the tree to its other side.</summary>
    private static readonly float[] Turns = [0, .7f, -.7f, 1.4f, -1.4f, MathF.PI];
    /// <summary>How long an animal runs on once it is clear of the tree.</summary>
    internal const float SpookedSeconds = 4;

    /// <summary>Longer than any animal goes between two steps of its run, so one that did not run for that long sets off afresh.</summary>
    private const float HeldUpSeconds = .3f;

    /// <summary>Longer than any animal takes to slow down.</summary>
    private const float CalmsWithin = 2;

    // Kept only while the world runs: an animal loaded in the middle of its run calms down.
    private readonly Dictionary<object, Spook> spooked = new();

    /// <summary>How many animals are running.</summary>
    internal int Running => spooked.Count;

    internal void Reset() => spooked.Clear();

    /// <summary>Whether a worker is in the way of a tree they were warned of.</summary>
    internal bool Threatens(Worker worker) => CanRun(worker) && Threat(worker.Pos, worker.Id, RunRoom, out _) != null;

    /// <summary>
    /// The way a person at a spot has to run from a tree they heard the yell for, or zero for one who has run clear and waits for it to land.
    /// Null for anyone it does not concern.
    /// </summary>
    internal Vector2? WayOut(object who, int id, Vector2 at) {
        if (Threat(at, id, RunRoom, out var tree) is { } away) {
            tree!.Ran.Add(who);
            return away;
        }
        return Threat(at, id, RunRoom + WaitRoom, out tree) != null && tree!.Ran.Contains(who) ? Vector2.Zero : null;
    }

    /// <summary>
    /// Runs an animal a falling tree has spooked, starting from where it faced and the <paramref name="pace"/> it had.
    /// False for one that is calm.
    /// </summary>
    /// <param name="home">Where an animal of the Badlands left its route, which it can always walk straight back to.</param>
    internal bool Run(object animal, int id, ref Vector2 at, ref float heading, float pace, AnimalRun run, float dt, Vector2 home = default) {
        var away = Threat(at, id, RunRoom, out _);
        if (!spooked.TryGetValue(animal, out var spook)) {
            if (away is not { } way) return false;
            spooked[animal] = spook = new Spook { Way = way, Heading = heading, Pace = pace };
        } else if (world.Time - spook.RanAt > HeldUpSeconds) (spook.Heading, spook.Pace) = (heading, pace);
        spook.RanAt = world.Time;
        if (away is { } clear) {
            spook.Until = world.Time + SpookedSeconds;
            // It keeps to the way it has found while that leads out from under the tree.
            if (spook.Way.Dot(clear) < .15f) spook.Way = clear;
        }
        spook.Way = WayRound(at, spook.Way, run.Runner, home);
        if (!spook.Advance(run, world.Time, dt)) { spooked.Remove(animal); return false; }
        heading = spook.Heading;
        var next = at + Vector2.FromAngle(heading) * spook.Pace * dt;
        if (Passes(at, next, run.Runner, home)) at = next;
        else spook.Pace = 0;
        return true;
    }

    /// <summary>The way closest to <paramref name="way"/> with open ground some steps ahead.</summary>
    private Vector2 WayRound(Vector2 at, Vector2 way, Runner runner, Vector2 home) {
        foreach (float turn in Turns) {
            var along = way.Rotated(turn);
            if (Passes(at, at + along * (LooksAhead * .5f), runner, home) && Passes(at + along * (LooksAhead * .5f), at + along * LooksAhead, runner, home)) return along;
        }
        return way;
    }

    private bool Passes(Vector2 from, Vector2 to, Runner runner, Vector2 home) => Open(from, to, runner) && (runner != Runner.BadlandsAnimal || WayHome(to, home));

    /// <summary>
    /// Walks an animal of the Badlands back to <paramref name="home"/> on its route, turning as it goes, and there turns it the way the route goes.
    /// True once it stands there facing that way.
    /// </summary>
    internal static bool WalkHome(ref Vector2 at, ref float heading, Vector2 home, float homeHeading, float pace, float dt) {
        bool there = at.DistanceSquaredTo(home) < .0001f;
        float toward = there ? homeHeading : (home - at).Angle();
        heading = Mathf.Wrap(Mathf.RotateToward(heading, toward, WalkTurn * dt), -MathF.PI, MathF.PI);
        float off = Math.Abs(Mathf.AngleDifference(heading, toward));
        if (there) { at = home; return off < .01f; }
        // It turns on the spot until it nearly faces home, so it never walks sideways.
        if (off < .5f) at = at.MoveToward(home, pace * dt);
        return false;
    }

    /// <summary>Whether an animal still runs from a tree.</summary>
    internal bool IsSpooked(object animal) => spooked.ContainsKey(animal);

    /// <summary>How far an animal turning on the spot has stepped round, which its legs are drawn by.</summary>
    internal static float TurnSteps(float from, float to, Vector2 moved) => moved == Vector2.Zero ? Math.Abs(Mathf.AngleDifference(from, to)) * .35f : 0;

    private Vector2? Threat(Vector2 at, int id, float room, out FallingTree? from) {
        from = null;
        if (world.TreeFalls.Falling.Count == 0 || world.TreeFalls.Underground(at)) return null;
        foreach (var tree in world.TreeFalls.Falling) {
            if (!tree.Warned || world.Time - tree.StartedAt < Mathf.Lerp(QuickStart, SlowStart, Thing.Variation(id + tree.Id, 41))
                || world.TreeFalls.BodyOf(tree).WayClear(at, room) is not { } away) continue;
            from = tree;
            return away;
        }
        return null;
    }

    private Vector2 Step(Vector2 from, Vector2 away, float length, Runner runner) {
        foreach (float turn in Turns) {
            var next = from + away.Rotated(turn) * length;
            if (Open(from, next, runner)) return next;
        }
        return from;
    }

    private bool Open(Vector2 from, Vector2 to, Runner runner) => runner switch {
        Runner.BadlandsAnimal => BadlandsTerrain.Contains(to) && world.CanStandDry(to),
        Runner.Deer => world.Deer.Open(to, mountain: true),
        Runner.Rat => world.RatBurrows.DryGround(to),
        Runner.Flier => World.Open(to),
        Runner.Wolf => world.CanStand(to) && world.WolfJumps.WayOpen(from, to),
        _ => world.CanStand(to) && SurfaceCrossing.RouteOpen(world, from, to, LedgeRule.HandsFull)
            && (runner != Runner.Geologist || world.GeologicalSurveys.InTent(from) || !world.GeologicalSurveys.InTent(to))
    };

    /// <summary>Whether a Badlands animal could walk straight back from a spot to where it left its route.</summary>
    private bool WayHome(Vector2 from, Vector2 home) {
        const float probe = .5f;
        float length = from.DistanceTo(home);
        for (float at = probe; at < length; at += probe) if (!Open(from, from.MoveToward(home, at), Runner.BadlandsAnimal)) return false;
        return true;
    }

    private bool CanRun(Worker worker) => worker.Passage is Passage.None or Passage.ToLanding && !BarrelHaul.IsOffGround(world, worker);

    /// <summary>Runs a worker out of the way, leaving what they were doing. False when they need not run or wait.</summary>
    internal bool Run(Worker worker, float dt) {
        if (!CanRun(worker) || WayOut(worker, worker.Id, worker.Pos) is not { } away) return false;
        worker.WorkState = WorkerWorkState.Fleeing;
        worker.Status = away == Vector2.Zero ? "Waiting for the tree to fall" : "Running from a falling tree";
        if (away == Vector2.Zero) return true;
        BarrelHaul.StopWater(worker);
        worker.Route.Clear();
        worker.Pos = Step(worker.Pos, away, worker.WalkSpeed * Hurry * world.WadingPace(worker.Pos) * dt, Runner.Person);
        return true;
    }

    /// <summary>Hurries a courier out of the way with the cart they pull.</summary>
    internal bool Run(TradeOrder order, float dt) {
        if (order.Passage is not (Passage.None or Passage.ToLanding) || WayOut(order, order.Id, order.Pos) is not { } away) return false;
        if (away == Vector2.Zero) return true;
        order.Route.Clear();
        order.Pos = Step(order.Pos, away, Carts.Speed * Hurry * world.WadingPace(order.Pos) * dt, Runner.Person);
        return true;
    }

    /// <summary>Where the geologist, who runs at <paramref name="speed"/>, gets to on their <paramref name="way"/> out.</summary>
    internal Vector2 RunGeologist(Vector2 from, Vector2 way, float speed, float dt) => Step(from, way, speed * dt, Runner.Geologist);

    /// <summary>Spooks a wolf, which runs off and leaves its hunt, its meal or a cabin's door. One in the air or with its teeth in somebody does not run.</summary>
    internal bool Run(Wolf wolf, float dt) {
        if (wolf.Pinning || wolf.Tugging || wolf.Side != 0 || wolf.Jump != null || wolf.Stagger > 0 || WolfSnap.Active(wolf) || WolfCounter.Active(wolf)
            || wolf.DoorCheck > DoorCheckStage.Opening) return false;
        var (at, heading) = (wolf.Pos, wolf.Heading);
        float pace = wolf.Galloping ? world.WolfHunt.RunSpeed : WolfRun.Calm;
        if (!Run(wolf, wolf.Id, ref at, ref heading, pace, WolfRun, dt * world.WadingPace(wolf.Pos))) return false;
        if (wolf.Target != 0 || wolf.DoorCheck != DoorCheckStage.None || wolf.Mode is not (WolfMode.Patrol or WolfMode.Home)) WolfPatrols.Patrol(wolf, wolf.Heading);
        wolf.Feeding = false;
        wolf.Recover = wolf.Skid = wolf.Circle = 0;
        wolf.Route.Clear();
        wolf.Galloping = true;
        (wolf.Pos, wolf.Heading) = (at, heading);
        return true;
    }

    /// <summary>Forgets the animals that died or left while spooked, which are never asked about again, and runs those that follow the clock.</summary>
    internal void Tick(float dt) {
        if (spooked.Count > 0) foreach (var (animal, spook) in spooked) if (world.Time >= spook.Until + CalmsWithin) spooked.Remove(animal);
        TickBadlandsDeer(dt);
    }

    /// <summary>
    /// Runs the deer of the Badlands out of the way. They follow the clock along their routes, so one that runs stands still on its route
    /// while it is <see cref="StruckAnimal.Aside"/> from it, walks back there once it has calmed down and goes on.
    /// </summary>
    private void TickBadlandsDeer(float dt) {
        bool warned = false;
        foreach (var tree in world.TreeFalls.Falling) warned |= tree.Warned && BadlandsTerrain.Contains(tree.Pos);
        for (int i = 0; i < BadlandsWildlife.Count; i++) {
            if (BadlandsWildlife.IsBoar(i)) continue;
            var deer = world.TreeFalls.Find(StruckAnimalKind.BadlandsDeer, i);
            if (!warned && deer is not { Gait: not BoarMode.Roaming }) continue;
            var animal = world.BadlandsAnimalAt(i);
            if (animal.Mode is BoarMode.Dead or BoarMode.Toppled) continue;
            if (deer == null) {
                if (Threat(animal.Position, i, RunRoom, out _) == null) continue;
                deer = world.TreeFalls.Remember(StruckAnimalKind.BadlandsDeer, i);
            }
            bool roaming = deer.Gait == BoarMode.Roaming;
            if (roaming && !IsSpooked(deer) && Threat(animal.Position, i, RunRoom, out _) == null) continue;
            if (roaming) deer.LeaveRoute(world.Time, animal.Heading.Angle());
            var at = animal.Position;
            var home = at - deer.Aside;
            float heading = deer.Facing;
            bool runs = Run(deer, i, ref at, ref heading, DeerWalk, DeerRun, dt, home), back = false;
            if (!runs) back = WalkHome(ref at, ref heading, home, BadlandsWildlife.At(i, deer.LeftRouteAt).Heading.Angle(), DeerWalk, dt);
            var moved = at - animal.Position;
            deer.Aside += moved;
            deer.Walked += moved.Length() + TurnSteps(deer.Facing, heading, moved);
            deer.Facing = heading;
            deer.Gait = runs ? BoarMode.Charging : BoarMode.Returning;
            if (back) deer.RejoinRoute(world.Time);
        }
    }

    /// <summary>Metres a second a Badlands deer walks back to its route.</summary>
    private const float DeerWalk = 1.1f;
}
