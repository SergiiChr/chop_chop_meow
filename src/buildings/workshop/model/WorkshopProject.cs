namespace ChopChopMeow;

/// <summary>A product supplies its own ordered assembly steps. The Workshop supplies the final straight checkout.</summary>
internal sealed record WorkshopProject(string Name, WorkshopStep[] Steps, string? Schematic = null);
