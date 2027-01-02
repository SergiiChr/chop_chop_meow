using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A body pressed flat under a falling trunk, and the blood that spreads from under it.</summary>
internal sealed class CrushedBody {
    /// <summary>How much of its height a crushed body keeps, and how much wider it is pressed.</summary>
    private const float Height = .32f, Width = 1.16f;
    /// <summary>When after the trunk touches a body it starts to give, and when it is flat.</summary>
    private const float GivesAt = .05f, FlatAt = .2f;
    /// <summary>How soon the blood has spread most of the way, and when it stops.</summary>
    private const float SpreadSeconds = 1.3f;
    internal const float StillSeconds = 8;
    private const int Points = 26;

    private readonly MeshInstance3D blood;
    private float shown = -1;

    /// <param name="parent">What the blood lies under, its floor at zero.</param>
    /// <param name="radius">How far the blood spreads, in metres.</param>
    /// <param name="id">Picks the outline of the blood.</param>
    internal CrushedBody(Node3D parent, float radius, int id) {
        blood = ModelKit.Add(parent, Puddle(radius, id), WoundView.Puddle, Vector3.Up * .014f);
        blood.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        Show(0);
    }

    internal Vector3 Position { set => blood.Position = value + Vector3.Up * .014f; }
    internal bool Visible { set { if (blood.Visible != value) blood.Visible = value; } }

    /// <summary>Spreads the blood as far as it has come so many seconds after the trunk struck.</summary>
    internal void Show(float since) {
        since = Math.Clamp(since, 0, StillSeconds);
        if (since == shown) return;
        shown = since;
        float spread = .15f + .85f * (1 - MathF.Exp(-since / SpreadSeconds));
        blood.Scale = new Vector3(spread, 1, spread);
    }

    /// <summary>How a body is squashed so many seconds after the trunk struck it.</summary>
    internal static Vector3 Squash(float since) {
        float flat = Mathf.SmoothStep(GivesAt, FlatAt, since);
        return Vector3.One.Lerp(new Vector3(Width, Height, Width), flat);
    }

    /// <summary>Squashes a posed model towards <paramref name="ground"/>, however it is turned.</summary>
    internal static void Flatten(Node3D model, float ground, float since) {
        var squash = Squash(since);
        var at = model.Position;
        model.Transform = new Transform3D(Basis.FromScale(squash) * model.Basis, at with { Y = ground + (at.Y - ground) * squash.Y });
    }

    /// <summary>A flat puddle with an uneven edge.</summary>
    private static ArrayMesh Puddle(float radius, int id) {
        float a = Thing.Variation(id, 61) * Mathf.Tau, b = Thing.Variation(id, 62) * Mathf.Tau, c = Thing.Variation(id, 63) * Mathf.Tau;
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetNormal(Vector3.Up);
        for (int i = 0; i < Points; i++) {
            tool.AddVertex(Vector3.Zero);
            tool.AddVertex(Edge(i));
            tool.AddVertex(Edge(i + 1));
        }
        return tool.Commit();

        Vector3 Edge(int point) {
            float angle = point % Points * Mathf.Tau / Points;
            float reach = radius * (.78f + .12f * MathF.Sin(2 * angle + a) + .08f * MathF.Sin(3 * angle + b) + .05f * MathF.Sin(7 * angle + c));
            return new Vector3(MathF.Cos(angle) * reach, 0, MathF.Sin(angle) * reach);
        }
    }
}
