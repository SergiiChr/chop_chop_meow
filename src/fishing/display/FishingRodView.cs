using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Shows the rod in the fist and the line to the bobber at the server's cast point.</summary>
internal sealed class FishingRodView {
    private readonly Node3D rod, floatBody;
    private readonly MeshInstance3D line;

    internal FishingRodView(Node3D parent) {
        rod = FishingRodShape.Build();
        parent.AddChild(rod);
        floatBody = new Node3D();
        parent.AddChild(floatBody);
        Cylinder(floatBody, .037f, .079f, .12f, new(0, -.02f, 0), Mat("edeee0"), sides: 8);
        Cylinder(floatBody, .079f, .043f, .11f, new(0, .095f, 0), Mat("ef5833", glow: .18f), sides: 8);
        line = Box(parent, new(.012f, .012f, 1), Vector3.Zero, Mat("ded4a4"));
        rod.Hide(); floatBody.Hide(); line.Hide();
        line.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    internal static void Warm(Node3D parent) {
        var view = new FishingRodView(parent);
        view.rod.Show(); view.floatBody.Show(); view.line.Show();
    }

    internal void Sync(World world, PlayerState player, string? selected, ActorRig rig) {
        bool outside = rig.Root.Visible && player.CaveFloor == null && player.RespawnIn <= 0 && !player.Mauled && player.SleepingAt == 0;
        var cast = outside ? player.FishingCast : null;
        rod.Visible = outside && (cast.HasValue || selected != null && FishingRod.Is(selected) && player.Backpack[selected] > 0);
        floatBody.Visible = line.Visible = cast.HasValue;
        if (!rod.Visible) return;
        Vector3 grip = rig.Root.ToGlobal(rig.Fist(false));
        var ahead = rig.Root.GlobalBasis.Z + Vector3.Up * .4f;
        if (cast is FishingCast water) {
            Vector2 delta = water.At - player.Pos;
            float now = world.Time;
            bool fighting = water.Stage == FishingStage.Fighting;
            var tug = fighting ? delta.Normalized().Rotated(Mathf.Pi / 2) * (.24f * MathF.Sin(now * 22)) : Vector2.Zero;
            var at = water.At + tug;
            float level = water.Water == FishingWater.Sea ? Beach.LevelAtTide(world.Beach.Tide) + LakeAppearance.SeaHeight(at) - Terrain.LakeLevel : Terrain.LakeLevel;
            float bob = water.Stage == FishingStage.Bite ? .1f - .14f * MathF.Abs(MathF.Sin(now * 17)) : .14f + .025f * MathF.Sin(now * 5);
            floatBody.GlobalPosition = new(at.X, level + bob, at.Y);
            if (delta != Vector2.Zero)
                ahead = new Vector3(delta.X, 0, delta.Y).Normalized() + Vector3.Up * (fighting ? .48f + .2f * MathF.Sin(now * 22) : .35f);
        }
        rod.GlobalTransform = new Transform3D(Basis.LookingAt(ahead, Vector3.Up, useModelFront: true), grip);
        if (!line.Visible) return;
        Vector3 tip = rod.ToGlobal(Vector3.Back * FishingRodShape.Length);
        Vector3 end = floatBody.GlobalPosition;
        Vector3 span = end - tip;
        var up = MathF.Abs(span.Normalized().Dot(Vector3.Up)) > .98f ? Vector3.Right : Vector3.Up;
        line.GlobalTransform = new Transform3D(Basis.LookingAt(span, up).ScaledLocal(new(1, 1, span.Length())), (tip + end) / 2);
    }
}
