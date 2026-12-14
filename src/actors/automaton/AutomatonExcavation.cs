using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Sends a powered Automaton through a fitted mine mouth to work the shared rock face.</summary>
internal sealed class AutomatonExcavation(World world) {
    internal const float DiggingRate = 2f;
    private const float ApronDepth = -1.22f, StandBack = .96f, LaneTolerance = .02f;
    private const string RouteBlocked = "The Automaton stopped where the mine route was blocked.";

    internal void Start(Thing actor, Thing mine) {
        if (actor.Automaton is not { Engine.Installed: true, Move: null, Service: null, CarryLoad: 0, Excavation: null } state
            || world.Find(actor.Id) != actor || mine.Kind != ThingKind.Mine || world.Find(mine.Id) != mine
            || !world.Reaches(actor) || world.Busy() || world.Forwarded(Verb.StartAutomatonExcavation, actor.Id, other: mine.Id)) return;
        if (mine.MineStage != MineStage.Open) { world.Say("Fit the mine frame before sending the Automaton."); return; }
        if (world.Mines.ExcavationBlock(mine) is string blocked) { world.Say(blocked); return; }
        foreach (var other in world.ThingsOf(ThingKind.Automaton)) {
            if (other.Automaton?.Excavation?.Mine != mine.Id) continue;
            world.Say("An Automaton is already assigned to excavate this mine.");
            return;
        }
        var passage = new MinePassage(mine);
        var apron = Apron(passage);
        bool inLane = InLane(passage, actor.Pos);
        if (!inLane && (!Automatons.InOrderRange(actor.Pos, apron) || !world.Automatons.ClearLeg(actor, actor.Pos, apron))
            || !world.Automatons.ClearLeg(actor, inLane ? actor.Pos : apron, Stand(passage), Heading(passage))) {
            world.Say("Move the Automaton to a clear approach near the mine entrance.");
            return;
        }
        state.Excavation = new(mine.Id) { Stage = inLane ? ExcavationStage.Advance : ExcavationStage.Approach };
    }

    internal void Stop(Thing actor) {
        if (world.Find(actor.Id) != actor || actor.Automaton is not { Excavation: not null } state
            || !world.Reaches(actor) || world.Forwarded(Verb.StopAutomatonExcavation, actor.Id)) return;
        state.Excavation = null;
    }

    internal void Tick(Thing actor, AutomatonExcavationOrder order, float dt) {
        if (!(dt > 0)) return;
        if (world.Find(order.Mine) is not { Kind: ThingKind.Mine, MineStage: MineStage.Open } mine) {
            Finish(actor, "The Automaton stopped because the mine is closed.");
            return;
        }
        if (mine.MineExcavated >= MinePassage.ExcavationLimit) {
            Finish(actor, "The Automaton finished excavating the mine.");
            return;
        }
        var passage = new MinePassage(mine);
        if (order.Stage == ExcavationStage.Approach) {
            if (Drive(actor, Apron(passage), dt) == AutomatonTravel.Arrived) order.Stage = ExcavationStage.Advance;
            return;
        }
        if (world.Mines.ExcavationBlock(mine) != null) {
            order.Stage = ExcavationStage.WaitingForOutput;
            return;
        }
        var stand = Stand(passage);
        if (actor.Pos.DistanceSquaredTo(stand) > .005f * .005f) {
            order.Stage = ExcavationStage.Advance;
            Drive(actor, stand, dt, Heading(passage));
            return;
        }
        float seconds = Math.Min(dt, world.Mines.ExcavationRemaining(mine) / DiggingRate);
        float powered = world.Automatons.RunActivity(actor, seconds);
        if (!(powered > 0)) { OutOfSupplies(actor); return; }
        order.Stage = ExcavationStage.Working;
        world.Mines.Excavate(mine, powered * DiggingRate);
    }

    private AutomatonTravel Drive(Thing actor, Vector2 to, float dt, float? heading = null) {
        float seconds = Math.Min(dt, actor.Pos.DistanceTo(to) / Automatons.Speed);
        if (seconds <= .00001f) return AutomatonTravel.Arrived;
        var next = actor.Pos.MoveToward(to, seconds * Automatons.Speed);
        if (!world.Automatons.ClearLeg(actor, actor.Pos, next, heading)) {
            Finish(actor, RouteBlocked);
            return AutomatonTravel.Blocked;
        }
        float powered = world.Automatons.RunActivity(actor, seconds);
        if (!(powered > 0)) { OutOfSupplies(actor); return AutomatonTravel.Blocked; }
        var result = world.Automatons.Travel(actor, to, powered, heading, acrossMine: heading.HasValue);
        if (result == AutomatonTravel.Blocked) Finish(actor, RouteBlocked);
        return result;
    }

    private void OutOfSupplies(Thing actor) => Finish(actor, "The Automaton needs Coal and water to excavate.");

    private void Finish(Thing actor, string message) {
        actor.Automaton!.Excavation = null;
        world.SayToAll(message);
    }

    internal static Vector2 Apron(MinePassage passage) => passage.At(ApronDepth);
    internal static float Heading(MinePassage passage) => Vector2.Down.AngleTo(passage.Inward);
    internal static bool AtMouthOrInside(MinePassage passage, Vector2 point) {
        float depth = passage.Depth(point);
        return depth > ApronDepth + LaneTolerance && depth < passage.OpenLength && Math.Abs(passage.Across(point)) < MinePassage.WidthAt(depth);
    }
    private static Vector2 Stand(MinePassage passage) => passage.At(passage.OpenLength - StandBack);
    private static bool InLane(MinePassage passage, Vector2 point) =>
        Math.Abs(passage.Across(point)) < LaneTolerance && AtMouthOrInside(passage, point);

    internal MinePassage? ExitLane(Thing actor) {
        foreach (var mine in world.ThingsOf(ThingKind.Mine)) {
            if (mine.MineStage != MineStage.Open || mine.Pos.DistanceSquaredTo(actor.Pos) > MinePassage.SearchRadius * MinePassage.SearchRadius) continue;
            var passage = new MinePassage(mine);
            if (InLane(passage, actor.Pos)) return passage;
        }
        return null;
    }

    internal static bool Valid(SaveState save) {
        foreach (var actor in save.Things.Of(ThingKind.Automaton)) {
            if (actor.Automaton?.Excavation is not { } order) continue;
            if (save.Things.Find(order.Mine) is not { Kind: ThingKind.Mine, MineStage: MineStage.Open } mine || !Enum.IsDefined(order.Stage)) return false;
            var passage = new MinePassage(mine);
            var apron = Apron(passage);
            bool onRoute = order.Stage == ExcavationStage.Approach ? Automatons.InOrderRange(actor.Pos, apron)
                : actor.Pos.DistanceSquaredTo(apron) <= LaneTolerance * LaneTolerance || InLane(passage, actor.Pos);
            if (!onRoute) return false;
            foreach (var other in save.Things.Of(ThingKind.Automaton))
                if (other.Id < actor.Id && other.Automaton?.Excavation?.Mine == order.Mine) return false;
        }
        return true;
    }
}
