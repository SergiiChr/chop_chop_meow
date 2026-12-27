using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows the nets in sight, with floats that rise with the sea and turn green when the net is full.</summary>
internal sealed class FishNetView {
    private readonly Node3D parent;
    private readonly Action<Vector3> splash;
    private readonly List<FloatView> floats = new();
    private readonly HashSet<int> airborne = new();
    private readonly List<FishNetLandingView> landings = new();
    // Six segments per rim, with room for four throws. Matches the sea shader's arrays.
    private readonly Vector4[] ripples = new Vector4[24];
    private readonly Vector2[] rippleAges = new Vector2[24];
    private int shown;

    internal FishNetView(Node3D parent, Action<Vector3> splash) {
        this.parent = parent;
        this.splash = splash;
        for (int i = 0; i < 4; i++) landings.Add(new FishNetLandingView(parent));
    }

    private sealed class FloatView {
        internal readonly Node3D Root = new();
        internal readonly MeshInstance3D Band;
        internal int Id;
        internal bool Ready;

        internal FloatView(Node3D parent) {
            parent.AddChild(Root);
            Band = FishNetShape.Float(Root);
        }

        internal void SetReady(bool ready) {
            if (Ready == ready) return;
            Ready = ready;
            Band.MaterialOverride = ready ? FishNetShape.Ready : FishNetShape.Filling;
        }
    }

    internal static void Warm(Node3D stage) {
        _ = new FloatView(stage);
        new FloatView(stage).SetReady(true);
    }

    internal void ObserveCast(FishNetHandling cast, FishNetHandlingView.CastFlight flight, World world, bool still) {
        if (!world.Sees(cast.Position)) return;
        FishNetLandingView? spot = null, spare = null;
        foreach (var landing in landings) {
            if (landing.NetId == cast.NetId) { spot = landing; break; }
            if (landing.NetId == 0) spare ??= landing;
        }
        if (spot == null) {
            spot = spare ?? new FishNetLandingView(parent);
            if (spare == null) landings.Add(spot);
            spot.Start(cast);
        }
        spot.Sample(flight, world.Time, Beach.LevelAtTide(world.Beach.Tide), LakeAppearance.WaveTime(still), splash);
    }

    internal void ResetLandings() {
        foreach (var landing in landings) landing.Clear();
    }

    internal void Update(World world, bool surface, bool still, CoastView coast) {
        int count = 0;
        bool visible = surface && !world.Caves.Underground;
        if (visible) {
            airborne.Clear();
            foreach (var player in world.Players)
                if (world.FishNets.Handling(player) is { Collecting: false } throwing) airborne.Add(throwing.NetId);
            foreach (var worker in world.Workers)
                if (worker.FishingTrip is { } trip && world.FishNets.Handling(trip) is { Collecting: false } throwing)
                    airborne.Add(throwing.NetId);
            foreach (var net in world.FishNets.Deployed) {
                var at = net.Position;
                if (airborne.Contains(net.Id) || !world.Sees(at)) continue;
                if (count == floats.Count) floats.Add(new FloatView(parent));
                var marker = floats[count++];
                marker.Id = net.Id;
                marker.Root.Visible = true;
                marker.Root.Transform = FloatPose(world, at, still);
                marker.SetReady(world.FishNets.Ready(net));
            }
        }
        for (int i = count; i < shown; i++) floats[i].Root.Visible = false;
        shown = count;

        int rippleCount = 0;
        double waveTime = LakeAppearance.WaveTime(still);
        float seaLevel = Beach.LevelAtTide(world.Beach.Tide);
        foreach (var landing in landings) {
            if (landing.NetId == 0) continue;
            bool seen = visible && world.Sees(landing.Position);
            landing.Draw(world.Time, seaLevel, waveTime, seen, splash);
            if (seen && landing.NetId != 0)
                rippleCount += landing.Ripples(ripples.AsSpan(rippleCount), rippleAges.AsSpan(rippleCount), world.Time);
        }
        coast.ShowNetRipples(ripples, rippleAges, rippleCount);
    }

    internal static Transform3D FloatPose(World world, Vector2 at, bool still) {
        const float span = .18f;
        double time = LakeAppearance.WaveTime(still);
        float here = WaterBody.SeaRise(at, time);
        float across = WaterBody.SeaRise(at + Vector2.Right * span, time) - WaterBody.SeaRise(at - Vector2.Right * span, time);
        float ahead = WaterBody.SeaRise(at + Vector2.Down * span, time) - WaterBody.SeaRise(at - Vector2.Down * span, time);
        var tilt = Basis.FromEuler(new Vector3(Mathf.Atan2(-ahead, 2 * span), .37f, Mathf.Atan2(across, 2 * span)));
        return new Transform3D(tilt, new(at.X, Beach.LevelAtTide(world.Beach.Tide) + here, at.Y));
    }

    internal int Pick(Camera3D camera, Vector2 pointer) {
        int picked = 0;
        float nearest = 14 * 14;
        for (int i = 0; i < shown; i++) {
            var marker = floats[i];
            var at = marker.Root.Transform;
            var center = at * FishNetShape.FloatPick;
            if (camera.IsPositionBehind(center)) continue;
            var along = at.Basis.X * FishNetShape.FloatPickLength;
            var nearestPart = Geometry2D.GetClosestPointToSegment(pointer, camera.UnprojectPosition(center - along), camera.UnprojectPosition(center + along));
            float distance = nearestPart.DistanceSquaredTo(pointer);
            if (distance > nearest) continue;
            picked = marker.Id;
            nearest = distance;
        }
        return picked;
    }
}
