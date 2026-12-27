using Godot;

namespace ChopChopMeow;

/// <summary>Follows the Sulfur from the seam into the worker's hands and down onto the pallet.</summary>
internal sealed class SulfurQuarryCrewView {
    private const float Grasp = .33f, Release = .63f;
    private readonly ActorRig rig;
    private readonly MeshInstance3D fragment;

    internal SulfurQuarryCrewView(ActorRig rig) {
        this.rig = rig;
        fragment = ModelKit.Add(rig.Root, SulfurDepositProp.Piece, SulfurDepositProp.Sulfur, Vector3.Zero);
        fragment.Hide();
    }

    internal void Collect(World world, Thing quarry, ActorState state, float phase) {
        var inverse = AtGround(world, state);
        var at = SulfurQuarry.Fragment(quarry, state.Position);
        var start = inverse * WorldView.To3(at, world.WalkingHeight(at) + SulfurQuarry.FragmentHeight);
        rig.Show(state.AtWork(ActorAnimation.LiftRock(phase, start, Grasp)), null, false);
        Show(phase < Grasp ? start : Grip(), .77f);
    }

    internal void Drop(World world, Thing quarry, ActorState state, float phase) {
        var inverse = AtGround(world, state);
        var pallet = quarry.ToWorld(SulfurQuarry.Pallet);
        var near = pallet.MoveToward(state.Position, .25f);
        var end = inverse * WorldView.To3(near, world.WalkingHeight(pallet) + PileShape.PalletTop + .17f);
        rig.Show(state.AtWork(ActorAnimation.LiftRock(phase, end, Release)), null, false);
        float fall = Mathf.SmoothStep(Release, .93f, phase);
        Show(Grip().Lerp(end, fall), .77f);
    }

    internal void Carry(int load) {
        if (load > 0) {
            // The ordinary carrying pose already holds the crate at the right height.
            Show(Grip() + new Vector3(0, .19f, .12f), .9f);
        } else {
            rig.HideCrate();
            Show(Grip(), .77f);
        }
    }

    private Transform3D AtGround(World world, ActorState state) {
        var origin = WorldView.To3(state.Position, world.WalkingHeight(state.Position));
        rig.Root.Transform = new Transform3D(new Basis(Vector3.Up, state.Yaw), origin);
        return rig.Root.Transform.AffineInverse();
    }

    private Vector3 Grip() => (rig.Fist(true) + rig.Fist(false)) * .5f + Vector3.Up * .04f;

    private void Show(Vector3 at, float scale) {
        fragment.Position = at;
        fragment.Scale = Vector3.One * scale;
        fragment.Show();
    }

    internal void Hide() {
        if (fragment.Visible) fragment.Hide();
    }
}
