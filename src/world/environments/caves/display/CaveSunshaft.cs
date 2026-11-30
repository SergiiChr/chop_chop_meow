using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A narrow shaft through one real opening, ending before the cave's drawn rock.</summary>
internal sealed partial class CaveSunshaft : MeshInstance3D {
    private static readonly Shader Shader = GD.Load<Shader>("res://assets/environment/cave/sunshaft.gdshader");
    private static readonly StringName Strength = "strength", Sunlight = "sunlight";
    private readonly ShaderMaterial material = new() { Shader = Shader };
    internal readonly float Length;

    internal CaveSunshaft(Vector3 gap, Vector3 direction, Transform3D mouth, float width, float reach) {
        var start = gap;
        for (int i = 0; i < 12 && Rock(start) > -.12f; i++) start.Y -= .025f;
        direction = direction.Normalized();
        for (float distance = .1f; distance <= reach; distance += .1f) {
            if (Rock(start + direction * distance) > -.16f) break;
            Length = distance;
        }
        Transform = mouth.AffineInverse() * new Transform3D(Basis.LookingAt(direction, Vector3.Up), start);
        Mesh = Build(Math.Max(.1f, Length), width);
        MaterialOverride = material;
        CastShadow = ShadowCastingSetting.Off;
        ExtraCullMargin = .3f;
        Visible = false;
    }

    private static float Rock(Vector3 at) {
        var square = new Vector2I(Mathf.FloorToInt(at.X / CaveGround.Square), Mathf.FloorToInt(at.Z / CaveGround.Square));
        return ValleyCaves.Map.Ground.Rock(square)?.At(at) ?? CaveMap.Solid;
    }

    internal void Show(float strength, Color sunlight) {
        Visible = strength > .002f && Length > .4f;
        if (!Visible) return;
        material.SetShaderParameter(Strength, strength);
        material.SetShaderParameter(Sunlight, sunlight);
    }

    internal static void Warm(Node3D warm) {
        var material = new ShaderMaterial { Shader = Shader };
        material.SetShaderParameter(Strength, .05f);
        material.SetShaderParameter(Sunlight, Colors.White);
        warm.AddChild(new MeshInstance3D { Mesh = Build(1, 1), MaterialOverride = material, CastShadow = ShadowCastingSetting.Off });
    }

    private static Mesh Build(float length, float width) {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        var a = Vector3.Left * .035f * width;
        var b = Vector3.Right * .035f * width;
        var c = Vector3.Right * .2f * width + Vector3.Forward * length;
        var d = Vector3.Left * .2f * width + Vector3.Forward * length;
        mesh.SetNormal(Vector3.Back);
        Vertex(a, new Vector2(0, 0)); Vertex(b, new Vector2(1, 0)); Vertex(c, new Vector2(1, 1));
        Vertex(a, new Vector2(0, 0)); Vertex(c, new Vector2(1, 1)); Vertex(d, new Vector2(0, 1));
        return mesh.Commit();

        void Vertex(Vector3 at, Vector2 uv) { mesh.SetUV(uv); mesh.AddVertex(at); }
    }
}
