using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Shows casting, the line in the water and reeling a fish into hand.</summary>
internal sealed class FishingRodView {
    private const float WindUp = .16f, Release = .25f, FollowThrough = .36f, HandSettled = .54f, Landed = .82f;
    private const float RestPitch = .337f, LiftedPitch = 1.69f, ForwardPitch = .13f;
    private const float Hang = .20f, WaterContact = .035f;
    private readonly Node3D rod, crank, floatBody, worm, firebug, fish;
    private readonly MeshInstance3D line;
    private FishingCast? lastCast;
    private Vector3? releasePoint;

    internal FishingRodView(Node3D parent) {
        rod = FishingRodShape.Build(out crank);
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
        fish = FishingGoodsShape.Fish();
        floatBody.AddChild(fish);
        line = Box(parent, new(.012f, .012f, 1), Vector3.Zero, Mat("ded4a4"));
        rod.Hide(); floatBody.Hide(); line.Hide(); worm.Hide(); firebug.Hide(); fish.Hide();
        line.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    internal static void Warm(Node3D parent) {
        var view = new FishingRodView(parent);
        view.rod.Show(); view.floatBody.Show(); view.line.Show(); view.worm.Show(); view.firebug.Show(); view.fish.Show();
    }

    internal static bool HoldsRod(PlayerState player, string? selected) => player.FishingCast.HasValue
        || selected != null && FishingRod.Is(selected) && player.Backpack[selected] > 0;

    internal static Vector2? TargetOnFoot(PlayerState player) => player.FishingCast is { Boat: 0 } cast ? cast.At
        : player.FishingCatch is { Boat: 0 } caught ? caught.At : null;

    internal void Sync(World world, PlayerState player, string? selected, ActorRig rig, bool usingOars = false) {
        bool outside = rig.Root.Visible && player.CaveFloor == null && player.RespawnIn <= 0 && !player.Mauled && !player.IceFall.HasValue
            && player.SleepingAt == 0 && player.BoatStep == BoatStep.None && player.HeavyCarryId == 0 && world.Rescue.PatientOf(player) == null && !player.BoarHit.HasValue;
        var cast = outside ? player.FishingCast : null;
        rod.Visible = outside && !usingOars && HoldsRod(player, selected);
        if (rod.Visible && cast == null && player.FishingCatch is FishingCatch caught && caught.Rod == selected
            && caught.Boat == player.BoatId && DrawCatch(world, player, rig, caught)) {
            lastCast = null;
            return;
        }
        floatBody.Visible = cast.HasValue;
        line.Visible = rod.Visible && floatBody.Visible;
        fish.Hide();
        if (crank.Rotation.X != 0) crank.Rotation = Vector3.Zero;
        if (cast is FishingCast water) {
            DrawCast(world, player, rig, water);
            return;
        }
        lastCast = null;
        if (rod.Visible) {
            var ahead = rig.Root.GlobalBasis.Z + Vector3.Up * .4f;
            rod.GlobalTransform = new Transform3D(Basis.LookingAt(ahead, Vector3.Up, useModelFront: true), rig.Root.ToGlobal(rig.Fist(false)));
        }
    }

    private void DrawCast(World world, PlayerState player, ActorRig rig, FishingCast cast) {
        if (lastCast is not FishingCast last || last.StartedAt != cast.StartedAt || last.At != cast.At || last.Rod != cast.Rod)
            releasePoint = null;
        lastCast = cast;
        float time = world.Time;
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
        var tip = PoseRod(forward, direction, grip);

        bool throughIce = cast.Water == FishingWater.Lake && world.LakeIce.Frozen;
        var at = fighting && !throughIce ? cast.At + delta.Normalized().Rotated(Mathf.Pi / 2) * (.24f * MathF.Sin(time * 22)) : cast.At;
        float level = WaterLevel(world, cast.Water, at);
        float bob = cast.Stage == FishingStage.Bite ? BiteBob(time) : .14f + .025f * MathF.Sin(time * 5);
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

    private bool DrawCatch(World world, PlayerState player, ActorRig rig, FishingCatch caught) {
        float age = Math.Max(0, world.Time - caught.StartedAt);
        if (age >= FishingCatch.Seconds) return false;

        var delta = caught.At - player.Pos;
        var forward = delta.LengthSquared() > .0001f ? new Vector3(delta.X, 0, delta.Y).Normalized() : rig.Root.GlobalBasis.Z;
        float lift = Mathf.SmoothStep(0, .28f, age) * (1 - Mathf.SmoothStep(.99f, FishingCatch.Seconds, age));
        var relaxed = rig.Root.ToGlobal(rig.Fist(false));
        rig.ReachFishingGrip(relaxed + (Vector3.Up * .29f + forward * .16f) * lift);
        var grip = rig.Root.ToGlobal(rig.Fist(false));
        var tip = PoseRod(forward, Direction(forward, Mathf.Lerp(RestPitch, .91f, lift)), grip);

        float winding = Mathf.SmoothStep(.12f, .92f, age);
        crank.Rotation = Vector3.Right * (winding * 3 * Mathf.Tau);
        float handOnReel = Mathf.SmoothStep(0, .16f, age) * (1 - Mathf.SmoothStep(.83f, 1.10f, age));
        if (handOnReel > 0 && !player.TorchLit && player.LanternInHand == 0)
            rig.ReachFishingGrip(rig.Root.ToGlobal(rig.Fist(true)).Lerp(crank.ToGlobal(FishingRodShape.ReelGrip), handOnReel), left: true);

        float level = WaterLevel(world, caught.Water, caught.At);
        var water = new Vector3(caught.X, level + BiteBob(caught.StartedAt), caught.Y);
        var lifted = tip - Vector3.Up * .42f;
        bool throughIce = caught.Water == FishingWater.Lake && world.LakeIce.Frozen;
        var end = water.Lerp(lifted with { Y = water.Y }, Mathf.SmoothStep(throughIce ? .58f : 0, .88f, age));
        end.Y = Mathf.Lerp(water.Y, lifted.Y, throughIce ? Mathf.SmoothStep(.12f, .57f, age) : Mathf.SmoothStep(.38f, .98f, age));
        end = end.Lerp(grip + forward * .08f, Mathf.SmoothStep(1.05f, FishingCatch.Seconds, age));
        floatBody.GlobalPosition = end;
        floatBody.Show(); line.Show(); worm.Hide(); firebug.Hide();
        DrawLine(tip, end);

        // The mouth stays on the hook as the fish twists, then disappears against the player's hand.
        var turn = new Basis(Vector3.Up, MathF.Atan2(forward.X, forward.Z) + .42f * MathF.Sin(age * 28));
        var hang = new Basis(Vector3.Back, -Mathf.Pi / 2 + .21f * MathF.Sin(age * 39));
        var body = (turn * hang).ScaledLocal(Vector3.One * .84f);
        fish.GlobalTransform = new Transform3D(body, end - Vector3.Up * .20f - body * FishingGoodsShape.FishMouth);
        fish.Show();
        return true;
    }

    private Vector3 PoseRod(Vector3 forward, Vector3 direction, Vector3 grip) {
        var right = Vector3.Up.Cross(forward).Normalized();
        rod.GlobalTransform = new Transform3D(new Basis(right, direction.Cross(right), direction), grip);
        return grip + direction * FishingRodShape.Length;
    }

    private static float WaterLevel(World world, FishingWater water, Vector2 at) => water == FishingWater.Sea
        ? Beach.LevelAtTide(world.Beach.Tide) + LakeAppearance.SeaHeight(at) - Terrain.LakeLevel : Terrain.LakeLevel;

    private static float BiteBob(float seconds) => .1f - .14f * MathF.Abs(MathF.Sin(seconds * 17));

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
