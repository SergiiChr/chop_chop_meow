namespace ChopChopMeow;

internal static class AutomatonHeavyCarryVisualSteps {
    internal static bool HandsMeetLoad(WorldView view, int actor, int load) {
        if (view.PropOf(actor) is not AutomatonProp { Shown: true } model
            || view.PropOf(load) is not HeavyCarryProp { Shown: true, Lift: >= .99f } cargo) return false;
        int side = model.Root.GlobalBasis.X.Dot(cargo.Root.GlobalBasis.X) < 0 ? -1 : 1;
        return model.LeftPalm.DistanceTo(cargo.AutomatonGrip(-side)) < .04f
            && model.RightPalm.DistanceTo(cargo.AutomatonGrip(side)) < .04f;
    }
}
