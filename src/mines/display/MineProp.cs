using Godot;

namespace ChopChopMeow;

/// <summary>A mine's parts, shown stage by stage: the marked outline, the dug hole, the delivered materials, the timber frame, the rails and the cart with its load.</summary>
public sealed class MineProp : Prop {
    public Node3D Outline = null!, Hole = null!, Supplies = null!, Frame = null!, Rails = null!, Cart = null!, Load = null!, Fire = null!;
    public MeshInstance3D Glow = null!;
    public OmniLight3D Light = null!;
}
