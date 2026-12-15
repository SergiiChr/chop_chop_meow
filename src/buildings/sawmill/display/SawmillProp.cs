using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The open loading skids, Log carriage, exposed blade, feed lever and outfeed trestles.</summary>
internal sealed class SawmillProp : Prop {
    private static readonly Material Timber = Wood("684832"), Skin = Wood("94704b"), Board = Wood("c89560");
    private static readonly Material Iron = Metal("485452", .66f, .38f), SawSteel = Metal("a5b1ac", .44f, .45f);
    private static readonly Material LeverPaint = Metal("a46c37", .52f, .26f);
    private static readonly Aabb[] HitBoxes = [
        new(new Vector3(-3.55f, 0, -.43f), new Vector3(7.10f, .76f, .94f)),
        new(new Vector3(-.52f, .60f, -.21f), new Vector3(1.08f, .61f, .52f)),
        new(new Vector3(.29f, .13f, -1.65f), new Vector3(1.30f, 1.12f, 1.3f)),
        new(new Vector3(1.32f, 0, .93f), new Vector3(1.83f, .72f, .64f)),
        new(new Vector3(-3.25f, .15f, .45f), new Vector3(2.76f, .55f, 1.02f))
    ];
    private static readonly Vector3 Hinge = new(SawmillSite.Stand.X, .69f, .38f);
    private static readonly Vector3 LeftGrip = new(.17f, .37f, .25f), RightGrip = new(-.17f, .37f, .25f);
    private readonly Node3D blade, lever, carriage, log, engine;
    private readonly MeshInstance3D[] boards = new MeshInstance3D[6];

    internal SawmillProp() {
        Kind = ThingKind.Sawmill;
        float longRail = SawmillSite.HalfTrack * 2;
        foreach (float x in (ReadOnlySpan<float>)[-3.18f, -1.70f, 0, 1.70f, 3.18f]) {
            Box(Body, new(.25f, .14f, .97f), new(x, .07f, 0), Timber);
            Box(Body, new(.17f, .51f, .62f), new(x, .29f, 0), Timber);
        }
        foreach (float z in (ReadOnlySpan<float>)[-.33f, .33f]) {
            Box(Body, new(longRail, .14f, .17f), new(0, .51f, z), Skin);
            Box(Body, new(longRail, .048f, .11f), new(0, .60f, z), Iron);
        }
        foreach (float x in (ReadOnlySpan<float>)[-3.00f, -.76f]) {
            Box(Body, new(.15f, .49f, .17f), new(x, .245f, 1.33f), Timber);
            Box(Body, new(.16f, .10f, 1.12f), new(x, .55f, .92f), Skin, new(-5, 0, 0));
            Box(Body, new(.19f, .08f, .20f), new(x, .58f, 1.42f), LeverPaint);
        }
        foreach (float x in (ReadOnlySpan<float>)[1.46f, 2.98f]) {
            Box(Body, new(.16f, .49f, .45f), new(x, .245f, 1.30f), Timber);
            Box(Body, new(.18f, .12f, .54f), new(x, .49f, 1.30f), Skin);
        }
        Box(Body, new(1.9f, .10f, .57f), At(SawmillSite.Output, .56f), Skin);
        for (int i = 0; i < boards.Length; i++)
            boards[i] = Box(Body, new(1.75f - i % 3 * .06f, .05f, .11f),
                At(SawmillSite.Output, .63f + i / 3 * .052f) + new Vector3(.05f * (i % 2), 0, (i % 3 - 1) * .134f), Board);

        Box(Body, new(1.07f, .32f, 1.27f), At(SawmillSite.Engine, .16f), Timber);
        Box(Body, new(.82f, .07f, 1.22f), At(SawmillSite.Engine, .35f), Iron);
        engine = new SteamEngineShape(Body).Root;
        engine.Position = At(SawmillSite.Engine, .39f);
        engine.RotationDegrees = new(0, 90, 0);

        Box(Body, new(.31f, .34f, .70f), new(0, .48f, 0), Iron);
        blade = Pivot(Body, new(0, .74f, 0));
        const float radius = SawmillSite.BladeRadius;
        Cylinder(blade, radius, radius, .044f, Vector3.Zero, SawSteel, new(90, 0, 0), sides: 24);
        Cylinder(blade, .093f, .093f, .12f, Vector3.Zero, Iron, new(90, 0, 0), sides: 9);
        for (int i = 0; i < 24; i++) {
            float angle = i * Mathf.Tau / 24;
            Box(blade, new(.067f, .07f, .055f), new(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0),
                SawSteel, new(0, 0, i * 15 - 23));
        }

        carriage = Pivot(Body, new(-SawmillSite.Travel, 0, 0));
        foreach (float x in (ReadOnlySpan<float>)[-.95f, .95f]) {
            Box(carriage, new(.16f, .06f, .74f), new(x, .63f, 0), Iron);
            foreach (float z in (ReadOnlySpan<float>)[-.25f, .25f])
                Cylinder(carriage, .061f, .061f, .08f, new(x, .61f, z), Iron, new(90, 0, 0), sides: 8);
        }
        var model = new HeavyCarryProp(ThingKind.Log);
        log = model.Root;
        Body.AddChild(log);

        lever = Pivot(Body, Hinge);
        Box(lever, (LeftGrip - RightGrip).Abs() + new Vector3(.08f, .065f, .065f), (LeftGrip + RightGrip) * .5f, Skin);
        Box(lever, new(.056f, .47f, .053f), (LeftGrip + RightGrip) * .25f, LeverPaint, new(34, 0, 0));
        engine.Hide();
        log.Hide();
        foreach (var board in boards) board.Hide();
    }

    internal void Warm() {
        engine.Show();
        log.Show();
        foreach (var board in boards) board.Show();
    }

    internal void ShowBuildArea() {
        var area = SawmillSite.Reserved;
        foreach (float x in (ReadOnlySpan<float>)[area.Position.X, area.End.X])
            Box(Body, new(.05f, .012f, area.Size.Y), new(x, .023f, area.GetCenter().Y), LeverPaint);
        foreach (float z in (ReadOnlySpan<float>)[area.Position.Y, area.End.Y])
            Box(Body, new(area.Size.X, .012f, .05f), new(area.GetCenter().X, .023f, z), LeverPaint);
    }

    internal bool Pick(Vector3 origin, Vector3 direction, out float distance) {
        var fromWorld = Body.GlobalTransform.AffineInverse();
        var local = fromWorld * origin;
        var ray = fromWorld.Basis * direction;
        distance = float.MaxValue;
        foreach (var box in HitBoxes)
            if (WorldView.RayBox(local, ray, box, out float hit)) distance = Math.Min(distance, hit);
        return distance < float.MaxValue;
    }

    internal void Sync(SawmillState? state, int output, bool live, float dt) {
        engine.Visible = state?.Engine.Installed == true;
        log.Visible = state is { LogWood: > 0 };
        int show = Math.Min(boards.Length, (output + 3) / 4);
        for (int i = 0; i < boards.Length; i++) boards[i].Visible = i < show;
        float fed = state?.Fed ?? 0, sawn = (float)(state?.Sawed ?? 0);
        float hit = state?.KickbackLeft > 0 ? 1 - state.KickbackLeft / Sawmill.HaltSeconds : 1;
        float kick = Mathf.SmoothStep(0, .13f, hit) * (1 - Mathf.SmoothStep(.13f, .91f, hit));
        float x = Mathf.Lerp(-SawmillSite.Travel, SawmillSite.Travel, sawn) - kick * .46f;
        float lift = Mathf.SmoothStep(0, 1, fed);
        carriage.Position = new(x, 0, 0);
        log.Position = new(x, Mathf.Lerp(SawmillSite.SkidHeight, SawmillSite.RailHeight, lift) + kick * .19f,
            SawmillSite.Intake.Y * (1 - lift) + kick * .07f);
        log.Rotation = new(0, -.13f * kick, .12f * kick);
        float handle = fed < 1 ? Mathf.Sin(fed * Mathf.Pi) * -.57f : -sawn * .22f;
        lever.Rotation = new(handle + .95f * kick, 0, 0);
        if (live && state?.Motion == SawmillMotion.Sawing) blade.RotateZ(dt * 34);
    }

    internal void ShowOperator(ActorRig rig, Vector3 stand, float rotation, SawmillState state, CombatReactions.Reaction reaction) {
        var turn = new Basis(Vector3.Up, -rotation);
        rig.Root.Transform = new Transform3D(Basis.LookingAt(turn * Vector3.Back, Vector3.Up), stand);
        float effort = state.Motion == SawmillMotion.Feeding ? Mathf.Sin(state.Fed * Mathf.Pi) : .5f + (float)state.Sawed * .35f;
        rig.Show(ActorAnimation.OnFeet(new Pose(Lean: 7 + effort * 12, Hips: .78f - effort * .075f, Head: -8), .11f, -.07f), null, false);
        rig.HoldPumpHandle(lever.ToGlobal(LeftGrip), lever.ToGlobal(RightGrip), 1, reaction);
    }

    private static Vector3 At(Vector2 point, float y) => new(point.X, y, point.Y);
}
