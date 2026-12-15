using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Releases the Workshop assembly as a settlement-owned actor and carries out its movement orders on the host.</summary>
internal sealed class Automatons(World world) {
    internal const string Project = "automaton", FrameCasting = "automaton_frame_casting", Fittings = "automaton_fittings";
    internal const float Width = 1.38f, Length = 1.68f, Height = 1.49f, Clearance = 1.09f;
    internal const float Speed = 1.25f;
    internal static readonly Strength Strength = new(2);
    private const float OrderRange = 9f, StepLength = .20f;
    private const float SupplyPerSecond = 1f / 30, RestReach = .06f;
    private double ServiceInterval => 3 * world.Data.WorkdaySeconds;
    internal static readonly Vector3 EngineMount = new(0, .58f, -.03f);

    internal bool Known => world.Schematics.HasRead(Schematics.ForbiddenSteamDiscoveries);

    internal bool Release(Thing workshop, Vector2 at) {
        if (!Fits(at)) return false;
        world.Add(ThingKind.Automaton, at, rotation: workshop.Rotation);
        world.Got(Project);
        world.SayToAll("An Automaton is ready outside the Workshop.");
        return true;
    }

    internal double Condition(Thing actor) => 1 - (actor.Automaton?.ActiveSeconds ?? 0) / ServiceInterval;

    internal static bool AtRest(Thing actor) => actor.Automaton is { Move: null, Service: null, CarryLoad: 0, Excavation: null, RestingPoint: { } point }
        && point.Position.DistanceSquaredTo(actor.Pos) <= RestReach * RestReach;

    internal void SetRestingPoint(Thing actor, Vector2 at) {
        if (actor.Automaton is not { } state || world.Find(actor.Id) != actor || !MapPoint(at)
            || !world.Reaches(actor) || world.Busy() || world.Forwarded(Verb.SetAutomatonRestingPoint, actor.Id, at: at)) return;
        if (!Fits(at, actor)) { world.Say("Choose clear, dry ground for the resting point."); return; }
        state.RestingPoint = new(at.X, at.Y);
    }

    /// <summary>
    /// Supplies up to the requested active seconds to the host's current job, charging Coal, water and condition only for that time.
    /// The job checks its own work and any path clearance first and uses the returned seconds for progress.
    /// </summary>
    internal float RunActivity(Thing actor, float seconds) {
        if (world.Remote || world.Find(actor.Id) != actor || actor.Automaton is not { Move: null, Service: null } state) return 0;
        float powered = state.Engine.Run(state.Supplies, seconds, SupplyPerSecond, SupplyPerSecond);
        state.ActiveSeconds = Math.Min(ServiceInterval, state.ActiveSeconds + powered);
        return powered;
    }

    internal void OrderMove(Thing actor, Vector2 at) {
        if (actor.Automaton is not { Engine.Installed: true, Service: null, CarryLoad: 0, Excavation: null } state || world.Find(actor.Id) != actor || !at.IsFinite() || world.Busy()) return;
        if (!world.Reaches(actor)) { world.Say("Move closer to the Automaton."); return; }
        if (!InOrderRange(actor.Pos, at)) { world.Say("Choose a point closer to the Automaton."); return; }
        if (world.Forwarded(Verb.MoveAutomaton, actor.Id, at: at)) return;
        bool clear;
        if (world.AutomatonExcavation.ExitLane(actor) is { } passage) {
            float heading = AutomatonExcavation.Heading(passage);
            if (AutomatonExcavation.AtMouthOrInside(passage, at)) {
                at = passage.At(passage.Depth(at));
                clear = InOrderRange(actor.Pos, at) && ClearLeg(actor, actor.Pos, at, heading);
            } else {
                var apron = AutomatonExcavation.Apron(passage);
                clear = InOrderRange(apron, at) && ClearLeg(actor, actor.Pos, apron, heading) && ClearLeg(actor, apron, at);
            }
        } else if (AutomatonUtilityTunnel.MoveLeg(world.Tunnel, actor.Pos, at) is { } leg) {
            clear = InOrderRange(actor.Pos, leg.End) && (!leg.Exits || InOrderRange(leg.End, at))
                && ClearLeg(actor, actor.Pos, leg.End, AutomatonUtilityTunnel.Heading) && (!leg.Exits || ClearLeg(actor, leg.End, at));
            if (!leg.Exits) at = leg.End;
        } else clear = ClearLeg(actor, actor.Pos, at);
        if (!clear) { world.Say("The Automaton needs a clear path over dry ground."); return; }
        state.Move = actor.Pos.DistanceSquaredTo(at) <= .01f * .01f ? null : new AutomatonMove(at.X, at.Y);
    }

    internal void Tick(float dt) {
        foreach (var actor in world.ThingsOf(ThingKind.Automaton)) {
            var state = actor.Automaton!;
            if (state.Service is { } service) world.AutomatonService.Park(actor, service, dt);
            else if (state.Excavation is { } excavation) world.AutomatonExcavation.Tick(actor, excavation, dt);
            else if (state.Move is { } move) {
                if (state.Engine.Installed) Move(actor, move, dt);
                else state.Move = null;
            }
        }
    }

    private void Move(Thing actor, AutomatonMove move, float dt) {
        if (world.AutomatonExcavation.ExitLane(actor) is { } passage) {
            bool inside = AutomatonExcavation.AtMouthOrInside(passage, move.Destination);
            var to = inside ? move.Destination : AutomatonExcavation.Apron(passage);
            var result = Travel(actor, to, dt, AutomatonExcavation.Heading(passage), alongPassage: true);
            if (result == AutomatonTravel.Blocked || inside && result == AutomatonTravel.Arrived) actor.Automaton!.Move = null;
        } else if (AutomatonUtilityTunnel.MoveLeg(world.Tunnel, actor.Pos, move.Destination) is { } leg) {
            var result = Travel(actor, leg.End, dt, AutomatonUtilityTunnel.Heading, alongPassage: true);
            if (result == AutomatonTravel.Blocked || !leg.Exits && result == AutomatonTravel.Arrived) actor.Automaton!.Move = null;
        } else if (Travel(actor, move.Destination, dt) != AutomatonTravel.Moving) actor.Automaton!.Move = null;
    }

    /// <summary>Moves along a straight leg and reports whether it is moving, arrived or blocked.</summary>
    internal AutomatonTravel Travel(Thing actor, Vector2 at, float dt, float? facing = null, bool alongPassage = false) {
        if (world.Remote || actor.Automaton is null or { Service.Parking: AutomatonParking.Parked } || world.Find(actor.Id) != actor || !at.IsFinite()) return AutomatonTravel.Blocked;
        float arrival = facing.HasValue ? .00001f : .005f;
        var heading = at - actor.Pos;
        if (heading.LengthSquared() <= arrival * arrival) return AutomatonTravel.Arrived;
        float advance = Math.Min(Speed * dt, heading.Length());
        if (!(advance > 0)) return AutomatonTravel.Moving;
        var direction = heading.Normalized();
        while (advance > 0) {
            float stride = Math.Min(advance, StepLength);
            var next = actor.Pos + direction * stride;
            if (!Fits(next, actor, alongPassage ? facing : null)) return AutomatonTravel.Blocked;
            actor.Pos = next;
            actor.Rotation = facing ?? Vector2.Down.AngleTo(direction);
            advance -= stride;
        }
        return actor.Pos.DistanceSquaredTo(at) <= arrival * arrival ? AutomatonTravel.Arrived : AutomatonTravel.Moving;
    }

    internal static bool InOrderRange(Vector2 from, Vector2 to) => from.DistanceSquaredTo(to) <= OrderRange * OrderRange;

    internal bool ClearLeg(Thing actor, Vector2 from, Vector2 to, float? passageHeading = null) {
        int steps = (int)MathF.Ceiling(from.DistanceTo(to) / StepLength);
        for (int step = 1; step <= steps; step++)
            if (!Fits(from.Lerp(to, step / (float)steps), actor, passageHeading)) return false;
        return true;
    }

    private static bool MapPoint(Vector2 point) => point.IsFinite()
        && (Terrain.OnMap(Terrain.TileAt(point)) || BadlandsTerrain.Contains(point) || AutomatonUtilityTunnel.Contains(point));

    private bool Fits(Vector2 at, Thing? actor = null, float? passageHeading = null) {
        if (!Dry(at, actor)) return false;
        // The machine lines up its tracks before entering a narrow passage.
        if (passageHeading is float heading) {
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    if ((x != 0 || z != 0) && !Dry(at + new Vector2(x * Width / 2, z * Length / 2).Rotated(heading), actor)) return false;
            return true;
        }
        for (int i = 0; i < 8; i++)
            if (!Dry(at + Clearance * Vector2.FromAngle(i * Mathf.Pi / 4), actor)) return false;
        return true;
    }

    private bool Dry(Vector2 at, Thing? actor) => MapPoint(at) && !Terrain.Sea(at)
        && !Terrain.InLake(at) && !BadlandsTerrain.InWater(at) && world.CanStand(at, actor);

    internal bool Valid(Thing thing) => thing.Kind == ThingKind.Automaton
        ? thing.Id > 0 && MapPoint(thing.Pos) && float.IsFinite(thing.Rotation)
            && thing.CaveFloor == null && thing.Automaton is { Engine: { Installed: true } engine } state && engine.Valid()
            && state.Supplies is { Slots: 2, StackSize: AutomatonState.SupplyStack, Capacity: 0, UnlimitedSlots: false, CarriedBy: Inventory.Carrier.None }
            && state.Supplies[SteamEngineSlot.Coal] is >= 0 and <= AutomatonState.SupplyStack
            && state.Supplies[Water.Liquid] is >= 0 and <= AutomatonState.SupplyStack
            && state.Supplies[SteamEngineSlot.Coal] + state.Supplies[Water.Liquid] == state.Supplies.Count
            && state.CarryLoad >= 0 && (state.CarryLoad == 0 || state.Move == null && state.Service == null)
            && (state.Excavation == null || state.Move == null && state.Service == null && state.CarryLoad == 0)
            && state.ActiveSeconds >= 0 && state.ActiveSeconds <= ServiceInterval
            && (state.Move is not { } move || MapPoint(move.Destination) && InOrderRange(thing.Pos, move.Destination))
            && (state.RestingPoint is not { } rest || MapPoint(rest.Position))
            && (state.Service is not { } order || state.Move == null && state.ActiveSeconds > 0 && order.Workshop > 0
                && Enum.IsDefined(order.Parking) && order.Progress is >= 0 and < 1 && (order.Parking == AutomatonParking.Parked || order.Progress == 0))
        : thing.Automaton == null;
}

internal enum AutomatonTravel { Moving, Arrived, Blocked }
