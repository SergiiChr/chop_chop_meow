using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Draws the net with the caster's hands, through the cast and back into the boat.</summary>
internal sealed class FishNetHandlingView {
    private const float DrawOut = .12f;
    private const float ReachLine = .30f, FirstPull = .55f, ReachAgain = .78f, LandCatch = 1.18f;
    private static readonly Vector3 Loop = Vector3.Down * .047f;
    private readonly Node3D folded, floatBody, fish;
    private readonly FishNetMesh mesh = new();
    private readonly MeshInstance3D band, line, castLine;
    private FishNetHandling? last;
    private Vector3? releasePoint;
    private Vector3 releasedRim, rimMomentum;
    private float releasedWidth, releaseSampleAt, castBearing;
    private bool left;
    internal readonly record struct CastFlight(FishNetMesh Mesh, float Radius, float LandingYaw);
    internal CastFlight? Flight { get; private set; }

    internal FishNetHandlingView(Node3D parent) {
        folded = FishNetShape.Folded(detailed: false);
        floatBody = new Node3D();
        parent.AddChild(folded);
        parent.AddChild(mesh.Root);
        parent.AddChild(floatBody);
        band = FishNetShape.Float(floatBody);
        fish = FishingGoodsShape.Fish();
        mesh.Root.AddChild(fish);
        fish.Scale = Vector3.One * .80f;
        line = Box(parent, new(.019f, .019f, 1), Vector3.Zero, Mat("d7c29a"));
        castLine = Box(parent, new(.012f, .012f, 1), Vector3.Zero, Mat("d7c29a"));
        line.CastShadow = castLine.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        Hide();
    }

    internal static void Warm(Node3D parent) {
        var view = new FishNetHandlingView(parent);
        view.folded.Show();
        view.mesh.Root.Show();
        view.floatBody.Show();
        view.fish.Show();
        view.line.Show();
        view.castLine.Show();
    }

    internal void Hide() {
        folded.Hide();
        mesh.Root.Hide();
        floatBody.Hide();
        line.Hide();
        castLine.Hide();
        Flight = null;
        last = null;
    }

    internal static float HandsFree(FishNetHandling handling, float time) {
        float age = handling.Age(time);
        float settle = handling.Collecting ? LandCatch : FishNetCastPose.Settle;
        float end = handling.Collecting ? FishNetHandling.EndsCollectionAt : FishNetHandling.LandsAt;
        return Mathf.SmoothStep(0, .16f, age) * (1 - Mathf.SmoothStep(settle, end, age));
    }

    internal void Show(ActorRig rig, Pose seated, Vector3 restLeft, Vector3 restRight, float atOars, FishNetHandling handling, Transform3D floating, float time) {
        Flight = null;
        var root = rig.Root.GlobalTransform;
        var water = floating.Origin;
        var toward = (root.AffineInverse() * water) with { Y = 0 };
        if (last != handling) {
            left = toward.X >= 0;
            castBearing = Mathf.Atan2(toward.X, toward.Z);
            releasePoint = null;
            rimMomentum = Vector3.Zero;
            last = handling;
        }
        float age = handling.Age(time);
        var restLead = left ? restLeft : restRight;
        var restOther = left ? restRight : restLeft;
        float side = left ? BodySide.Left : BodySide.Right;
        if (!handling.Collecting) {
            FishNetCastPose.Show(rig, root, seated, restLead, restOther, left, atOars, castBearing, age);
            DrawThrow(root, floating, rig.Root.ToGlobal(rig.Fist(left)), rig.Root.ToGlobal(rig.Fist(!left)), age, side);
            return;
        }

        var pose = HaulPose(age, side, Mathf.Clamp(toward.Normalized().Z, -.45f, 1));
        float blend = HandsFree(handling, time);
        var lead = restLead.Lerp(root * pose.Lead, blend);
        var other = restOther.Lerp(root * pose.Other, blend);
        BoatModel.ShowHands(rig, seated with { Lean = seated.Lean + pose.Lean * blend, Twist = seated.Twist + pose.Turn * blend },
            root, left ? lead : other, left ? other : lead);
        var grip = rig.Root.ToGlobal(rig.Fist(left));
        var helpingGrip = rig.Root.ToGlobal(rig.Fist(!left));
        DrawCollection(root, floating, grip, helpingGrip, age, handling.Caught);
    }

    private readonly record struct HandlingPose(Vector3 Lead, Vector3 Other, float Lean, float Turn);

    private static HandlingPose HaulPose(float age, float side, float aim) {
        float reach = Mathf.SmoothStep(0, ReachLine, age);
        float pull = Mathf.SmoothStep(ReachLine, FirstPull, age);
        float swap = Mathf.SmoothStep(FirstPull, ReachAgain, age);
        float lift = Mathf.SmoothStep(ReachAgain, LandCatch, age);
        var far = new Vector3(side * (.46f - .14f * aim), .51f, .18f + .27f * aim);
        var near = new Vector3(side * .16f, .73f, .18f);
        var lead = near.Lerp(far, reach).Lerp(near, pull).Lerp(far with { Y = .62f }, swap)
            .Lerp(new Vector3(side * .18f, .79f, .27f), lift);
        var other = new Vector3(-side * .18f, .48f, .26f).Lerp(far with { X = side * .13f, Y = .57f }, pull)
            .Lerp(new Vector3(-side * .13f, .72f, .25f), swap);
        return new(lead, other, 24 * reach - 23 * pull + 12 * swap - 24 * lift, side * (-19 * reach + 10 * pull - 8 * swap + 11 * lift));
    }

    private void DrawThrow(Transform3D seat, Transform3D floating, Vector3 rimGrip, Vector3 lineGrip, float age, float side) {
        var water = floating.Origin;
        bool airborne = age >= FishNetCastPose.Release;
        folded.Visible = age < DrawOut;
        mesh.Root.Visible = !folded.Visible;
        floatBody.Visible = airborne;
        fish.Hide();
        if (!airborne) {
            line.Hide();
            castLine.Hide();
            if (folded.Visible) {
                PlaceFolded(lineGrip, seat.Basis, 1);
                return;
            }
            var aim = new Basis(Vector3.Up, TravelYaw(water - lineGrip, seat));
            float rimFree = Mathf.SmoothStep(FishNetCastPose.RimRelease, FishNetCastPose.Release, age);
            var rim = rimGrip + aim * new Vector3(side * .25f, -.05f, .69f) * rimFree;
            var rimOffset = aim.Inverse() * (rim - lineGrip);
            float elapsed = age - releaseSampleAt;
            if (releasePoint.HasValue && elapsed > .0001f) {
                float flight = FishNetHandling.LandsAt - FishNetCastPose.Release;
                var carry = ((rimOffset - releasedRim) * (flight / elapsed)).LimitLength(1.35f);
                rimMomentum = rimMomentum.Lerp(carry, .64f);
            }
            releaseSampleAt = age;
            releasePoint = lineGrip;
            releasedRim = rimOffset;
            releasedWidth = Mathf.Lerp(.07f, .60f, Mathf.SmoothStep(.22f, FishNetCastPose.Release, age));
            mesh.Root.GlobalTransform = new Transform3D(aim, lineGrip);
            mesh.Cast(0, 0, releasedRim, releasedWidth);
            return;
        }

        band.MaterialOverride = FishNetShape.Filling;
        if (releasePoint == null) {
            // A window that first sees the cast in flight still starts the cloth in its stretched pose.
            releasePoint = lineGrip;
            releasedRim = new(side * .30f, -.32f, .84f);
            releasedWidth = .60f;
            rimMomentum = new(side * .28f, -.03f, .87f);
        }
        var from = releasePoint.Value;
        float progress = (age - FishNetCastPose.Release) / (FishNetHandling.LandsAt - FishNetCastPose.Release);
        var travel = (water - from) with { Y = 0 };
        float distance = travel.Length();
        float loft = Mathf.Clamp(distance * .19f, .17f, .62f);
        float arc = 4 * progress * (1 - progress);
        float yaw = TravelYaw(travel, seat);
        var lateral = new Basis(Vector3.Up, yaw).X;
        var center = from.Lerp(water, progress) + (Vector3.Up * loft + lateral * (.22f * side)) * arc;
        mesh.Root.GlobalTransform = new Transform3D(new Basis(Vector3.Up, yaw + side * .36f * progress), center);
        float radius = FishNetMesh.RadiusAt(distance);
        mesh.Cast(progress, radius, releasedRim, releasedWidth, rimMomentum);
        Flight = new CastFlight(mesh, radius, yaw + side * .36f);
        var floatTilt = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Back, side * .64f * arc);
        var settle = Mathf.SmoothStep(.56f, 1, progress);
        floatBody.GlobalTransform = new Transform3D(floatTilt.Slerp(floating.Basis, settle), center);
        var slack = lineGrip.Lerp(center, .55f) + Vector3.Down * (.14f * arc);
        DrawLine(line, lineGrip, slack);
        DrawLine(castLine, slack, floatBody.ToGlobal(FishNetShape.FloatTie));
    }

    private void DrawCollection(Transform3D root, Transform3D floating, Vector3 grip, Vector3 helpingGrip, float age, int caught) {
        castLine.Hide();
        var water = floating.Origin;
        float pull = .34f * Mathf.SmoothStep(ReachLine, FirstPull, age) + .18f * Mathf.SmoothStep(FirstPull, ReachAgain, age)
            + .48f * Mathf.SmoothStep(ReachAgain, LandCatch, age);
        float lift = Mathf.SmoothStep(FirstPull, LandCatch, age);
        float pack = Mathf.SmoothStep(1.28f, FishNetHandling.EndsCollectionAt, age);
        var end = water.Lerp(grip with { Y = water.Y }, pull);
        end.Y = Mathf.Lerp(water.Y, grip.Y, lift) + .33f * Mathf.Sin(Mathf.Pi * lift);
        var hold = new Basis(Vector3.Up, TravelYaw(grip - water, root));
        band.MaterialOverride = caught == FishNets.CatchSize ? FishNetShape.Ready : FishNetShape.Filling;
        floatBody.Visible = pack < 1;
        var lifted = hold * new Basis(Vector3.Back, .48f * Mathf.Sin(Mathf.Pi * lift));
        floatBody.GlobalTransform = new Transform3D(floating.Basis.Slerp(lifted, lift).ScaledLocal(Vector3.One * (1 - .8f * pack)), end);
        folded.Hide();
        mesh.Root.Visible = lift > 0;
        if (mesh.Root.Visible) {
            float gather = Mathf.SmoothStep(FirstPull, LandCatch - .12f, age);
            float sway = Mathf.Sin(Mathf.Pi * gather);
            mesh.Root.GlobalTransform = new Transform3D(hold.ScaledLocal(Vector3.One * (1 - .90f * pack)), end);
            mesh.Haul(gather, sway);
            fish.Visible = caught > 0 && lift > .49f;
            fish.Position = new(.06f + .12f * sway, -.29f, -.10f - .22f * sway);
            fish.Rotation = new(.19f * sway, 0, .34f * sway);
        }
        float handOver = Mathf.SmoothStep(FirstPull, FirstPull + .12f, age) - Mathf.SmoothStep(ReachAgain, ReachAgain + .12f, age);
        DrawLine(line, grip.Lerp(helpingGrip, handOver), floatBody.ToGlobal(FishNetShape.FloatTie));
    }

    private static float TravelYaw(Vector3 travel, Transform3D root) => travel.X * travel.X + travel.Z * travel.Z > .0001f
        ? Mathf.Atan2(travel.X, travel.Z) : root.Basis.GetEuler().Y;

    private void PlaceFolded(Vector3 anchor, Basis rotation, float size) {
        var basis = rotation.ScaledLocal(Vector3.One * size);
        folded.GlobalTransform = new Transform3D(basis, anchor - basis * Loop);
    }

    private static void DrawLine(MeshInstance3D line, Vector3 grip, Vector3 end) {
        var span = end - grip;
        float length = span.Length();
        line.Visible = length > .04f;
        if (!line.Visible) return;
        var up = Mathf.Abs(span.Y / length) > .98f ? Vector3.Right : Vector3.Up;
        line.GlobalTransform = new Transform3D(Basis.LookingAt(span, up).ScaledLocal(new(1, 1, length)), (grip + end) / 2);
    }
}
