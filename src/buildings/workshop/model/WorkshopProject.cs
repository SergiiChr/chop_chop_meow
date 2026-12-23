using Godot;

namespace ChopChopMeow;

/// <summary>Ordered assembly steps and the center of the rear brace the builder pushes against.</summary>
internal sealed record WorkshopProject(string Name, WorkshopStep[] Steps, Vector3 PushAt) {
    internal Vector2 WorkStand { get; init; } = WorkshopSite.WorkStand;
}
