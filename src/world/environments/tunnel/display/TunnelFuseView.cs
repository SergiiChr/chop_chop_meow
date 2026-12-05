using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The common fuse on the tunnel wall. The glowing tip travels from the apron to each charge in turn.</summary>
internal sealed partial class TunnelFuseView : Node3D {
    private static readonly StringName BurnedTo = "burned_to", SightSpan = "sight_span";
    private static readonly ShaderMaterial Cord = new() { Shader = GD.Load<Shader>("res://assets/environment/tunnel/fuse.gdshader") };
    private static readonly StandardMaterial3D Glow = new() {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = new Color("fff2a1"),
        EmissionEnabled = true,
        Emission = new Color("ff9a32"),
        EmissionEnergyMultiplier = 5
    };
    private readonly MeshInstance3D rope;
    private readonly Node3D ember;
    private readonly float tail, first, last, tailSide, wallSide;
    private Vector2 shownSpan;
    private float shown = float.NegativeInfinity;

    internal TunnelFuseView(TunnelProject project) {
        tail = TunnelTerrain.Along(project.FuseEnd);
        tailSide = TunnelTerrain.Across(project.FuseEnd);
        first = TunnelTerrain.Along(project.Spot(0));
        last = TunnelTerrain.Along(project.Spot(project.SpotCount - 1));
        wallSide = TunnelTerrain.ChargeSide - .20f;
        rope = ModelKit.Add(this, MakeCord(), Cord, Vector3.Zero);
        CaveMouthLight.Receive(rope);
        rope.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        ember = new Node3D { Name = "TunnelFuseEmber", Visible = false };
        AddChild(ember);
        ModelKit.Sphere(ember, .064f, Vector3.Zero, Glow, new Vector3(1, 1.25f, 1), 8);
        ember.AddChild(new OmniLight3D { LightColor = new Color("ffa351"), LightEnergy = 1.4f, OmniRange = 1.7f });
    }

    // Draw the cord and spark on the loading stage to prepare their first visible frame.
    internal void Warm(Node3D stage) {
        ModelKit.Add(stage, rope.Mesh, Cord, Vector3.Zero, scale: Vector3.One * .01f).CastShadow = rope.CastShadow;
        ModelKit.Sphere(stage, .064f, Vector3.Zero, Glow, segments: 8);
    }

    internal void ShowBurn(World world, Thing? fuse, bool inside, Vector2 visibleFloor) {
        var project = world.Tunnel;
        float viewer = TunnelTerrain.Along(world.Player);
        var span = inside ? new Vector2(Math.Max(0, viewer - world.Data.SightRadius), viewer + world.Data.SightRadius)
            : new Vector2(tail, last);
        span = new Vector2(Math.Max(span.X, visibleFloor.X), Math.Min(span.Y, visibleFloor.Y));
        if (span != shownSpan) { rope.SetInstanceShaderParameter(SightSpan, span); shownSpan = span; }
        bool lit = project.Stage == TunnelStage.Blasting;
        float along = !lit ? tail - 1 : fuse != null
            ? Mathf.Lerp(tail, first, 1 - Mathf.Clamp(fuse.Fuse / Explosives.FuseSeconds, 0, 1))
            : Mathf.Lerp(first, last, project.BlastFront / (project.SpotCount - 1));
        if (along != shown) {
            rope.SetInstanceShaderParameter(BurnedTo, along);
            if (lit) ember.Position = Point(along);
            shown = along;
        }
        bool visible = lit && along >= span.X && along <= span.Y && world.Sees(new Vector2(ember.Position.X, ember.Position.Z));
        if (ember.Visible != visible) ember.Visible = visible;
        if (visible) ember.Scale = Vector3.One * (1 + .18f * Mathf.Sin(world.Time * 45));
    }

    // The loose end rests on its wooden block, lies on the apron, then rises to the first cap.
    private Vector3 Point(float along) {
        float t = Mathf.Clamp((along - tail) / (first - tail), 0, 1);
        float side = Mathf.Lerp(tailSide, wallSide, t) + .085f * Mathf.Sin(t * Mathf.Tau);
        float height = Mathf.Lerp(.12f, TunnelTerrain.ChargeHeight, Mathf.SmoothStep(.42f, 1, t));
        height += .055f * Math.Max(0, 1 - t * 8);
        if (along > first) height -= .045f * Mathf.Pow(Mathf.Sin((along - first) * Mathf.Pi * .5f), 2);
        return WorldView.To3(TunnelTerrain.At(along, side), height);
    }

    private Mesh MakeCord() {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        const int sides = 6;
        int segments = Mathf.CeilToInt((last - tail) * 3);
        var across = WorldView.To3(TunnelTerrain.Side);
        for (int i = 0; i < segments; i++) {
            float a = Mathf.Lerp(tail, last, i / (float)segments), b = Mathf.Lerp(tail, last, (i + 1f) / segments);
            var p = Point(a); var q = Point(b);
            for (int j = 0; j < sides; j++) {
                var n = Normal(j); var m = Normal(j + 1);
                Vertex(p, n, a); Vertex(q, n, b); Vertex(q, m, b);
                Vertex(p, n, a); Vertex(q, m, b); Vertex(p, m, a);
            }
        }
        return mesh.Commit();

        Vector3 Normal(int j) => across * Mathf.Cos(j * Mathf.Tau / sides) + Vector3.Up * Mathf.Sin(j * Mathf.Tau / sides);
        void Vertex(Vector3 center, Vector3 normal, float along) {
            mesh.SetNormal(normal);
            mesh.SetUV(new Vector2(along, 0));
            mesh.AddVertex(center + normal * .026f);
        }
    }
}
