using ChopChopMeow;
using Godot;

internal static class CaveDragPoseSteps {
    public static (Vector3 Left, Vector3 Right, Vector3 Up) DragAt(ActorRig rig, float phase) {
        float distance = CaveDragMotion.Stride * phase;
        CaveDragMotion.Show(rig, 5.8f + distance, distance, kick: 0, feeding: false, lit: false);
        var root = rig.Root.Transform;
        return (root * rig.HandPad(true), root * rig.HandPad(false), root.Basis.Y);
    }
}
