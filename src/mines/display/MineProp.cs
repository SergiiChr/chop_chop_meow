using Godot;

namespace ChopChopMeow;

/// <summary>A mine's portal construction and walkable passage.</summary>
public sealed class MineProp : Prop {
    public Node3D Outline = null!, Supplies = null!, SupplyTimber = null!, Frame = null!, Fire = null!;
    internal MinePassageView Passage = null!;
    public readonly LocalClock Built = new(2);
    public OmniLight3D Light = null!;
    internal Label3D IncidentBoard = null!;
    internal int ShownIncidentDays = int.MinValue;
}
