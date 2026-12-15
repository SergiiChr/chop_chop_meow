using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Sends a powered Automaton to a mine or utility tunnel to work the shared rock face.</summary>
internal sealed class AutomatonExcavation(World world) {
    internal const float DiggingRate = 2f;
    private const float ApronDepth = -1.22f, StandBack = .96f, LaneTolerance = .02f;
    private const string RouteBlocked = "The Automaton stopped where the mine route was blocked.";

    internal void Start(Thing actor, Thing site) {
        if (actor.Automaton is not { Engine.Installed: true, Move: null, Service: null, CarryLoad: 0, Excavation: null } state
            || world.Find(actor.Id) != actor || site.Kind is not (ThingKind.Mine or ThingKind.Tunnel) || world.Find(site.Id) != site
            || !world.Reaches(actor) || world.Busy() || world.Forwarded(Verb.StartAutomatonExcavation, actor.Id, other: site.Id)) return;
        bool utility = site.Kind == ThingKind.Tunnel;
        if (utility) {
            if (site != world.Tunnel.Site || site.TunnelStage != TunnelStage.UtilityTunnel) return;
        } else {
            if (site.MineStage != MineStage.Open) { world.Say("Fit the mine frame before sending the Automaton."); return; }
            if (world.Mines.ExcavationBlock(site) is string blocked) { world.Say(blocked); return; }
        }
        foreach (var other in world.ThingsOf(ThingKind.Automaton)) {
            if (other.Automaton?.Excavation?.Site != site.Id) continue;
            world.Say(utility ? "An Automaton is already assigned to excavate the utility tunnel." : "An Automaton is already assigned to excavate this mine.");
            return;
        }
        var passage = utility ? default : new MinePassage(site);
        var apron = utility ? AutomatonUtilityTunnel.ValleyApron : Apron(passage);
        var stand = utility ? AutomatonUtilityTunnel.Stand(world.Tunnel) : Stand(passage);
        float heading = utility ? AutomatonUtilityTunnel.Heading : Heading(passage);
        bool inLane = utility ? AutomatonUtilityTunnel.InLane(world.Tunnel, actor.Pos) : InLane(passage, actor.Pos);
        if (!inLane && (!Automatons.InOrderRange(actor.Pos, apron) || !world.Automatons.ClearLeg(actor, actor.Pos, apron))
            || !world.Automatons.ClearLeg(actor, inLane ? actor.Pos : apron, stand, heading)) {
            world.Say(utility ? "Move the Automaton to a clear approach near the utility tunnel." : "Move the Automaton to a clear approach near the mine entrance.");
            return;
        }
        state.Excavation = new(site.Id) { Stage = inLane ? ExcavationStage.Advance : ExcavationStage.Approach };
    }

    internal void Stop(Thing actor) {
        if (world.Find(actor.Id) != actor || actor.Automaton is not { Excavation: not null } state
            || !world.Reaches(actor) || world.Forwarded(Verb.StopAutomatonExcavation, actor.Id)) return;
        state.Excavation = null;
    }

    internal void Tick(Thing actor, AutomatonExcavationOrder order, float dt) {
        if (!(dt > 0)) return;
        var site = world.Find(order.Site);
        if (site is { Kind: ThingKind.Tunnel, TunnelStage: TunnelStage.UtilityTunnel }) {
            WorkUtilityTunnel(actor, order, site, dt);
            return;
        }
        if (site is not { Kind: ThingKind.Mine, MineStage: MineStage.Open } mine) {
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

    private void WorkUtilityTunnel(Thing actor, AutomatonExcavationOrder order, Thing site, float dt) {
        if (order.Stage == ExcavationStage.Approach) {
            if (Drive(actor, AutomatonUtilityTunnel.ValleyApron, dt, utility: true) == AutomatonTravel.Arrived) order.Stage = ExcavationStage.Advance;
            return;
        }
        var stand = AutomatonUtilityTunnel.Stand(world.Tunnel);
        float heading = AutomatonUtilityTunnel.Heading;
        if (actor.Pos.DistanceSquaredTo(stand) > .005f * .005f) {
            order.Stage = ExcavationStage.Advance;
            float travel = actor.Pos.DistanceTo(stand) / Automatons.Speed;
            if (Drive(actor, stand, dt, heading, utility: true) != AutomatonTravel.Arrived) return;
            dt -= travel;
            if (dt <= 0) return;
        }
        float seconds = Math.Min(dt, (world.Tunnel.StageSeconds - site.Progress) / DiggingRate);
        float powered = world.Automatons.RunActivity(actor, seconds);
        if (!(powered > 0)) { OutOfSupplies(actor); return; }
        actor.Rotation = heading;
        order.Stage = ExcavationStage.Working;
        world.Tunnel.Work(site, powered * DiggingRate);
    }

    internal void UtilityTunnelFinished(Thing site) {
        foreach (var actor in world.ThingsOf(ThingKind.Automaton)) {
            if (actor.Automaton?.Excavation?.Site != site.Id) continue;
            Finish(actor, "The Automaton finished excavating the utility tunnel.");
            return;
        }
    }

    private AutomatonTravel Drive(Thing actor, Vector2 to, float dt, float? heading = null, bool utility = false) {
        float seconds = Math.Min(dt, actor.Pos.DistanceTo(to) / Automatons.Speed);
        if (seconds <= .00001f) return AutomatonTravel.Arrived;
        var next = actor.Pos.MoveToward(to, seconds * Automatons.Speed);
        if (!world.Automatons.ClearLeg(actor, actor.Pos, next, heading)) {
            RouteObstructed(actor, utility);
            return AutomatonTravel.Blocked;
        }
        float powered = world.Automatons.RunActivity(actor, seconds);
        if (!(powered > 0)) { OutOfSupplies(actor); return AutomatonTravel.Blocked; }
        var result = world.Automatons.Travel(actor, to, powered, heading, alongPassage: heading.HasValue);
        if (result == AutomatonTravel.Blocked) RouteObstructed(actor, utility);
        return result;
    }

    private void RouteObstructed(Thing actor, bool utility) =>
        Finish(actor, utility ? "The Automaton stopped where the utility tunnel route was blocked." : RouteBlocked);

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

    internal static bool Valid(SaveState save, float tunnelStageSeconds) {
        foreach (var actor in save.Things.Of(ThingKind.Automaton)) {
            if (actor.Automaton?.Excavation is not { } order) continue;
            if (!Enum.IsDefined(order.Stage) || !ValidRoute(save.Things.Find(order.Site), actor, order.Stage, tunnelStageSeconds)) return false;
            foreach (var other in save.Things.Of(ThingKind.Automaton))
                if (other.Id < actor.Id && other.Automaton?.Excavation?.Site == order.Site) return false;
        }
        return true;
    }

    private static bool ValidRoute(Thing? site, Thing actor, ExcavationStage stage, float tunnelStageSeconds) {
        if (site is { Kind: ThingKind.Tunnel, TunnelStage: TunnelStage.UtilityTunnel }) {
            if (stage == ExcavationStage.WaitingForOutput) return false;
            float length = site.Progress / tunnelStageSeconds * TunnelTerrain.Length;
            var valley = AutomatonUtilityTunnel.ValleyApron;
            return stage == ExcavationStage.Approach ? Automatons.InOrderRange(actor.Pos, valley)
                : actor.Pos.DistanceSquaredTo(valley) <= LaneTolerance * LaneTolerance || AutomatonUtilityTunnel.InLane(actor.Pos, length);
        }
        if (site is not { Kind: ThingKind.Mine, MineStage: MineStage.Open } mine) return false;
        var passage = new MinePassage(mine);
        var apron = Apron(passage);
        return stage == ExcavationStage.Approach ? Automatons.InOrderRange(actor.Pos, apron)
            : actor.Pos.DistanceSquaredTo(apron) <= LaneTolerance * LaneTolerance || InLane(passage, actor.Pos);
    }
}
