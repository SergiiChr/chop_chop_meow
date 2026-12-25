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
        internal readonly MeshInstance3D Cap;
        internal int Id;
        internal bool Ready;

        internal FloatView(Node3D parent) {
            parent.AddChild(Root);
            Cap = FishNetShape.Float(Root);
        }

        internal void SetReady(bool ready) {
            if (Ready == ready) return;
            Ready = ready;
            Cap.MaterialOverride = ready ? FishNetShape.Ready : FishNetShape.Filling;
        }
    }

    internal static void Warm(Node3D stage) {
        _ = new FloatView(stage);
        new FloatView(stage).SetReady(true);
    }

    internal void Update(World world, bool surface) {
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
                marker.Root.Position = WaterPoint(world, at);
                marker.SetReady(world.FishNets.Ready(net));
            }
        }
        for (int i = count; i < shown; i++) floats[i].Root.Visible = false;
        shown = count;
    }

    internal static Vector3 WaterPoint(World world, Vector2 at) =>
        new(at.X, Beach.LevelAtTide(world.Beach.Tide) + LakeAppearance.SeaHeight(at) - Terrain.LakeLevel, at.Y);

    internal int Pick(Camera3D camera, Vector2 pointer) {
        int picked = 0;
        float nearest = 14 * 14;
        for (int i = 0; i < shown; i++) {
            var marker = floats[i];
            var at = marker.Root.Position + Vector3.Up * .22f;
            if (camera.IsPositionBehind(at)) continue;
            float distance = camera.UnprojectPosition(at).DistanceSquaredTo(pointer);
            if (distance > nearest) continue;
            picked = marker.Id;
            nearest = distance;
        }
        return picked;
    }
}
