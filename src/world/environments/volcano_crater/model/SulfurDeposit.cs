namespace ChopChopMeow;

/// <summary>The finite Sulfur stock exposed on the crater floor.</summary>
internal static class SulfurDeposit {
    internal const string Item = "sulfur", Color = "f1d64e";
    internal const int Stock = 12;

    internal static bool Valid(Thing thing) => thing.Kind != ThingKind.SulfurDeposit ||
        thing.CaveFloor == null && VolcanoCrater.FloorAt(thing.Pos).HasValue && thing.Remaining is >= 0 and <= Stock;
}
