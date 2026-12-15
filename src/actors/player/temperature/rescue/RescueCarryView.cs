using Godot;

namespace ChopChopMeow;

/// <summary>Shows the existing player rig across the carrier's arms as they walk.</summary>
internal static class RescueCarryView {
    private static readonly Pose Resting = new(Head: -8, RaiseL: 8, OutL: 9, ElbowL: 28, RaiseR: 16, OutR: 7, ElbowR: 42,
        SwingL: 18, KneeL: 37, SwingR: 24, KneeR: 48);

    internal static void Show(ActorRig carrier, ActorState state, ActorRig patient) {
        var body = carrier.Root.Transform;
        float height = state.Pose.HipHeight + .12f;
        patient.Root.Position = body * new Vector3(.39f, height, .49f);
        patient.Root.Rotation = new Vector3(-Mathf.Pi / 2, carrier.Root.Rotation.Y + Mathf.Pi / 2, 0);
        patient.Show(Resting, null, false);
        carrier.HoldHeavyLoad(state.Pose, body * new Vector3(.29f, height - .08f, .47f),
            body * new Vector3(-.29f, height - .08f, .47f), 1);
    }
}
