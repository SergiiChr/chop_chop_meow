using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Shows the rod in the fist, the cast through the air, and the bobber at the server's cast point.</summary>
internal sealed class FishingRodView {
    private const float WindUp = .16f, Release = .25f, FollowThrough = .36f, HandSettled = .54f, Landed = .82f;
    private const float RestPitch = .337f, LiftedPitch = 1.69f, ForwardPitch = .13f;
    private const float Hang = .20f, WaterContact = .035f;
    private readonly Node3D rod, floatBody, worm, firebug;
    private readonly MeshInstance3D line;
    private readonly LocalClock castClock = new(.16f);
    private FishingCast? lastCast;
    private Vector3? releasePoint;

    internal FishingRodView(Node3D parent) {
        rod = FishingRodShape.Build();
        parent.AddChild(rod);
        floatBody = new Node3D();
        parent.AddChild(floatBody);
        Cylinder(floatBody, .037f, .079f, .12f, new(0, -.02f, 0), Mat("edeee0"), sides: 8);
        Cylinder(floatBody, .079f, .043f, .11f, new(0, .095f, 0), Mat("ef5833", glow: .18f), sides: 8);
        worm = FishingGoodsShape.Worm(detailed: false);
        worm.Scale = Vector3.One * .75f;
        floatBody.AddChild(worm);
        var bug = FirebugShape.Build();
        bug.Halo.Scale = Vector3.One * .25f;
        bug.Halo.Transparency = .45f;
        firebug = bug.Root;
        floatBody.AddChild(firebug);
        worm.Position = firebug.Position = Vector3.Down * .19f;
        line = Box(parent, new(.012f, .012f, 1), Vector3.Zero, Mat("ded4a4"));
        rod.Hide(); floatBody.Hide(); line.Hide(); worm.Hide(); firebug.Hide();
        line.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    internal static void Warm(Node3D parent) {
        var view = new FishingRodView(parent);
        view.rod.Show(); view.floatBody.Show(); view.line.Show(); view.worm.Show(); view.firebug.Show();
    }

    internal static bool HoldsRod(PlayerState player, string? selected) => player.FishingCast.HasValue
        || selected != null && FishingRod.Is(selected) && player.Backpack[selected] > 0;

    internal void Sync(World world, PlayerState player, string? selected, ActorRig rig, float dt, bool usingOars = false) {
        bool outside = rig.Root.Visible && player.CaveFloor == null && player.RespawnIn <= 0 && !player.Mauled && player.SleepingAt == 0 && player.BoatStep == BoatStep.None;
        var cast = outside ? player.FishingCast : null;
        rod.Visible = outside && !usingOars && HoldsRod(player, selected);
        floatBody.Visible = cast.HasValue;
        line.Visible = rod.Visible && floatBody.Visible;
        if (cast is FishingCast water) {
            DrawCast(world, player, rig, water, dt);
            return;
        }
        lastCast = null;
        if (rod.Visible) {
            var ahead = rig.Root.GlobalBasis.Z + Vector3.Up * .4f;
            rod.GlobalTransform = new Transform3D(Basis.LookingAt(ahead, Vector3.Up, useModelFront: true), rig.Root.ToGlobal(rig.Fist(false)));
        }
    }

    private void DrawCast(World world, PlayerState player, ActorRig rig, FishingCast cast, float dt) {
        float now = world.Time;
        if (lastCast is not FishingCast last || last.StartedAt != cast.StartedAt || last.At != cast.At || last.Rod != cast.Rod) {
            releasePoint = null;
            castClock.Set(now, now);
        }
        lastCast = cast;
        float time = world.Remote ? castClock.Follow(now, now, dt) : now;
        float age = Math.Max(0, time - cast.StartedAt);
        var delta = cast.At - player.Pos;
        var forward = delta.LengthSquared() > .0001f ? new Vector3(delta.X, 0, delta.Y).Normalized() : rig.Root.GlobalBasis.Z;
        bool fighting = cast.Stage == FishingStage.Fighting;
        bool throwing = age < Landed && cast.Stage is FishingStage.OpenWater or FishingStage.Waiting;
        float pitch = throwing ? CastPitch(age) : fighting ? MathF.Atan(.48f + .2f * MathF.Sin(time * 22)) : RestPitch;
        var grip = rig.Root.ToGlobal(rig.Fist(false));
        var restingGrip = grip;
        if (rod.Visible && throwing && age > 0 && age < HandSettled) {
            rig.ReachFishingGrip(grip + GripOffset(forward, age));
            grip = rig.Root.ToGlobal(rig.Fist(false));
        }
        var direction = Direction(forward, pitch);
        var right = Vector3.Up.Cross(forward).Normalized();
        rod.GlobalTransform = new Transform3D(new Basis(right, direction.Cross(right), direction), grip);
        var tip = grip + direction * FishingRodShape.Length;

        var at = fighting ? cast.At + delta.Normalized().Rotated(Mathf.Pi / 2) * (.24f * MathF.Sin(time * 22)) : cast.At;
        float level = cast.Water == FishingWater.Sea ? Beach.LevelAtTide(world.Beach.Tide) + LakeAppearance.SeaHeight(at) - Terrain.LakeLevel : Terrain.LakeLevel;
        float bob = cast.Stage == FishingStage.Bite ? .1f - .14f * MathF.Abs(MathF.Sin(time * 17)) : .14f + .025f * MathF.Sin(time * 5);
        var contact = new Vector3(at.X, level + WaterContact, at.Y);
        var end = contact + Vector3.Up * Mathf.Lerp(0, bob - WaterContact, Mathf.SmoothStep(0, .22f, age - Landed));
        if (throwing) {
            if (age < Release) end = tip - Vector3.Up * Hang;
            else {
                // Freeze the release point so a step or a rocking boat cannot drag the lure sideways in flight.
                releasePoint ??= restingGrip + GripOffset(forward, Release) + Direction(forward, CastPitch(Release)) * FishingRodShape.Length - Vector3.Up * Hang;
                var from = releasePoint.Value;
                float progress = (age - Release) / (Landed - Release);
                float lift = Mathf.Clamp(from.DistanceTo(contact) * .20f, .38f, 1.45f);
                end = from.Lerp(contact, progress) + Vector3.Up * (4 * lift * progress * (1 - progress));
            }
        }
        floatBody.GlobalPosition = end;
        worm.Visible = throwing && cast.Lure == FishingRod.Worm;
        firebug.Visible = throwing && cast.Lure == Firebugs.Item;
        if (line.Visible) DrawLine(tip, end);
    }

    private void DrawLine(Vector3 tip, Vector3 end) {
        var span = end - tip;
        float length = span.Length();
        if (length < .001f) { line.Hide(); return; }
        var up = MathF.Abs(span.Y / length) > .98f ? Vector3.Right : Vector3.Up;
        line.GlobalTransform = new Transform3D(Basis.LookingAt(span, up).ScaledLocal(new(1, 1, length)), (tip + end) / 2);
    }

    private static Vector3 Direction(Vector3 forward, float pitch) => forward * MathF.Cos(pitch) + Vector3.Up * MathF.Sin(pitch);

    private static float CastPitch(float age) => age < WindUp
        ? Mathf.Lerp(RestPitch, LiftedPitch, Mathf.SmoothStep(0, WindUp, age))
        : age < FollowThrough
            ? Mathf.Lerp(LiftedPitch, ForwardPitch, Mathf.SmoothStep(WindUp, FollowThrough, age))
            : Mathf.Lerp(ForwardPitch, RestPitch, Mathf.SmoothStep(FollowThrough, HandSettled, age));

    private static Vector3 GripOffset(Vector3 forward, float age) {
        float lift = Mathf.SmoothStep(0, WindUp, age) * (1 - Mathf.SmoothStep(Release, HandSettled, age));
        float drive = Mathf.SmoothStep(WindUp, FollowThrough, age) * (1 - Mathf.SmoothStep(FollowThrough, HandSettled, age));
        return Vector3.Up * (.26f * lift + .10f * drive) + forward * (.22f * drive);
    }
}
