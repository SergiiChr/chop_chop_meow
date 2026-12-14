using Godot;

namespace ChopChopMeow;

/// <summary>A mine's portal construction and walkable passage.</summary>
public sealed class MineProp : Prop {
    public Node3D Outline = null!, Supplies = null!, SupplyTimber = null!, Frame = null!, Fire = null!;
    internal MinePassageView Passage = null!;
    public OmniLight3D Light = null!;
}
