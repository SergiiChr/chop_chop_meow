using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Cast track frames, pressed fittings and the full-size Steam engine on the same mount in the bay and on the ground.</summary>
internal sealed class AutomatonShape {
    private static readonly Material steel = Metal("596b66", .67f, .36f);
    private static readonly Material tread = Metal("363d3b", .84f, .25f);
    private static readonly Material fitting = Metal("bb8e55", .59f, .39f);
    private static readonly Material edge = Metal("a1aba2", .56f, .42f);
    private readonly Node3D frame, fittings;
    private readonly SteamEngineShape engine;
    private int shown = 3;

    internal AutomatonShape(Node3D mount) {
        frame = Pivot(mount, Vector3.Zero);
        foreach (float x in (System.ReadOnlySpan<float>)[-.51f, .51f]) {
            Box(frame, new(.34f, .28f, 1.30f), new(x, .19f, 0), tread);
            foreach (float z in (System.ReadOnlySpan<float>)[-.62f, .62f]) {
                Cylinder(frame, .22f, .22f, .34f, new(x, .22f, z), tread, new(0, 0, 90), sides: 10);
                Cylinder(frame, .125f, .125f, .36f, new(x, .22f, z), steel, new(0, 0, 90), sides: 8);
            }
            Box(frame, new(.27f, .12f, 1.5f), new(x, .47f, 0), steel);
            for (int step = -3; step <= 3; step++)
                Box(frame, new(.345f, .047f, .065f), new(x, .026f, step * .17f), tread);
        }
        foreach (float z in (System.ReadOnlySpan<float>)[-.42f, .43f])
            Box(frame, new(1.08f, .17f, .20f), new(0, .44f, z), steel);
        Box(frame, new(.81f, .097f, 1.43f), new(0, .525f, 0), steel);

        fittings = Pivot(mount, Vector3.Zero);
        foreach (float x in (System.ReadOnlySpan<float>)[-.55f, .55f]) {
            Box(fittings, new(.13f, .37f, .31f), new(x, .66f, .42f), fitting, new(-16, 0, 0));
            Box(fittings, new(.12f, .13f, 1.03f), new(x, .78f, -.15f), edge);
        }
        Box(fittings, new(1.16f, .18f, .19f), new(0, .45f, .69f), fitting);
        Box(fittings, new(.64f, .063f, .075f), new(0, .59f, .69f), tread);

        engine = new SteamEngineShape(mount);
        engine.Root.Position = Automatons.EngineMount;
    }

    internal void ShowCompletedSteps(int steps) {
        if (steps == shown) return;
        shown = steps;
        frame.Visible = steps >= 1;
        fittings.Visible = steps >= 2;
        engine.Root.Visible = steps >= 3;
    }

    internal void TurnFlywheel(float angle) => engine.TurnFlywheel(angle);

    internal static Node3D Component(string item) {
        var root = new Node3D();
        if (item == Automatons.FrameCasting) {
            Box(root, new(.15f, .15f, .48f), new(0, .08f, 0), steel);
            foreach (float z in (System.ReadOnlySpan<float>)[-.16f, .16f])
                Box(root, new(.31f, .073f, .12f), new(0, .06f, z), steel);
        } else {
            Box(root, new(.27f, .047f, .24f), new(0, .024f, 0), edge);
            foreach (float x in (System.ReadOnlySpan<float>)[-.085f, .085f])
                Box(root, new(.055f, .11f, .24f), new(x, .074f, 0), fitting);
        }
        return root;
    }
}
