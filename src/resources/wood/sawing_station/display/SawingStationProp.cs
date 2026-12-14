using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The joint saw and all four grips move together on the timber frame.</summary>
internal sealed class SawingStationProp : Prop {
    private const float LogHeight = .91f, GripEnd = 1.63f, GripWidth = .105f;
    private readonly Node3D log = new HeavyCarryProp(ThingKind.Log).Root;
    private readonly Node3D saw = new();
    private readonly LocalClock clock = new(.2f);
    private float loadSlide;
    private bool loaded;
    private readonly Aabb bounds = new(new Vector3(-.55f, 0, -1.77f), new Vector3(1.25f, 1.25f, 3.54f));

    internal SawingStationProp() {
        var timber = Wood("805437");
        var endGrain = Wood("b47b4d");
        var metal = Metal("3e4247", .55f, .65f);
        var blade = Metal("aeb8bf", .52f, .60f);
        var grip = Wood("a0542e");
        foreach (float z in (System.ReadOnlySpan<float>)[-.99f, .99f]) {
            foreach (float x in (System.ReadOnlySpan<float>)[-.31f, .31f])
                Box(Body, new Vector3(.145f, .79f, .16f), new Vector3(x, .39f, z), timber, new Vector3(0, 0, -x * 25));
            Box(Body, new Vector3(.89f, .15f, .24f), new Vector3(.04f, .695f, z), endGrain);
            foreach (float x in (System.ReadOnlySpan<float>)[-.18f, .18f])
                Box(Body, new Vector3(.10f, .13f, .26f), new Vector3(x, .79f, z), endGrain, new Vector3(0, 0, -x * 135));
            Box(Body, new Vector3(.13f, .16f, .19f), new Vector3(-.32f, .826f, z), timber);
            Box(Body, new Vector3(.085f, .054f, .14f), new Vector3(-.30f, .902f, z), metal);
            Box(Body, new Vector3(.49f, .063f, .21f), new Vector3(.43f, .776f, z), metal);
            Cylinder(Body, .04f, .04f, .22f, new Vector3(.62f, .812f, z), metal, new Vector3(90, 0, 0), 10);
        }
        foreach (float x in (System.ReadOnlySpan<float>)[-.32f, .32f])
            Box(Body, new Vector3(.11f, .13f, 2.36f), new Vector3(x, .32f, 0), timber);
        Body.AddChild(log);
        log.RotationDegrees = new Vector3(0, -90, 0);
        log.Position = new Vector3(0, LogHeight - .16f, 0);
        log.Hide();

        Body.AddChild(saw);
        Box(saw, new Vector3(.027f, .14f, 3.08f), new Vector3(0, -.034f, 0), blade);
        Box(saw, new Vector3(.034f, .025f, 3.08f), new Vector3(0, .041f, 0), metal);
        for (int i = 0; i < 56; i++)
            Box(saw, new Vector3(.022f, .038f, .038f), new Vector3(0, -.101f, (i - 27.5f) * .053f), blade,
                Vector3.Right * (i % 2 == 0 ? 40 : -40));
        foreach (float side in (System.ReadOnlySpan<float>)[-1, 1]) {
            Box(saw, new Vector3(.055f, .074f, .18f), new Vector3(0, .015f, side * 1.555f), metal);
            Cylinder(saw, .035f, .035f, .30f, new Vector3(0, .015f, side * GripEnd), grip, new Vector3(0, 0, 90), 12);
        }
        saw.Position = Parked;
    }

    private static readonly Vector3 Parked = new(-.30f, LogHeight + .12f, 0);

    internal void Step(SawingState state, float time, float dt, bool watched, bool remote) {
        bool hasLog = state.LogWood > 0;
        if (hasLog && !loaded) loadSlide = watched ? 1 : 0;
        loaded = hasLog;
        log.Visible = hasLog;
        loadSlide = Mathf.MoveToward(loadSlide, 0, dt * 4);
        log.Position = new Vector3(SawingStation.DeliveryOffset.X * Mathf.SmoothStep(0, 1, loadSlide),
            LogHeight - .16f - .02f * loadSlide, 0);
        float advance = remote && state.Cutting && watched
            ? Mathf.Min(clock.Follow(state.Seconds, time, dt), SawingStation.Seconds) : clock.Set(state.Seconds, time);
        var cut = new Vector3(0, LogHeight + .26f - .31f * advance / SawingStation.Seconds,
            -.16f * Mathf.Cos(advance / SawingStation.StrokeSeconds * Mathf.Tau));
        var at = hasLog ? Parked.Lerp(cut, Mathf.SmoothStep(0, .12f, advance)) : Parked;
        saw.Position = watched && !state.Cutting ? saw.Position.MoveToward(at, dt * 2.5f) : at;
    }

    internal bool Pick(Vector3 origin, Vector3 ray, out float distance) {
        var into = Body.GlobalTransform.AffineInverse();
        return WorldView.RayBox(into * origin, into.Basis * ray, bounds, out distance);
    }

    internal void Grip(ActorRig rig, ActorState actor, int end) {
        if (!rig.Root.Visible || actor.Action != ActorAction.SawAtStation) return;
        rig.HoldJointSaw(GripPoint(end, true), GripPoint(end, false), Mathf.SmoothStep(0, 1, actor.Blend));
    }

    internal Vector3 GripPoint(int end, bool left) {
        float side = end == 0 ? -1 : 1;
        return saw.ToGlobal(new Vector3(side * (left ? GripWidth : -GripWidth), .015f, side * GripEnd));
    }
}
