using Godot;

namespace ChopChopMeow;

/// <summary>The pan and its four loose pieces share the oven frame so the pan can move away while the Coal falls.</summary>
internal sealed class CokeOvenPan {
    private static readonly Mesh Lump = ItemShape.Build(BeehiveCokeOven.Coal);
    private static readonly Vector3 Size = new Vector3(.137f, .114f, .135f) / Lump.GetAabb().Size;
    internal readonly Node3D Root;
    private readonly Node3D pan;
    private readonly MeshInstance3D[] pieces = new MeshInstance3D[BeehiveCokeOven.CoalPerBatch];

    internal CokeOvenPan(Node3D parent) {
        Root = ModelKit.Pivot(parent, Vector3.Zero);
        pan = BeehiveCokeOvenProp.CreatePan(Root);
        for (int i = 0; i < pieces.Length; i++)
            pieces[i] = ModelKit.Add(Root, Lump, NatureShape.CoalRock, Vector3.Zero);
    }

    internal void Show(Transform3D frame, Transform3D panPose, float sincePour, bool showPan = true) {
        Root.GlobalTransform = frame;
        Root.Show();
        pan.Visible = showPan;
        pan.Transform = panPose;
        for (int i = 0; i < pieces.Length; i++) {
            var piece = CokeOvenMotion.Coal(i, panPose, sincePour);
            pieces[i].Visible = piece.Origin.Y > .405f;
            if (pieces[i].Visible) pieces[i].Transform = piece.ScaledLocal(Size);
        }
    }
}
