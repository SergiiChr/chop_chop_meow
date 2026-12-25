using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Keeps the net on the rider's fist, through the cast and back into the boat.</summary>
internal sealed class FishNetHandlingView {
    private const float WindUp = .22f, Release = .39f, FollowThrough = .53f;
    private const float ReachLine = .30f, FirstPull = .55f, ReachAgain = .78f, LandCatch = 1.18f;
    private static readonly Vector3 Loop = Vector3.Down * .047f;
    private readonly Node3D folded, floatBody, fish;
    private readonly FishNetMesh mesh = new();
    private readonly MeshInstance3D cap, line;
    private FishNetHandling? last;
    private Vector3? releasePoint;
    private bool left;

    internal FishNetHandlingView(Node3D parent) {
        folded = FishNetShape.Folded(detailed: false);
        floatBody = new Node3D();
        parent.AddChild(folded);
        parent.AddChild(mesh.Root);
        parent.AddChild(floatBody);
        cap = FishNetShape.Float(floatBody);
        fish = FishingGoodsShape.Fish();
        mesh.Root.AddChild(fish);
        fish.Scale = Vector3.One * .80f;
        line = Box(parent, new(.019f, .019f, 1), Vector3.Zero, Mat("d7c29a"));
        line.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        Hide();
    }

    internal static void Warm(Node3D parent) {
        var view = new FishNetHandlingView(parent);
        view.folded.Show();
        view.mesh.Root.Show();
        view.floatBody.Show();
        view.fish.Show();
        view.line.Show();
    }

    internal void Hide() {
        folded.Hide();
        mesh.Root.Hide();
        floatBody.Hide();
        line.Hide();
        last = null;
    }

    internal static float HandsFree(FishNetHandling handling, float time) {
        float age = handling.Age(time);
        float settle = handling.Collecting ? LandCatch : FollowThrough;
        float end = handling.Collecting ? FishNetHandling.EndsCollectionAt : FishNetHandling.LandsAt;
        return Mathf.SmoothStep(0, .16f, age) * (1 - Mathf.SmoothStep(settle, end, age));
    }

    internal void Show(ActorRig rig, Pose seated, Vector3 restLeft, Vector3 restRight, FishNetHandling handling, Vector3 water, float time) {
        var root = rig.Root.GlobalTransform;
        var toward = (root.AffineInverse() * water) with { Y = 0 };
        if (last != handling) {
            left = toward.X >= 0;
            releasePoint = null;
            last = handling;
        }
        float age = handling.Age(time);
        float side = left ? BodySide.Left : BodySide.Right;
        float aim = Mathf.Clamp(toward.Normalized().Z, -.45f, 1);
        var restLead = left ? restLeft : restRight;
        var restOther = left ? restRight : restLeft;

        var pose = handling.Collecting ? HaulPose(age, side, aim) : ThrowPose(age, side, aim);
        float blend = HandsFree(handling, time);
        var lead = restLead.Lerp(root * pose.Lead, blend);
        var other = restOther.Lerp(root * pose.Other, blend);
        BoatModel.ShowHands(rig, seated with { Lean = seated.Lean + pose.Lean * blend, Twist = seated.Twist + pose.Turn * blend },
            root, left ? lead : other, left ? other : lead);
        var grip = rig.Root.ToGlobal(rig.Fist(left));
        var helpingGrip = rig.Root.ToGlobal(rig.Fist(!left));
        if (handling.Collecting) DrawCollection(root, water, grip, helpingGrip, age);
        else DrawThrow(root, water, grip, ThrowPose(Release, side, aim).Lead, age, side);
    }

    private readonly record struct HandlingPose(Vector3 Lead, Vector3 Other, float Lean, float Turn);

    private static HandlingPose ThrowPose(float age, float side, float aim) {
        float wind = Mathf.SmoothStep(0, WindUp, age);
        float cast = Mathf.SmoothStep(WindUp, Release, age);
        float finish = Mathf.SmoothStep(Release, FollowThrough, age);
        var lead = new Vector3(side * .21f, .52f, .27f)
            .Lerp(new Vector3(side * .31f, .91f, .05f - .24f * aim), wind)
            .Lerp(new Vector3(side * (.44f - .12f * aim), .81f, .08f + .36f * aim), cast)
            .Lerp(new Vector3(side * (.36f - .07f * aim), .55f, .13f + .32f * aim), finish);
        var other = new Vector3(-side * .18f, .49f, .31f)
            .Lerp(new Vector3(side * .04f, .70f, .05f), wind)
            .Lerp(new Vector3(-side * .22f, .60f, .34f), cast);
        return new(lead, other, -12 * wind + 26 * cast - 10 * finish, side * (28 * wind - 57 * cast + 13 * finish));
    }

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

    private void DrawThrow(Transform3D root, Vector3 water, Vector3 grip, Vector3 intendedRelease, float age, float side) {
        bool airborne = age >= Release;
        folded.Visible = !airborne;
        mesh.Root.Visible = airborne;
        floatBody.Visible = airborne;
        fish.Hide();
        line.Hide();
        if (!airborne) {
            releasePoint = grip;
            float wind = Mathf.SmoothStep(0, WindUp, age) - Mathf.SmoothStep(WindUp, Release, age);
            PlaceFolded(grip, root.Basis * new Basis(Vector3.Back, side * .36f * wind), 1);
            return;
        }
        cap.MaterialOverride = FishNetShape.Filling;
        releasePoint ??= root * intendedRelease;
        var from = releasePoint.Value;
        float progress = (age - Release) / (FishNetHandling.LandsAt - Release);
        var travel = (water - from) with { Y = 0 };
        float distance = travel.Length();
        float loft = Mathf.Clamp(distance * .34f, .35f, 1.14f);
        float arc = 4 * progress * (1 - progress);
        var center = from.Lerp(water, progress) + Vector3.Up * (loft * arc);
        float yaw = TravelYaw(travel, root);
        mesh.Root.GlobalTransform = new Transform3D(new Basis(Vector3.Up, yaw + side * .36f * progress), center);
        mesh.Cast(progress, FishNetMesh.RadiusAt(distance));
        var floatTilt = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, -.55f * arc);
        floatBody.GlobalTransform = new Transform3D(floatTilt.ScaledLocal(Vector3.One * Mathf.Lerp(.37f, 1, progress)), center);
    }

    private void DrawCollection(Transform3D root, Vector3 water, Vector3 grip, Vector3 helpingGrip, float age) {
        float pull = .34f * Mathf.SmoothStep(ReachLine, FirstPull, age) + .18f * Mathf.SmoothStep(FirstPull, ReachAgain, age)
            + .48f * Mathf.SmoothStep(ReachAgain, LandCatch, age);
        float lift = Mathf.SmoothStep(FirstPull, LandCatch, age);
        float pack = Mathf.SmoothStep(1.28f, FishNetHandling.EndsCollectionAt, age);
        var end = water.Lerp(grip with { Y = water.Y }, pull);
        end.Y = Mathf.Lerp(water.Y, grip.Y, lift) + .33f * Mathf.Sin(Mathf.Pi * lift);
        var hold = new Basis(Vector3.Up, TravelYaw(grip - water, root));
        cap.MaterialOverride = FishNetShape.Ready;
        floatBody.Visible = pack < 1;
        floatBody.GlobalTransform = new Transform3D(hold.ScaledLocal(Vector3.One * Mathf.Lerp(1, .34f, lift) * (1 - .8f * pack)), end);
        folded.Hide();
        mesh.Root.Visible = lift > 0;
        if (mesh.Root.Visible) {
            float gather = Mathf.SmoothStep(FirstPull, LandCatch - .12f, age);
            float sway = Mathf.Sin(Mathf.Pi * gather);
            mesh.Root.GlobalTransform = new Transform3D(hold.ScaledLocal(Vector3.One * (1 - .90f * pack)), end);
            mesh.Haul(gather, sway);
            fish.Visible = lift > .49f;
            fish.Position = new(.06f + .12f * sway, -.29f, -.10f - .22f * sway);
            fish.Rotation = new(.19f * sway, 0, .34f * sway);
        }
        float handOver = Mathf.SmoothStep(FirstPull, FirstPull + .12f, age) - Mathf.SmoothStep(ReachAgain, ReachAgain + .12f, age);
        DrawLine(grip.Lerp(helpingGrip, handOver), end + Vector3.Up * .09f);
    }

    private static float TravelYaw(Vector3 travel, Transform3D root) => travel.X * travel.X + travel.Z * travel.Z > .0001f
        ? Mathf.Atan2(travel.X, travel.Z) : root.Basis.GetEuler().Y;

    private void PlaceFolded(Vector3 anchor, Basis rotation, float size) {
        var basis = rotation.ScaledLocal(Vector3.One * size);
        folded.GlobalTransform = new Transform3D(basis, anchor - basis * Loop);
    }

    private void DrawLine(Vector3 grip, Vector3 end) {
        var span = end - grip;
        float length = span.Length();
        line.Visible = length > .04f;
        if (!line.Visible) return;
        var up = Mathf.Abs(span.Y / length) > .98f ? Vector3.Right : Vector3.Up;
        line.GlobalTransform = new Transform3D(Basis.LookingAt(span, up).ScaledLocal(new(1, 1, length)), (grip + end) / 2);
    }
}
