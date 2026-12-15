using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Releases the Workshop assembly as a settlement-owned actor and carries out its movement orders on the host.</summary>
internal sealed class Automatons(World world) {
    internal const string Project = "automaton", FrameCasting = "automaton_frame_casting", Fittings = "automaton_fittings";
    internal const float Width = 1.38f, Length = 1.68f, Height = 1.49f, Clearance = 1.09f;
    private const float Speed = 1.25f, OrderRange = 9f, StepLength = .20f;
    internal static readonly Vector3 EngineMount = new(0, .58f, -.03f);

    internal bool Known => world.Schematics.HasRead(Schematics.ForbiddenSteamDiscoveries);

    internal bool Release(Thing workshop, Vector2 at) {
        if (!Fits(at)) return false;
        world.Add(ThingKind.Automaton, at, rotation: workshop.Rotation);
        world.Got(Project);
        world.SayToAll("An Automaton is ready outside the Workshop.");
        return true;
    }

    internal void OrderMove(Thing actor, Vector2 at) {
        if (actor.Automaton is not { Engine.Installed: true } state || world.Find(actor.Id) != actor || !at.IsFinite() || world.Busy()) return;
        if (!world.Reaches(actor)) { world.Say("Move closer to the Automaton."); return; }
        float distance = actor.Pos.DistanceTo(at);
        if (distance > OrderRange) { world.Say("Choose a point closer to the Automaton."); return; }
        if (world.Forwarded(Verb.MoveAutomaton, actor.Id, at: at)) return;
        int steps = (int)MathF.Ceiling(distance / StepLength);
        for (int step = 1; step <= steps; step++) {
            if (Fits(actor.Pos.Lerp(at, step / (float)steps), actor)) continue;
            world.Say("The Automaton needs a clear path over dry ground.");
            return;
        }
        state.Move = distance <= .01f ? null : new AutomatonMove(at.X, at.Y);
    }

    internal void Tick(float dt) {
        foreach (var actor in world.ThingsOf(ThingKind.Automaton)) {
            if (actor.Automaton is not { Move: { } move } state) continue;
            if (!state.Engine.Installed || Travel(actor, move.Destination, dt) != AutomatonTravel.Moving) state.Move = null;
        }
    }

    /// <summary>Moves along a straight leg and reports whether it is moving, arrived or blocked.</summary>
    internal AutomatonTravel Travel(Thing actor, Vector2 at, float dt) {
        if (world.Remote || actor.Automaton == null || world.Find(actor.Id) != actor || !at.IsFinite()) return AutomatonTravel.Blocked;
        const float arrival = .005f;
        var heading = at - actor.Pos;
        if (heading.LengthSquared() <= arrival * arrival) return AutomatonTravel.Arrived;
        float advance = Math.Min(Speed * dt, heading.Length());
        if (!(advance > 0)) return AutomatonTravel.Moving;
        var direction = heading.Normalized();
        while (advance > 0) {
            float stride = Math.Min(advance, StepLength);
            var next = actor.Pos + direction * stride;
            if (!Fits(next, actor)) return AutomatonTravel.Blocked;
            actor.Pos = next;
            actor.Rotation = Vector2.Down.AngleTo(direction);
            advance -= stride;
        }
        return actor.Pos.DistanceSquaredTo(at) <= arrival * arrival ? AutomatonTravel.Arrived : AutomatonTravel.Moving;
    }

    private bool Fits(Vector2 at, Thing? actor = null) {
        if (!Dry(at, actor)) return false;
        for (int i = 0; i < 8; i++)
            if (!Dry(at + Clearance * Vector2.FromAngle(i * Mathf.Pi / 4), actor)) return false;
        return true;
    }

    private bool Dry(Vector2 at, Thing? actor) => Terrain.OnMap(Terrain.TileAt(at)) && !Terrain.Sea(at)
        && !Terrain.InLake(at) && !BadlandsTerrain.InWater(at) && world.CanStand(at, actor);

    internal static bool Valid(Thing thing) => thing.Kind == ThingKind.Automaton
        ? thing.Id > 0 && thing.Pos.IsFinite() && Terrain.OnMap(Terrain.TileAt(thing.Pos)) && float.IsFinite(thing.Rotation)
            && thing.CaveFloor == null && thing.Automaton is { Engine: { Installed: true } engine } state && engine.Valid()
            && (state.Move is not { } move || move.Destination.IsFinite() && move.Destination.DistanceSquaredTo(thing.Pos) <= OrderRange * OrderRange)
        : thing.Automaton == null;
}

internal enum AutomatonTravel { Moving, Arrived, Blocked }
