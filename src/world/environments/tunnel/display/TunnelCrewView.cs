using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Draws the worker's shovel load, the toss to the pile, and the stone they lift and carry.</summary>
internal sealed class TunnelCrewView {
    internal const float Scoop = .24f, Release = .69f, Pick = .53f;
    private const float AirTime = .40f;
    private readonly LocalClock clock = new(.22f);
    private readonly ActorRig rig;
    private readonly MeshInstance3D stone;
    private WorkerWorkState last;
    private float previous, shownPhase, airSeconds;
    private Toss? toss;

    internal TunnelCrewView(ActorRig rig) {
        this.rig = rig;
        stone = ModelKit.Add(rig.Root, NatureShape.Pebble(4), NatureShape.PlainRock, Vector3.Zero);
        stone.Hide();
    }

    internal void ShowWork(World world, Worker worker, Thing site, ActorState state, float dt, Sounds? sounds) {
        bool stepping = worker.WorkState == WorkerWorkState.TunnelStepping;
        bool shovel = stepping || worker.WorkState == WorkerWorkState.TunnelShoveling;
        var stroke = shovel ? WorkerWorkState.TunnelShoveling : WorkerWorkState.TunnelPicking;
        bool same = last == stroke && worker.TunnelWorkClock + .2f >= previous;
        float seconds = same ? clock.Follow(worker.TunnelWorkClock, world.Time, dt) : clock.Set(worker.TunnelWorkClock, world.Time);
        if (!same) toss = null;
        last = stroke;
        previous = worker.TunnelWorkClock;
        var root = new Transform3D(new Basis(Vector3.Up, state.Yaw), WorldView.To3(worker.Pos));
        rig.Root.Transform = root;
        if (shovel) {
            float phase = Math.Clamp(seconds / TunnelJobs.ShovelStrokeSeconds, 0, 1);
            var target = world.Tunnel.GrowingPile(worker.TunnelPile);
            var inverse = root.AffineInverse();
            var pile = WorldView.To3(target, PileHeight(world.Tunnel.GrowingPileCount(site, worker.TunnelPile)));
            var contact = inverse * WorldView.To3(
                TunnelTerrain.At(world.Tunnel.ClearedLength + .04f, TunnelTerrain.Across(worker.Pos)), .18f);
            var pose = ActorAnimation.TunnelScoop(phase, contact, worker.TunnelPile == 1 ? 1 : -1);
            if (stepping) {
                var gait = ActorAnimation.PoseAt(ActorAction.Walk, state.Time, state.Moving);
                pose = pose.WithLegs(gait.Leg(true), gait.Leg(false)) with { Hips = gait.HipHeight };
            }
            rig.Show(state.AtWork(pose), "steel_shovel", false);
            var blade = rig.ShovelLoad;
            if (same && shownPhase < Scoop && phase >= Scoop) sounds?.Play("dig_earth", worker.Pos);
            if (same && shownPhase < Release && phase >= Release) {
                sounds?.Play("dig_toss", worker.Pos);
                toss = new Toss(root * blade, pile);
                airSeconds = 0;
            } else airSeconds += dt;
            shownPhase = phase;
            if (phase < Scoop) Hide();
            else if (phase < Release) Stone(blade, .42f, Vector3.Zero);
            else if (toss is Toss flight && airSeconds <= AirTime) {
                float air = airSeconds / AirTime;
                Stone(flight.In(root, air), .42f, new Vector3(air * 4.4f, air * 3.3f, air));
            } else Hide();
        } else {
            float phase = Math.Clamp(seconds / TunnelJobs.PickUpSeconds, 0, 1);
            var target = world.Tunnel.RubblePile(site, worker.TunnelPile);
            var below = root.AffineInverse() * WorldView.To3(target, PileHeight(TunnelProject.RubbleInPile(site, worker.TunnelPile)));
            rig.Show(state.AtWork(ActorAnimation.LiftRock(phase, below, Pick)), null, false);
            if (same && shownPhase < Pick && phase >= Pick) sounds?.Play("wood_rocks_inventory", target);
            shownPhase = phase;
            if (phase < Pick) Hide();
            else Stone((rig.Fist(true) + rig.Fist(false)) * .5f, .55f, Vector3.Zero);
        }
    }

    private static float PileHeight(int count) => Mathf.Lerp(.13f, .25f, Mathf.SmoothStep(6, 24, count));

    /// <summary>Holds the rock's path still even if the shovel or pile moves after release.</summary>
    internal readonly record struct Toss(Vector3 Blade, Vector3 Pile) {
        internal Vector3 In(Transform3D stand, float share) => stand.AffineInverse() * Flight(Blade, Pile, share);
    }

    internal static Vector3 Flight(Vector3 from, Vector3 to, float share) {
        float t = Math.Clamp(share, 0, 1);
        return from.Lerp(to, t) + Vector3.Up * (2.1f * t * (1 - t));
    }

    internal void Carry(bool rubble) {
        last = default;
        if (!rubble) { Hide(); return; }
        rig.HideCrate();
        Stone((rig.Fist(true) + rig.Fist(false)) * .5f, .60f, Vector3.Zero);
    }

    internal void Reset() {
        last = default;
        toss = null;
        Hide();
    }

    private void Hide() { if (stone.Visible) stone.Hide(); }

    private void Stone(Vector3 at, float size, Vector3 turn) {
        stone.Transform = new Transform3D(Basis.FromEuler(turn).Scaled(Vector3.One * size), at - Vector3.Up * (.05f * size));
        if (!stone.Visible) stone.Show();
    }

    internal static void Warm(Node3D stage) => ModelKit.Add(stage, NatureShape.Pebble(4), NatureShape.PlainRock, Vector3.Zero);
}
