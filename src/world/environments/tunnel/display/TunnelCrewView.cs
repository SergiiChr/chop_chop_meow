using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Draws the worker's shovel load, the toss to the pile, and the stone they lift and carry.</summary>
internal sealed class TunnelCrewView(ActorRig rig) {
    internal const float Scoop = .24f, Release = .69f, Pick = .53f;
    private const float AirTime = .40f;
    private readonly LocalClock clock = new(.22f);
    private MeshInstance3D? stone;
    private WorkerWorkState last;
    private float previous, shownPhase;
    private Toss? toss;

    internal bool ShowWork(World world, Worker worker, Thing site, float dt, Sounds? sounds) {
        bool shovel = worker.WorkState == WorkerWorkState.TunnelShoveling;
        if ((!shovel && worker.WorkState != WorkerWorkState.TunnelPicking) || worker.TunnelPile == 0) return false;
        bool same = last == worker.WorkState && worker.TunnelWorkClock + .2f >= previous;
        float seconds = same ? clock.Follow(worker.TunnelWorkClock, world.Time, dt) : clock.Set(worker.TunnelWorkClock, world.Time);
        if (!same) toss = null;
        last = worker.WorkState;
        previous = worker.TunnelWorkClock;
        if (shovel) {
            float phase = Math.Clamp(seconds / TunnelJobs.ShovelStrokeSeconds, 0, 1);
            var target = world.Tunnel.RubblePile(site, worker.TunnelPile);
            var root = Stand(worker.Pos, TunnelTerrain.Inward);
            var inverse = root.AffineInverse();
            var pile = WorldView.To3(target, PileHeight(world.Tunnel.RubbleShownInPile(site, worker.TunnelPile)));
            var contact = inverse * WorldView.To3(
                TunnelTerrain.At(world.Tunnel.ClearedLength + .04f, TunnelTerrain.Across(worker.Pos)), .18f);
            rig.Show(ActorAnimation.TunnelScoop(phase, contact, MathF.CopySign(1, (inverse * pile).X)), "steel_shovel", false);
            var blade = rig.ShovelLoad;
            if (same && shownPhase < Scoop && phase >= Scoop) sounds?.Play("dig_earth", worker.Pos);
            if (same && shownPhase < Release && phase >= Release) sounds?.Play("dig_toss", worker.Pos);
            shownPhase = phase;
            if (phase < Scoop) Hide();
            else if (phase < Release) Stone(blade, .42f, Vector3.Zero);
            else {
                var flight = toss ??= new Toss(root * blade, pile, seconds);
                float air = (seconds - flight.Start) / AirTime;
                if (air > 1) Hide(); else Stone(flight.In(root, air), .42f, new Vector3(air * 4.4f, air * 3.3f, air));
            }
        } else {
            float phase = Math.Clamp(seconds / TunnelJobs.PickUpSeconds, 0, 1);
            var target = world.Tunnel.RubblePile(site, worker.TunnelPile);
            var root = Stand(worker.Pos, worker.Pos.DirectionTo(target));
            var below = root.AffineInverse() * WorldView.To3(target, PileHeight(world.Tunnel.RubbleShownInPile(site, worker.TunnelPile)));
            rig.Show(ActorAnimation.TunnelLift(phase, below), null, false);
            if (same && shownPhase < Pick && phase >= Pick) sounds?.Play("wood_rocks_inventory", target);
            shownPhase = phase;
            if (phase < Pick) Hide();
            else Stone((rig.Fist(true) + rig.Fist(false)) * .5f, .55f, Vector3.Zero);
        }
        return true;
    }

    private static float PileHeight(int count) => Mathf.Lerp(.13f, .25f, Mathf.SmoothStep(6, 24, count));

    /// <summary>Holds the rock's path still even if the shovel or pile moves after release.</summary>
    internal readonly record struct Toss(Vector3 Blade, Vector3 Pile, float Start) {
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

    private Transform3D Stand(Vector2 at, Vector2 facing) {
        var root = new Transform3D(new Basis(Vector3.Up, ActorAnimation.Yaw(facing, 0)), WorldView.To3(at));
        rig.Root.Transform = root;
        return root;
    }

    private void Hide() { if (stone is { Visible: true }) stone.Hide(); }

    private void Stone(Vector3 at, float size, Vector3 turn) {
        if (stone == null) {
            stone = ModelKit.Add(rig.Root, NatureShape.Pebble(4), NatureShape.PlainRock, at);
            CaveMouthLight.Receive(stone);
        }
        stone.Transform = new Transform3D(Basis.FromEuler(turn).Scaled(Vector3.One * size), at - Vector3.Up * (.05f * size));
        if (!stone.Visible) stone.Show();
    }

    internal static void Warm(Node3D stage) => ModelKit.Add(stage, NatureShape.Pebble(4), NatureShape.PlainRock, Vector3.Zero);
}
