using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A cast roof beam on two steel posts. The footplates stay planted as the carriers press the posts upright.</summary>
internal sealed class SteelSupportFrame {
    private static readonly StandardMaterial3D Steel = Mat("8497a8", .55f, .65f, .22f, Surface.Metal);
    private static readonly StandardMaterial3D Edge = Mat("bfd2db", .46f, .58f, .26f, Surface.Metal);
    private static readonly StandardMaterial3D Pin = Mat("e6af54", .52f, .55f, .32f, Surface.Metal);
    private const float PinHeight = 1.22f;
    private readonly Node3D header;
    private readonly (Node3D Post, Node3D Pin)[] posts = new (Node3D, Node3D)[2];
    internal readonly Node3D Root;

    internal SteelSupportFrame(Node3D parent) {
        Root = parent;
        var load = SteelSupportFitting.Load;
        float height = MinePassage.Ceiling - load.Height;
        header = Pivot(parent, Vector3.Up * (height + load.Height / 2));
        HeavyCarryProp.BuildBeam(header, load, Steel);
        for (int i = 0; i < posts.Length; i++) {
            float x = (i == 0 ? -1 : 1) * SteelSupportFitting.PostAcross;
            var post = Pivot(parent, Vector3.Right * x);
            post.Name = i == 0 ? "LeftPost" : "RightPost";
            Box(post, new(.15f, height, .12f), Vector3.Up * (height / 2), Steel);
            for (int face = -1; face <= 1; face += 2)
                Box(post, new(.22f, height, .035f), new(0, height / 2, face * .075f), Edge);
            Box(post, new(.30f, .09f, .30f), new(0, .045f, 0), Steel);
            Box(post, new(.29f, .12f, .28f), new(0, height - .06f, 0), Steel);
            Box(post, new(.235f, .15f, .22f), new(0, PinHeight, 0), Steel);
            var pin = Cylinder(post, .056f, .056f, .10f, new(0, PinHeight, .09f), Pin, new(90, 0, 0), 6);
            posts[i] = (post, pin);
        }
    }

    internal static Vector3 PinAt(SteelSupportFitting fit, int side) =>
        WorldView.To3(fit.Post(side) - fit.Passage.Inward * (.14f + PinTravel(fit, side)), PinHeight);

    private static float PinTravel(SteelSupportFitting fit, int side) => (2 - fit.Strikes(side)) * .027f;

    internal static void Fit(ActorRig rig, ActorState state, SteelSupportFitting fit, int side, float height, float dip) {
        var press = ActorAnimation.FitTimber(TimberSupportFittingView.Press(fit.Brace));
        float hammer = fit.HammerTime(side);
        if (hammer >= 0) {
            HammerPin(rig, state, fit, side, hammer);
            return;
        }

        var lift = new Pose(Lean: Mathf.Lerp(11, -5, fit.Raise), Head: 8 - 30 * fit.Raise, Hips: .79f - dip + .065f * fit.Raise);
        float change = Mathf.SmoothStep(SteelSupportFitting.Seated, SteelSupportFitting.Seated + .19f, fit.Seconds);
        rig.Show(state.AtWork(Pose.Lerp(lift, press, change)), null, false);
        var spread = rig.Root.Basis.X * .09f;
        var hand = WorldView.To3(fit.Grip(side), height + Mathf.Lerp(.111f, -.15f, fit.Raise));
        var foot = WorldView.To3(fit.Post(side), rig.Root.Position.Y);
        var up = Vector3.Up.Rotated(WorldView.To3(fit.Passage.Right), TimberSupportFittingView.Tilt(fit.Brace));
        var near = foot - WorldView.To3(fit.Passage.Inward) * .10f;
        float grip = 1 - Mathf.SmoothStep(.86f, 1, fit.Brace);
        var into = rig.Root.Transform.AffineInverse();
        rig.ReachGrips(into * (hand.Lerp(near + up * 1.27f, change) + spread), into * (hand.Lerp(near + up * 1.13f, change) - spread), grip);
    }

    private static void HammerPin(ActorRig rig, ActorState state, SteelSupportFitting fit, int side, float hammer) {
        // Draw back from the post, accelerate into the pin and let the head rebound.
        float phase = Mathf.Min(hammer / SteelSupportFitting.HammerCycle, 1.84f) % 1;
        float stroke = Mathf.Clamp((phase - .23f) / .27f, 0, 1);
        float swing = phase < .5f ? Mathf.Lerp(.14f, 1, Mathf.SmoothStep(0, .23f, phase)) - stroke * stroke
            : .14f * Mathf.SmoothStep(.55f, .80f, phase);
        var body = ActorAnimation.FitTimber(1 - swing);
        rig.Show(state.AtWork(body), "steel_hammer", false);
        var across = WorldView.To3(fit.Passage.Right);
        var ahead = WorldView.To3(fit.Passage.Inward);
        var square = new Basis(-across, Vector3.Down, -ahead);
        var pin = PinAt(fit, side);
        var fist = pin - square * ActorRig.HammerFace + (Vector3.Up * .30f - rig.Root.Basis.Z * .24f - rig.Root.Basis.X * .15f) * swing;
        var brace = pin + Vector3.Up * .21f + rig.Root.Basis.X * .08f;
        var into = rig.Root.Transform.AffineInverse();
        rig.ReachGrips(into * brace, into * fist);
        rig.AimRightGrip(into.Basis * square.Rotated(across, .89f * swing));
    }

    internal void Show(bool installed, SteelSupportFitting? fitting, float fall) {
        // The carried model supplies the header until the last hammer stroke.
        Root.Visible = installed || fitting is { Seconds: >= SteelSupportFitting.Seated };
        if (!Root.Visible) return;
        Root.Rotation = Vector3.Right * (fall * 1.38f);
        header.Visible = installed;
        for (int i = 0; i < posts.Length; i++) {
            var (post, pin) = posts[i];
            post.Rotation = Vector3.Right * (fitting is { } fit ? TimberSupportFittingView.Tilt(fit.Brace) : 0);
            pin.Position = new(0, PinHeight, .09f + (fitting is { } work ? PinTravel(work, i == 0 ? -1 : 1) : 0));
        }
    }
}
