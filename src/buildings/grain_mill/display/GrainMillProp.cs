using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>An open hopper feeds the millstones, with a discharge spout on one side and the Steam engine driving them from the other.</summary>
internal sealed class GrainMillProp : HearthProp {
    private static readonly StandardMaterial3D Oak = Wood("9a704a", .88f), DarkOak = Wood("614d38", .88f);
    private static readonly StandardMaterial3D Cast = Metal("435b57", .72f, .32f), Brass = Metal("b39661", .58f, .38f);
    private static readonly StandardMaterial3D Stonework = Stone("9c9385", .91f);
    private static readonly StandardMaterial3D Grain = Mat("d9b253", .98f);
    private static ArrayMesh? hopper;
    private static readonly Vector3 Across = new(0, 0, 90);
    private readonly SteamEngineShape engine;
    private readonly Node3D shaft;
    private readonly MeshInstance3D wheat, flour;
    private float heardAt;
    private const float MillX = -.56f;
    internal const float Height = 1.59f;

    internal GrainMillProp() {
        Box(Body, new(2.24f, .12f, 1.64f), new(0, .06f, 0), Stonework);
        foreach (float x in (ReadOnlySpan<float>)[-.95f, -.19f])
            foreach (float z in (ReadOnlySpan<float>)[-.37f, .37f])
                Box(Body, new(.13f, .38f, .14f), new(x, .31f, z), DarkOak);
        Box(Body, new(.96f, .10f, .97f), new(MillX, .54f, 0), Oak);
        Post(Body, .46f, .46f, .21f, new(MillX, .59f, 0), Stonework, 12);
        Post(Body, .47f, .47f, .08f, new(MillX, .70f, 0), Cast, 12);
        Post(Body, .44f, .35f, .11f, new(MillX, .80f, 0), Cast, 12);
        Box(Body, new(.25f, .075f, .48f), new(MillX, .61f, .51f), Cast, new(22, 0, 0));
        foreach (float x in (ReadOnlySpan<float>)[-.12f, .12f])
            Box(Body, new(.025f, .095f, .48f), new(MillX + x, .645f, .51f), Brass, new(22, 0, 0));

        Box(Body, new(.46f, .21f, .44f), new(MillX, .99f, -.05f), Oak);
        Add(Body, hopper ??= BuildHopper(), Oak, new(MillX, 0, -.05f));
        foreach (float sign in (ReadOnlySpan<float>)[-1, 1]) {
            Box(Body, new(.94f, .06f, .065f), new(MillX, 1.47f, -.05f + sign * .434f), DarkOak);
            Box(Body, new(.065f, .06f, .81f), new(MillX + sign * .434f, 1.47f, -.05f), DarkOak);
        }
        wheat = Cylinder(Body, .30f, .41f, .17f, new(MillX, 1.24f, -.05f), Grain, new(0, 45, 0), sides: 4);
        var sack = PileShape.HeapOf(GrainMill.Flour, PileShape.Fallback);
        flour = Add(Body, sack.Mesh, sack.Material!, new(MillX, .12f, .56f), scale: Vector3.One * .83f);

        Box(Body, new(.83f, .10f, 1.58f), new(.52f, .17f, .02f), DarkOak);
        engine = new SteamEngineShape(Body);
        engine.Root.Position = new(.52f, .22f, .02f);
        Vent = engine.Root.Position + SteamEngineShape.Exhaust;

        // A keyed coupling drives the gears beside the millstones from the center of the flywheel.
        var axle = engine.Root.Position + SteamEngineShape.FlywheelCenter;
        var gear = new Vector3(-.25f, axle.Y, axle.Z);
        Box(Body, new(.32f, .42f, .22f), gear + new Vector3(-.10f, -.16f, 0), Cast);
        shaft = Pivot(Body, (axle + gear) / 2);
        Cylinder(shaft, .047f, .047f, axle.X - gear.X, Vector3.Zero, Cast, Across, 8);
        Box(shaft, new(.105f, .11f, .11f), Vector3.Right * .06f, Brass);
        SetContents(installed: false, 0, 0, 0);
    }

    /// <summary>The hopper's outer boards, open inner walls and rim meet at the mitered corners.</summary>
    private static ArrayMesh BuildHopper() {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        ReadOnlySpan<Vector3> corners = [new(-1, 0, -1), new(1, 0, -1), new(1, 0, 1), new(-1, 0, 1)];
        for (int i = 0; i < corners.Length; i++) {
            var a = corners[i];
            var b = corners[(i + 1) % corners.Length];
            var outward = a + b;
            var throatA = a * .23f + Vector3.Up * 1.08f;
            var throatB = b * .23f + Vector3.Up * 1.08f;
            var topA = a * .455f + Vector3.Up * 1.49f;
            var topB = b * .455f + Vector3.Up * 1.49f;
            var innerA = a * .405f + Vector3.Up * 1.49f;
            var innerB = b * .405f + Vector3.Up * 1.49f;
            Face(throatA, throatB, topB, topA, outward);
            Face(topA, topB, innerB, innerA, Vector3.Up);
            Face(a * .185f + Vector3.Up * 1.08f, b * .185f + Vector3.Up * 1.08f, innerB, innerA, -outward);
        }
        return surface.Commit();

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward) {
            var normal = (c - a).Cross(b - a).Normalized();
            if (normal.Dot(outward) < 0) { (b, d) = (d, b); normal = -normal; }
            surface.SetNormal(normal);
            surface.AddVertex(a); surface.AddVertex(b); surface.AddVertex(c);
            surface.AddVertex(a); surface.AddVertex(c); surface.AddVertex(d);
        }
    }

    internal void SetContents(bool installed, float wheatLoaded, int flourGround, float poweredSeconds) {
        engine.Root.Visible = shaft.Visible = installed;
        wheat.Visible = wheatLoaded > 0;
        flour.Visible = flourGround > 0;
        if (wheat.Visible) {
            float fill = Math.Clamp(wheatLoaded / GrainMill.BatchSize, 0, 1);
            wheat.Position = new(MillX, 1.105f + .28f * fill, -.05f);
            wheat.Scale = new(.64f + .68f * fill, 1, .64f + .68f * fill);
        }
        if (!installed) return;
        // One turn per second under power, with a whole number of turns at the end of a batch.
        float turn = poweredSeconds * Mathf.Tau;
        engine.TurnFlywheel(turn);
        shaft.Rotation = new(turn, 0, 0);
    }

    /// <summary>One metal knock and one exhaust puff per turn, timed from the same powered seconds as the crank.</summary>
    internal void PlayEngine(Sounds? sounds, Vector2 at, float power, bool running) {
        float before = heardAt;
        heardAt = power;
        if (!running || before < 0 || power <= before || power - before >= 1) return;
        if (PassedStroke(.14f)) sounds?.Play("rail_clink", at, pitch: .84f);
        if (PassedStroke(.53f)) sounds?.Play("bellows_pump", at, pitch: 1.14f);

        bool PassedStroke(float stroke) => MathF.Floor(before - stroke) != MathF.Floor(power - stroke);
    }

    internal void Warm() => SetContents(installed: true, GrainMill.BatchSize, 1, 0);
}
