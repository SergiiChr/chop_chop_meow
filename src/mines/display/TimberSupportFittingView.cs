using Godot;

namespace ChopChopMeow;

/// <summary>Shows a player or miner levering a timber post upright while both hands hold it.</summary>
internal sealed class TimberSupportFittingView {
    private readonly ActorRig rig;
    private readonly MeshInstance3D post;

    internal TimberSupportFittingView(ActorRig rig) {
        this.rig = rig;
        post = MinePassageView.Post(rig.Root, Vector3.Zero);
        CaveMouthLight.Receive(post);
        post.Hide();
    }

    internal static Vector2 PostAt(MinePassage passage, int depth, Vector2 from) =>
        passage.At(depth - MineSupports.FrameSetback, passage.Across(from) < 0 ? -MinePassageView.PostAcross : MinePassageView.PostAcross);

    internal void Hide() => post.Hide();

    internal static float Tilt(float phase) => .24f * (1 - Mathf.SmoothStep(.22f, .88f, phase));
    internal static float Grip(float phase) => Mathf.SmoothStep(0, .22f, phase) * (1 - Mathf.SmoothStep(.88f, 1, phase));
    internal static float Press(float phase) => Mathf.SmoothStep(.05f, .34f, phase) * (1 - Mathf.SmoothStep(.64f, 1, phase));

    internal void Fit(ActorState state, MinePassage passage, Vector2 at, float seconds, CombatReactions.Reaction reaction) {
        float phase = seconds / MineSupports.FittingSeconds;
        float grip = Grip(phase);
        float press = Press(phase);
        float tip = Tilt(phase);
        var foot = WorldView.To3(at, state.Surface.Height);
        var toward = WorldView.To3((state.Position - at).Normalized());
        var hinge = Vector3.Up.Cross(toward);
        var tilt = new Basis(hinge, tip);
        var basis = tilt * new Basis(Vector3.Up, MineModel.Yaw(passage.Cliff.Face).Y);
        var up = basis.Y;
        rig.Show(reaction.Apply(state.AtWork(ActorAnimation.FitTimber(press)), state.Yaw, false), null, false);
        var near = foot + tilt * toward * (MinePassageView.PostWidth * .65f);
        var side = rig.Root.Basis.X.Normalized() * .09f;
        rig.HoldAtStation(near + up * 1.27f + side, near + up * 1.13f - side, grip);
        state.Surface.PlaceBoots(rig);
        post.GlobalTransform = new Transform3D(basis, foot + up * (MinePassageView.PostHeight * .5f));
        post.Show();
    }
}
