using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows the nets in sight, with floats that rise with the sea and turn green when the catch is ready.</summary>
internal sealed class FishNetView(Node3D parent) {
    private readonly List<FloatView> floats = new();
    private readonly HashSet<int> airborne = new();
    private int shown;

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

    internal void Update(World world, bool surface, bool still) {
        int count = 0;
        if (surface && !world.Caves.Underground) {
            airborne.Clear();
            foreach (var player in world.Players)
                if (world.FishNets.Handling(player) is { Collecting: false } throwing) airborne.Add(throwing.NetId);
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
