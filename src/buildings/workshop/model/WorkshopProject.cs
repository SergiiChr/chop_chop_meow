using Godot;

namespace ChopChopMeow;

/// <summary>Ordered assembly steps and the center of the rear brace the builder pushes against.</summary>
internal sealed record WorkshopProject(string Name, string Icon, WorkshopStep[] Steps, Vector3 PushAt) {
    /// <summary>The product decides whether a player can take up or leave its work.</summary>
    internal System.Action<World, Thing>? Use { get; init; }
    internal Vector2 WorkStand { get; init; } = WorkshopSite.WorkStand;
}
