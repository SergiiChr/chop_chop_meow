using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A small bat with two hinged panels to each wing, folded around its body when it hangs.</summary>
internal sealed class BatModel {
    private static readonly StandardMaterial3D Fur = Mat("604635", .94f), Ear = Mat("694b42", .9f);
    private static readonly StandardMaterial3D Membrane = new() {
        AlbedoColor = new Color("493637"),
        Roughness = .93f,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };
    private static readonly Lazy<ArrayMesh> ArmMesh = new(() => WingMesh([
        new(0, 0, .018f), new(.097f, .013f, .043f), new(.134f, 0, -.003f),
        new(.081f, -.008f, -.054f), new(.031f, -.006f, -.068f), new(0, 0, -.095f),
    ]));
    private static readonly Lazy<ArrayMesh> HandMesh = new(() => WingMesh([
        new(0, 0, 0), new(.144f, -.014f, -.043f), new(.117f, -.013f, -.065f),
        new(.093f, -.014f, -.063f), new(.068f, -.013f, -.087f), new(.038f, -.009f, -.073f),
        new(-.016f, 0, -.053f), new(-.042f, -.008f, -.056f),
    ]));

    public Node3D Root { get; } = new() { Visible = false };
    private readonly Node3D body;
    private readonly (Node3D Arm, Node3D Hand)[] wings = new (Node3D, Node3D)[2];

    public BatModel() {
        body = Pivot(Root, Vector3.Zero);
        Sphere(body, .052f, new Vector3(0, 0, -.018f), Fur, new Vector3(.74f, .69f, 1.38f), segments: 8);
        Sphere(body, .036f, new Vector3(0, -.003f, .054f), Fur, new Vector3(1, .83f, .95f), segments: 8);
        Sphere(body, .02f, new Vector3(0, -.013f, .08f), Ear, new Vector3(.86f, .64f, 1), segments: 8);
        for (int i = 0; i < wings.Length; i++) {
            int side = i == 0 ? 1 : -1;
            Cylinder(body, .014f, .004f, .043f, new Vector3(.021f * side, .041f, .057f), Ear, new Vector3(-12, 0, -22 * side), 6);
            Sphere(body, .011f, new Vector3(.016f * side, 0, -.102f), Fur, new Vector3(.72f, .75f, 1.35f), segments: 6);
            var mirror = Pivot(body, new Vector3(.028f * side, 0, .012f));
            mirror.Scale = new Vector3(side, 1, 1);
            var arm = Pivot(mirror, Vector3.Zero);
            var hand = Pivot(arm, new Vector3(.097f, .013f, .043f));
            Add(arm, ArmMesh.Value, Membrane, Vector3.Zero);
            Add(hand, HandMesh.Value, Membrane, Vector3.Zero);
            wings[i] = (arm, hand);
        }
        CaveMouthLight.Receive(Root);
    }

    /// <summary>One fan from the wing's root, with scallops where the membrane joins the fingers.</summary>
    private static ArrayMesh WingMesh(ReadOnlySpan<Vector3> outline) {
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 1; i < outline.Length - 1; i++) {
            surface.AddVertex(outline[0]); surface.AddVertex(outline[i]); surface.AddVertex(outline[i + 1]);
        }
        surface.GenerateNormals();
        return surface.Commit();
    }

    public void Show(Vector3 at, Vector3 heading, float rest, float beat, float size) {
        // The feet are the pivot while the bat hangs head down.
        var flat = new Vector3(heading.X, 0, heading.Z).Normalized();
        if (flat.IsZeroApprox()) flat = Vector3.Back;
        Root.Transform = new Transform3D(Basis.LookingAt(flat, useModelFront: true).Scaled(Vector3.One * size), at);
        float flap = MathF.Sin(beat);
        body.Position = Vector3.Down * (.113f * rest);
        float pitch = Math.Clamp(-heading.Y * .55f, -.55f, .55f);
        body.Rotation = new Vector3(Mathf.Lerp(pitch, Mathf.Pi / 2, rest), 0, 0);
        foreach (var (arm, hand) in wings) {
            arm.Rotation = new Vector3(0, Mathf.Lerp(0, 1.36f, rest), Mathf.Lerp(.64f * flap, -.37f, rest));
            hand.Rotation = new Vector3(0, Mathf.Lerp(.1f, 1.52f, rest), Mathf.Lerp(.44f * MathF.Sin(beat - .9f), -.16f, rest));
        }
    }
}
