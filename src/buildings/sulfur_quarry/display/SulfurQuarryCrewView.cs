using Godot;

namespace ChopChopMeow;

/// <summary>Follows the piece from the broken seam, into the miner's hands and down into the Sulfur bin.</summary>
internal sealed class SulfurQuarryCrewView {
    private const float Grasp = .33f, Release = .79f;
    private readonly ActorRig rig;
    private readonly MeshInstance3D fragment;

    internal SulfurQuarryCrewView(ActorRig rig) {
        this.rig = rig;
        fragment = ModelKit.Add(rig.Root, SulfurDepositProp.Piece, SulfurDepositProp.Sulfur, Vector3.Zero);
        fragment.Scale = Vector3.One * .64f;
        fragment.Hide();
    }

    internal void Collect(World world, Thing quarry, ActorState state, float phase) {
        var origin = WorldView.To3(state.Position, world.WalkingHeight(state.Position));
        rig.Root.Transform = new Transform3D(new Basis(Vector3.Up, state.Yaw), origin);
        var inverse = rig.Root.Transform.AffineInverse();
        var at = SulfurQuarry.Fragment(quarry, state.Position);
        var start = inverse * WorldView.To3(at, world.WalkingHeight(at) + SulfurQuarry.FragmentHeight);
        var bin = quarry.ToWorld(SulfurQuarry.Bin);
        var end = inverse * WorldView.To3(bin, world.WalkingHeight(quarry.Pos) + SulfurQuarry.BinHeight);
        var pose = ActorAnimation.LiftRock(Mathf.Clamp(phase / Release, 0, 1), start, Grasp / Release);
        rig.Show(state.AtWork(pose), null, false);
        var grip = (rig.Fist(true) + rig.Fist(false)) * .5f;
        float air = Mathf.Clamp((phase - Release) / (1 - Release), 0, 1);
        fragment.Position = phase < Grasp ? start : grip.Lerp(end, air) + Vector3.Up * (.44f * air * (1 - air));
        fragment.Rotation = new Vector3(air * 3, air * 2, 0);
        fragment.Show();
    }

    internal void Hide() {
        if (fragment.Visible) fragment.Hide();
    }
}
